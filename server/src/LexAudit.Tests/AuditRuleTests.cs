using LexAudit.Application.Audit;
using LexAudit.Application.Audit.Pipeline;
using LexAudit.Application.Audit.Rules;
using LexAudit.Application.Interfaces;
using LexAudit.Domain.Entities;
using LexAudit.Domain.Enums;
using LexAudit.Infrastructure.Services;

namespace LexAudit.Tests;

/// <summary>The parts of the audit that use no model.</summary>
[TestFixture]
public class AuditRuleTests
{
    [TestCase("NON_COMPETE", 12.0, "months", false, RiskLevel.Medium)]
    [TestCase("NON_COMPETE", 3.0, "years", false, RiskLevel.High)]
    [TestCase("NON_COMPETE", null, "none", true, RiskLevel.Critical)]
    [TestCase("LATE_PAYMENT_TERM", 30.0, "days", false, RiskLevel.Low)]
    [TestCase("LATE_PAYMENT_TERM", 3.0, "months", false, RiskLevel.Medium)]
    [TestCase("LATE_PAYMENT_TERM", 180.0, "days", false, RiskLevel.High)]
    [TestCase("SHORT_TERMINATION_NOTICE", 0.0, "days", false, RiskLevel.High)]
    [TestCase("PENALTY", 20.0, "percent", false, RiskLevel.High)]
    public void Playbook_SetsTheLevelFromTheNumbers(string code, double? value, string unit, bool unlimited, RiskLevel expected) =>
        Assert.That(Judge(code, Harm.User, value, unit, unlimited), Is.EqualTo(expected));

    [TestCase("GROSS_FAULT_EXCLUDED", Harm.Both, RiskLevel.High)]
    [TestCase("ONE_SIDED_INDEMNITY", Harm.Both, null)]
    [TestCase("ONE_SIDED_INDEMNITY", Harm.Other, null)]
    public void Playbook_ConsidersWhoIsHarmed(string code, Harm harm, RiskLevel? expected) =>
        Assert.That(Judge(code, harm, null, "none", false), Is.EqualTo(expected));

    [Test]
    public void Playbook_IsCompleteInEveryLanguage()
    {
        var texts = Playbook.Default.Rules.SelectMany(r => new[] { r.Title, r.Reason })
            .Concat(Playbook.Default.ExpectedTopics.SelectMany(t => new[] { t.Title, t.Reason }));

        Assert.That(texts.All(t => new[] { "en", "ar", "tr" }.All(l => !string.IsNullOrWhiteSpace(t.GetValueOrDefault(l)))));
        Assert.That(Playbook.Default.Rules.Select(r => r.Code), Is.Unique);
    }

    [TestCase("The cap is “USD 10”  in total.", "the cap is \"usd 10\" in total", "The cap is “USD 10”  in total.")]
    [TestCase("لا تتجاوز مسئولية المقاول ٢٠٪ من القيمة.", "مسؤولية المقاول 20%", null)]
    [TestCase("تبلغ الغرامة ٢٠٪ من القيمة.", "الغرامة 20%", "الغرامة ٢٠٪")]
    [TestCase("إنهاء العقد في أي وقت", "انهاء العقد", "إنهاء العقد")]
    [TestCase("Provider may terminate.", "Client may terminate", null)]
    [TestCase("Provider may terminate.", "", null)]
    public void Quote_IsFoundDespiteSpellingVariants(string text, string quote, string? expected) =>
        Assert.That(EvidenceChecker.FindQuote(text, quote), Is.EqualTo(expected));

    [TestCase("within 90 days", 90, false)]
    [TestCase("خلال ٩٠ يوماً", 90, false)]
    [TestCase("within ninety days", 90, false)]
    [TestCase("a fee of 1.250,50 TL", 1250.5, false)]
    [TestCase("within 90 days", 30, true)]
    public void Number_MustMatchTheQuote(string text, double value, bool needsReview)
    {
        var fact = EvidenceChecker.Check(new ClauseFact("C001", "LATE_PAYMENT_TERM", Harm.User, text, value, "days", false), new Clause("C001", 1, text));

        Assert.That(fact.NeedsReview, Is.EqualTo(needsReview));
        Assert.That(fact.Value, needsReview ? Is.Null : Is.EqualTo(value));
    }

    [Test]
    public void Score_StaysInTheBandOfTheWorstFinding()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Score(), Is.EqualTo((0, RiskLevel.Low)));
            Assert.That(Score(RiskLevel.Critical), Is.EqualTo((76, RiskLevel.Critical)));
            Assert.That(Score(RiskLevel.High, RiskLevel.Medium), Is.EqualTo((53, RiskLevel.High)));
            Assert.That(Score(Enumerable.Repeat(RiskLevel.Medium, 40).ToArray()), Is.EqualTo((50, RiskLevel.Medium)));
        });
    }

    [Test]
    public void Segmenter_JoinsLinesAndDropsHeadersAndPageNumbers()
    {
        var clauses = ClauseSegmenter.Split(Document(
            ["Alpha contract", "1. The first clause is long", "and goes on here.", "المادة (2): يلتزم الطرفان بالسرية التامة.", "Page 1 of 2"],
            ["Alpha contract", "MADDE 3 - Taraflar bildirimleri yazılı yapar.", "(a) including by registered mail.", "Page 2 of 2"]));

        Assert.That(clauses.Select(c => c.Text), Is.EqualTo(new[]
        {
            "1. The first clause is long and goes on here.",
            "المادة (2): يلتزم الطرفان بالسرية التامة.",
            "MADDE 3 - Taraflar bildirimleri yazılı yapar.",
            "(a) including by registered mail."
        }));
        Assert.That(clauses.Select(c => c.Page), Is.EqualTo(new[] { 1, 1, 2, 2 }));
    }

    [TestCase("لا يتجاوز 10 أيام", "مايأ 10 زواجتي ال")]
    [TestCase("المادة (3): عقد", "دقع :(3) ةداملا")]
    [TestCase("مبلغ USD 10 فقط", "طقف USD 10 غلبم")]
    [TestCase("Provider pays 20%.", "Provider pays 20%.")]
    public void ArabicGlyphsInDrawnOrder_BecomeReadableText(string expected, string drawn)
    {
        var glyphs = new List<Glyph>();
        for (var i = 0; i < drawn.Length; i++)
        {
            if (drawn[i] != ' ') glyphs.Add(new Glyph(drawn[i].ToString(), i * 5, i * 5 + 5, 10));
        }

        Assert.That(BidiText.ToReadingOrder(glyphs, false), Is.EqualTo(expected));
    }

    private static RiskLevel? Judge(string code, Harm harm, double? value, string unit, bool unlimited) =>
        Playbook.Default.Find(code)!.Judge(new ClauseFact("C001", code, harm, "", value, unit, unlimited));

    private static (int, RiskLevel) Score(params RiskLevel[] levels) =>
        RiskScorer.Score(levels.Select(l => new AuditFinding { RiskLevel = l }));

    private static ExtractedDocument Document(params string[][] pages) =>
        new(pages.Length, pages.SelectMany((lines, i) => lines.Select(l => new TextLine(l, i + 1, false))).ToList());
}
