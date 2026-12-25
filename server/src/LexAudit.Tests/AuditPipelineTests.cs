using System.Text.Json;
using LexAudit.Application.Audit;
using LexAudit.Application.Audit.Pipeline;
using LexAudit.Application.DTOs;
using LexAudit.Application.Interfaces;
using LexAudit.Domain.Entities;
using LexAudit.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace LexAudit.Tests;

[TestFixture]
public class AuditPipelineTests
{
    private const string Liability = "1. Provider's total liability shall not exceed ten US dollars in any case.";
    private const string Termination = "2. Either party may terminate this Agreement with 60 days of written notice.";
    private const string Payment = "3. Client shall pay each invoice within 30 days of receiving it.";
    private const string Disputes = "4. Disputes are settled by the courts of the place where the services are given.";

    private FakeModel _model = null!;

    [SetUp]
    public void Setup() => _model = new FakeModel();

    [Test]
    public async Task RiskyClause_GivesAFindingWithEveryPart()
    {
        _model.Facts["C001"] = [Fact("LIABILITY_LIMITED", "liability shall not exceed ten US dollars")];

        var report = await Run();

        Assert.That(report.Status, Is.EqualTo(AuditStatus.Completed));
        var finding = AuditReportDto.From(report).Findings.Single();
        Assert.Multiple(() =>
        {
            Assert.That(finding.RuleCode, Is.EqualTo("LIABILITY_LIMITED"));
            Assert.That(finding.RiskLevel, Is.EqualTo("High"));
            Assert.That(finding.VerbatimQuote, Is.EqualTo("liability shall not exceed ten US dollars"));
            Assert.That(finding.NeedsReview, Is.False);
            Assert.That(finding.WorstCaseScenario, Is.EqualTo("You recover almost nothing."));
            Assert.That(finding.Alternatives.Single().Level, Is.EqualTo("BALANCED"));
            Assert.That(report.OverallRiskScore, Is.EqualTo(51));
            Assert.That(report.RiskClassification, Is.EqualTo(RiskLevel.High));
            Assert.That(report.AnalyzedClauses, Is.EqualTo(4));
            Assert.That(report.TotalClauses, Is.EqualTo(4));
            Assert.That(report.PlaybookVersion, Is.Not.Empty);
            Assert.That(report.Model, Is.EqualTo("fake-model"));
        });
    }

    [Test]
    public async Task BalancedContract_HasNoFindings()
    {
        var report = await Run();

        Assert.That(report.Findings, Is.Empty);
        Assert.That((report.OverallRiskScore, report.RiskClassification), Is.EqualTo((0, RiskLevel.Low)));
    }

    [Test]
    public async Task FactAgainstTheOtherSide_IsNotAFinding()
    {
        _model.Facts["C001"] = [Fact("LIABILITY_LIMITED", "liability shall not exceed", harms: "other")];

        Assert.That((await Run()).Findings, Is.Empty);
    }

    [Test]
    public async Task InventedQuote_IsReplacedByTheClauseAndMarkedForReview()
    {
        _model.Facts["C001"] = [Fact("LIABILITY_LIMITED", "Provider is never liable for anything")];

        var finding = (await Run()).Findings.Single();

        Assert.That(finding.VerbatimQuote, Is.EqualTo(Liability));
        Assert.That(finding.NeedsReview, Is.True);
    }

    [Test]
    public async Task FindingThatTheReviewRejects_StaysButCountsLower()
    {
        _model.Facts["C001"] = [Fact("LIABILITY_LIMITED", "liability shall not exceed ten US dollars")];
        _model.Supported = false;

        var report = await Run();

        Assert.That(report.Findings.Single().NeedsReview, Is.True);
        Assert.That(report.RiskClassification, Is.EqualTo(RiskLevel.Medium));
    }

    [Test]
    public async Task MissingSubject_IsAFindingWithoutAQuote()
    {
        var finding = (await Run([Liability, Payment, Disputes])).Findings.Single();

        Assert.That((finding.RuleCode, finding.Category, finding.VerbatimQuote),
            Is.EqualTo((PlaybookAuditor.MissingTopicCode, ClauseCategory.Termination, "")));
    }

    [Test]
    public async Task ClauseThatTheModelSkips_IsReadAgain()
    {
        _model.SkipOnce.Add("C002");

        Assert.That((await Run()).AnalyzedClauses, Is.EqualTo(4));
    }

    [Test]
    public async Task ClauseThatTheModelNeverReads_IsCountedAndNotCalledMissing()
    {
        _model.SkipAlways.Add("C002");

        var report = await Run();

        Assert.That((report.AnalyzedClauses, report.TotalClauses), Is.EqualTo((3, 4)));
        Assert.That(report.Findings, Is.Empty);
    }

    [TestCase("within 30 days of receiving it", 1)]
    [TestCase("within 5 days of delivery", 0)]
    public async Task Conflict_NeedsBothQuotes(string quote, int expected)
    {
        _model.Conflicts = [new { firstClauseId = "C002", firstQuote = "60 days of written notice", secondClauseId = "C003", secondQuote = quote, explanation = "Two periods." }];

        var findings = (await Run()).Findings;

        Assert.That(findings.Count(f => f.RuleCode == PlaybookAuditor.ConflictCode), Is.EqualTo(expected));
    }

    [Test]
    public async Task DocumentThatIsNoContract_IsRejectedWithTheReason()
    {
        _model.IsContract = false;

        var report = await Run();

        Assert.That((report.Status, report.ErrorMessage), Is.EqualTo((AuditStatus.Failed, "This is an invoice.")));
    }

    [TestCase("overview")]
    [TestCase("clauses")]
    [TestCase("summary")]
    public async Task UnreadableAnswer_FailsInsteadOfReportingLowRisk(string step)
    {
        _model.BrokenStep = step;

        var report = await Run();

        Assert.That((report.Status, report.ErrorMessage), Is.EqualTo((AuditStatus.Failed, "AUDIT.UPLOAD.ERROR_ANALYSIS")));
    }

    [TestCase(0, "AUDIT.UPLOAD.ERROR_UNREADABLE")]
    [TestCase(20, "AUDIT.UPLOAD.ERROR_SCANNED")]
    public async Task FileWithoutText_IsRejected(int pages, string error)
    {
        var report = await Run([Liability], pages);

        Assert.That((report.Status, report.ErrorMessage), Is.EqualTo((AuditStatus.Failed, error)));
        Assert.That(_model.Calls, Is.Zero);
    }

    private static object Fact(string code, string quote, string harms = "user", double? value = null, string unit = "none") =>
        new { code, harms, quote, value, unit, unlimited = false };

    private Task<AuditReport> Run(string[]? clauses = null, int pages = 1)
    {
        var lines = (clauses ?? [Liability, Termination, Payment, Disputes]).Select(c => new TextLine(c, 1, false)).ToList();
        var pdf = Mock.Of<IPdfExtractor>(p => p.Extract(It.IsAny<Stream>()) == new ExtractedDocument(pages, lines));
        var orchestrator = new AuditOrchestrator(pdf, _model, Mock.Of<IAuditProgressNotifier>(), NullLogger<AuditOrchestrator>.Instance);
        var contract = new Contract { UserPartyRole = UserRole.Client, User = new User { GeminiApiKey = "test" } };
        return orchestrator.RunAuditAsync(contract, Stream.Null, "en", CancellationToken.None);
    }

    /// <summary>Answers each step from its schema, the way the real model is asked to.</summary>
    private class FakeModel : IGeminiProvider
    {
        public Dictionary<string, object[]> Facts { get; } = new();
        public HashSet<string> SkipOnce { get; } = new();
        public HashSet<string> SkipAlways { get; } = new();
        public object[] Conflicts { get; set; } = [];
        public bool IsContract { get; set; } = true;
        public bool Supported { get; set; } = true;
        public string BrokenStep { get; set; } = "";
        public int Calls { get; private set; }
        public string Model => "fake-model";

        public Task<string> GenerateJsonAsync(string systemInstruction, string userPrompt, object jsonSchema, string apiKey, CancellationToken ct)
        {
            Calls++;
            var schema = JsonSerializer.SerializeToElement(jsonSchema).GetProperty("properties");
            var input = JsonDocument.Parse(userPrompt).RootElement;
            bool Has(string name) => schema.TryGetProperty(name, out _);
            string[] Ids(string list) => input.GetProperty(list).EnumerateArray().Select(c => c.GetProperty("id").GetString()!).ToArray();

            var (step, answer) =
                Has("isContract") ? ("overview", new { isContract = IsContract, rejectionReason = "This is an invoice.", contractType = "Services", conflicts = Conflicts })
                : Has("clauses") ? ("clauses", new { clauses = ReadClauses(input).ToArray() })
                : Has("reviews") ? ("reviews", new { reviews = Ids("claims").Select(id => new { id, supported = Supported }) })
                : Has("advice") ? ("advice", new
                {
                    advice = Ids("findings").Select(id => new
                    {
                        id,
                        worstCase = "You recover almost nothing.",
                        alternatives = new[] { new { level = "BALANCED", label = "Balanced", redlinedText = "Capped at 12 months of fees.", justification = "Common" } }
                    })
                })
                : ("summary", (object)new { summary = "Summary" });

            return Task.FromResult(step == BrokenStep ? "not json" : JsonSerializer.Serialize(answer));
        }

        public Task<bool> ValidateApiKeyAsync(string apiKey, CancellationToken ct) => Task.FromResult(true);

        private IEnumerable<object> ReadClauses(JsonElement input)
        {
            foreach (var clause in input.GetProperty("clauses").EnumerateArray())
            {
                var id = clause.GetProperty("id").GetString()!;
                var text = clause.GetProperty("text").GetString()!;
                if (SkipAlways.Contains(id) || SkipOnce.Remove(id)) continue;
                var topic = text.Contains("liability") ? "LiabilityCap" : text.Contains("terminate") ? "Termination"
                    : text.Contains("invoice") ? "PaymentTerms" : "DisputeResolution";
                yield return new { clauseId = id, topic, facts = Facts.GetValueOrDefault(id, []) };
            }
        }
    }
}
