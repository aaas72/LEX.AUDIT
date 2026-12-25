using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LexAudit.Application.Audit.Law;
using LexAudit.Application.Audit.Pipeline;
using LexAudit.Application.Audit.Rules;
using LexAudit.Application.Interfaces;
using LexAudit.Domain.Entities;
using LexAudit.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace LexAudit.Application.Audit;

/// <summary>
/// Runs an audit: the model reads the clauses, code checks its quotes and numbers against the contract,
/// the playbook decides the risk, and the law library says what the law makes of it. Any step that fails, fails the audit, so a gap never looks like low risk.
/// </summary>
public class AuditOrchestrator
{
    // Fewer letters than this per page means a scan with little or no text behind it
    private const int MinimumLettersPerPage = 50;

    private readonly IPdfExtractor _pdfExtractor;
    private readonly IGeminiProvider _geminiProvider;
    private readonly IAuditProgressNotifier _notifier;
    private readonly ILogger<AuditOrchestrator> _logger;
    private readonly Playbook _playbook = Playbook.Default;

    public AuditOrchestrator(
        IPdfExtractor pdfExtractor, IGeminiProvider geminiProvider, IAuditProgressNotifier notifier, ILogger<AuditOrchestrator> logger)
    {
        _pdfExtractor = pdfExtractor;
        _geminiProvider = geminiProvider;
        _notifier = notifier;
        _logger = logger;
    }

    public async Task<AuditReport> RunAuditAsync(Contract contract, Stream fileStream, string targetLanguage, CancellationToken ct)
    {
        var report = new AuditReport
        {
            ContractId = contract.Id,
            Language = targetLanguage,
            Status = AuditStatus.Extracting,
            PlaybookVersion = _playbook.Version,
            Model = _geminiProvider.Model
        };

        try
        {
            var rejection = await RunAsync(contract, fileStream, report, ct);
            if (rejection != null)
            {
                report.Status = AuditStatus.Failed;
                report.ErrorMessage = rejection;
                await _notifier.NotifyErrorAsync(contract.Id.ToString(), rejection, ct);
                return report;
            }

            report.Status = AuditStatus.Completed;
            report.CompletedAt = DateTime.UtcNow;
            await NotifyAsync("Audit Completed", 100);
        }
        catch (Exception ex)
        {
            report.Status = AuditStatus.Failed;
            report.ErrorMessage = "AUDIT.UPLOAD.ERROR_ANALYSIS";
            _logger.LogError(ex, "Audit of contract {ContractId} failed", contract.Id);
            await _notifier.NotifyErrorAsync(contract.Id.ToString(), report.ErrorMessage, CancellationToken.None);
        }

        return report;

        Task NotifyAsync(string stage, int percentage) =>
            _notifier.NotifyStageCompleteAsync(contract.Id.ToString(), stage, percentage, ct);
    }

    /// <returns>The reason why the file cannot be audited, or null when the report is filled in.</returns>
    private async Task<string?> RunAsync(Contract contract, Stream fileStream, AuditReport report, CancellationToken ct)
    {
        var role = contract.UserPartyRole;
        var language = report.Language;
        var model = new ModelClient(_geminiProvider, contract.User?.GeminiApiKey ?? string.Empty);
        Task Notify(string stage, int percentage) =>
            _notifier.NotifyStageCompleteAsync(contract.Id.ToString(), stage, percentage, ct);

        await Notify("Extracting text", 5);
        var document = _pdfExtractor.Extract(fileStream);
        contract.PageCount = document.PageCount;
        if (document.PageCount == 0) return "AUDIT.UPLOAD.ERROR_UNREADABLE";
        if (document.Lines.Sum(l => l.Text.Count(char.IsLetter)) < MinimumLettersPerPage * document.PageCount)
        {
            return "AUDIT.UPLOAD.ERROR_SCANNED";
        }

        var clauses = ClauseSegmenter.Split(document);
        report.TotalClauses = clauses.Count;

        await Notify("Reading the contract", 15);
        var overview = await ContractReader.ReadAsync(model, clauses, role, language, ct);
        if (!overview.IsContract)
        {
            return string.IsNullOrWhiteSpace(overview.RejectionReason) ? "AUDIT.UPLOAD.ERROR_NOT_CONTRACT" : overview.RejectionReason;
        }

        // The user knows better than the model whether this is an employment contract
        if (role is UserRole.Employer or UserRole.Employee) overview.ContractType = "Employment";
        var relation = overview.ContractType == "Employment" ? PartyRelation.Employment : contract.PartyRelation;
        report.InferredContractType = overview.ContractType;

        report.Status = AuditStatus.Classifying;
        await Notify("Reading each clause", 30);
        var law = LawLibrary.For(contract.GoverningLaw);
        var facts = _playbook.Facts.Concat(law?.FactsFor(overview.ContractType, relation) ?? []).ToList();
        var reading = await new ClauseReader(facts).ReadAsync(model, clauses, role, overview.ContractType, ct);
        report.AnalyzedClauses = reading.Topics.Count;
        if (reading.Topics.Count == 0) throw new InvalidOperationException("The model read none of the clauses.");

        report.Status = AuditStatus.Analyzing;
        await Notify("Applying the playbook", 60);
        var findings = new PlaybookAuditor(_playbook).Audit(clauses, reading, overview, role, language);

        var legal = law == null ? null : new LegalAuditor(law).Audit(clauses, reading, overview, role, relation, language, contract.SignedOn);

        await Notify("Reviewing high risks", 65);
        await new FindingReviewer(_playbook).ReviewAsync(model, findings, clauses, role, ct);
        if (legal != null) await FindingReviewer.ReviewLegalAsync(model, legal, facts, clauses, ct);
        report.LegalReviewJson = legal?.ToJson();

        report.Status = AuditStatus.Finalizing;
        await Notify("Writing alternatives", 80);
        await new AdviceWriter(_playbook).WriteAsync(model, findings, clauses, role, language, ct);

        report.Findings = findings.OrderByDescending(f => f.RiskLevel).ThenBy(f => f.NeedsReview).ToList();
        report.FlaggedFindings = report.Findings.Count;
        (report.OverallRiskScore, report.RiskClassification) = RiskScorer.Score(findings);

        await Notify("Writing the summary", 95);
        report.ExecutiveSummary = await SummaryWriter.WriteAsync(
            model, overview, findings, legal, report.RiskClassification, role, language, ct);
        return null;
    }
}
