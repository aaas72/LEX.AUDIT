using LexAudit.Application.Audit;
using LexAudit.Application.Audit.Pipeline;
using LexAudit.Application.Configuration;
using LexAudit.Application.DTOs;
using LexAudit.Application.Interfaces;
using LexAudit.Domain.Entities;
using LexAudit.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace LexAudit.Tests;

[TestFixture]
public class AuditPipelineTests
{
    private const string LiabilityClause = "Provider's total liability shall not exceed ten US dollars in any case.";
    private const string SafeClause = "Notices shall be in writing and sent to the address on the first page.";

    private Mock<IGeminiProvider> _gemini = null!;
    private AuditPromptsOptions _prompts = null!;

    [SetUp]
    public void Setup()
    {
        _prompts = LoadShippedPrompts();
        _gemini = new Mock<IGeminiProvider>();
        _gemini.Setup(g => g.GenerateContentAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string system, string prompt, string _, CancellationToken _) =>
                system.Contains("Gatekeeper") ? """{"isContract": true}"""
                : prompt.Contains("worstCase") ? """{"worstCase": "You recover almost nothing."}"""
                : """[{"Level":"BALANCED","Label":"Balanced","RedlinedText":"Liability is capped at 12 months of fees.","Justification":"Market norm"}]""");
        SetHolistic("""{"executiveSummary": "Summary", "riskClassification": "Low"}""");
    }

    [Test]
    public async Task LiabilityClause_CompletesWithEveryPartOfTheFinding()
    {
        var report = await Run([LiabilityClause, SafeClause]);

        Assert.That(report.Status, Is.EqualTo(AuditStatus.Completed));
        var finding = AuditReportDto.From(report).Findings.Single();
        Assert.Multiple(() =>
        {
            Assert.That(finding.VerbatimQuote, Is.EqualTo(LiabilityClause));
            Assert.That(finding.WorstCaseScenario, Is.EqualTo("You recover almost nothing."));
            Assert.That(finding.Alternatives.Single().Level, Is.EqualTo("BALANCED"));
            Assert.That(report.AnalyzedClauses, Is.EqualTo(2));
            Assert.That(report.FlaggedFindings, Is.EqualTo(1));
        });
    }

    [TestCase("Low", 0, RiskLevel.Low)]
    [TestCase("Medium", 26, RiskLevel.Medium)]
    [TestCase("High", 51, RiskLevel.High)]
    [TestCase("critical", 76, RiskLevel.Critical)]
    public async Task WholeContractReading_RaisesTheResult(string classification, int score, RiskLevel level)
    {
        SetHolistic($$"""{"executiveSummary": "Summary", "riskClassification": "{{classification}}"}""");

        var report = await Run([SafeClause]);

        Assert.That(report.OverallRiskScore, Is.EqualTo(score));
        Assert.That(report.RiskClassification, Is.EqualTo(level));
        Assert.That(report.ExecutiveSummary, Is.EqualTo("Summary"));
    }

    [TestCase("not json")]
    [TestCase("""{"executiveSummary": "Summary"}""")]
    [TestCase("""{"executiveSummary": "Summary", "riskClassification": "99"}""")]
    public async Task UnreadableWholeContractReading_FailsInsteadOfReportingLowRisk(string response)
    {
        SetHolistic(response);

        var report = await Run([SafeClause]);

        Assert.That(report.Status, Is.EqualTo(AuditStatus.Failed));
        Assert.That(report.ErrorMessage, Is.EqualTo("AUDIT.UPLOAD.ERROR_ANALYSIS"));
    }

    [Test]
    public void PromptTemplate_KeepsJsonBracesAndDoesNotExpandContractText()
    {
        var prompt = PromptTemplate.Fill("""{0} | {1} | { "Level": "X" }""", "clause with {1}", "Client");

        Assert.That(prompt, Is.EqualTo("""clause with {1} | Client | { "Level": "X" }"""));
    }

    [TestCase("ar-EG,ar;q=0.9", "ar")]
    [TestCase("tr", "tr")]
    [TestCase("de-DE", "en")]
    [TestCase("", "en")]
    public void Language_IsNormalized(string header, string expected) =>
        Assert.That(AuditLanguage.Normalize(header), Is.EqualTo(expected));

    [Test]
    public void ModelJson_ReadsFencedJson() =>
        Assert.That(ModelJson.Parse<List<int>>("```json\n[1, 2]\n```"), Is.EqualTo(new[] { 1, 2 }));

    private void SetHolistic(string response) =>
        _gemini.Setup(g => g.AnalyzeHolisticRiskAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);

    private Task<AuditReport> Run(List<string> clauses)
    {
        var pdf = new Mock<IPdfExtractor>();
        pdf.Setup(p => p.ExtractHeuristics(It.IsAny<Stream>())).Returns((true, 1));
        pdf.Setup(p => p.ExtractParagraphsAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())).ReturnsAsync(clauses);

        var orchestrator = new AuditOrchestrator(pdf.Object, _gemini.Object, Mock.Of<IAuditProgressNotifier>(),
            Options.Create(_prompts), NullLogger<AuditOrchestrator>.Instance);
        var contract = new Contract { UserPartyRole = UserRole.Client, User = new User { GeminiApiKey = "test" } };
        return orchestrator.RunAuditAsync(contract, Stream.Null, "en", CancellationToken.None);
    }

    // The prompts that ship with the API, because a brace in one of them once stopped every audit
    private static AuditPromptsOptions LoadShippedPrompts() =>
        new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(TestContext.CurrentContext.TestDirectory, "api-appsettings.json"))
            .Build()
            .GetSection(AuditPromptsOptions.SectionName)
            .Get<AuditPromptsOptions>()!;
}
