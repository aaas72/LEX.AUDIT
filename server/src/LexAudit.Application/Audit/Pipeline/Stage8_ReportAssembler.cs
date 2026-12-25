using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LexAudit.Domain.Entities;
using LexAudit.Domain.Enums;
using LexAudit.Application.Interfaces;

namespace LexAudit.Application.Audit.Pipeline;

public class Stage8_ReportAssembler
{
    private readonly IGeminiProvider _geminiProvider;

    public Stage8_ReportAssembler(IGeminiProvider geminiProvider)
    {
        _geminiProvider = geminiProvider;
    }

    public async Task AssembleReportAsync(AuditReport report, string fullContractText, UserRole role, string apiKey, CancellationToken ct)
    {
        report.AnalyzedClauses = report.Findings.Count;

        // Keep only what the report shows, so the rest of the contract text is never stored
        report.Findings = report.Findings
            .Where(f => f.RiskLevel >= RiskLevel.Medium)
            .OrderByDescending(f => f.RiskLevel)
            .ToList();
        report.FlaggedFindings = report.Findings.Count;
        
        // Calculate overall score (simplified)
        var criticalCount = report.Findings.Count(f => f.RiskLevel == RiskLevel.Critical);
        var highCount = report.Findings.Count(f => f.RiskLevel == RiskLevel.High);
        var mediumCount = report.Findings.Count(f => f.RiskLevel == RiskLevel.Medium);
        
        int riskScore = (criticalCount * 25) + (highCount * 10) + (mediumCount * 5);
        report.OverallRiskScore = Math.Min(100, riskScore);
        
        // The rules only see single clauses, so the model's reading of the whole contract can raise the result.
        // If that reading fails the audit fails: a score without it would look safer than the contract is.
        var response = await _geminiProvider.AnalyzeHolisticRiskAsync(
            fullContractText, role.ToString(), AuditLanguage.PromptName(report.Language), apiKey, ct);
        var holistic = ModelJson.Parse<HolisticResult>(response);
        if (holistic == null
            || string.IsNullOrWhiteSpace(holistic.ExecutiveSummary)
            || !Enum.TryParse<RiskLevel>(holistic.RiskClassification, ignoreCase: true, out var holisticLevel)
            || !Enum.IsDefined(holisticLevel))
        {
            throw new InvalidOperationException("The model returned an unreadable whole-contract analysis.");
        }

        report.ExecutiveSummary = holistic.ExecutiveSummary;
        report.OverallRiskScore = Math.Max(report.OverallRiskScore, LowestScore(holisticLevel));
        report.RiskClassification = Classify(report.OverallRiskScore);
    }

    private static RiskLevel Classify(int score) => score switch
    {
        > 75 => RiskLevel.Critical,
        > 50 => RiskLevel.High,
        > 25 => RiskLevel.Medium,
        _ => RiskLevel.Low
    };

    private static int LowestScore(RiskLevel level) => level switch
    {
        RiskLevel.Critical => 76,
        RiskLevel.High => 51,
        RiskLevel.Medium => 26,
        _ => 0
    };

    private class HolisticResult
    {
        public string? ExecutiveSummary { get; set; }
        public string? RiskClassification { get; set; }
    }
}
