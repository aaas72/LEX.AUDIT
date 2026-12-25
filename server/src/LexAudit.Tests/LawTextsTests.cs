using LexAudit.Application.Audit.Law;

namespace LexAudit.Tests;

[TestFixture]
public class LawTextsTests
{
    private static readonly LawTexts Texts = LawTexts.Turkey;

    [Test]
    public void EveryQuoteInARule_IsInTheFullText()
    {
        static string Plain(IEnumerable<string> text) => string.Join(' ', string.Join(' ', text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        Assert.Multiple(() =>
        {
            foreach (var article in LawLibrary.Turkey.Articles.Values)
            {
                var full = Texts.Find(article.Source, article.Article);
                Assert.That(full, Is.Not.Null, $"{article.Source} {article.Article}");
                foreach (var passage in article.Text) Assert.That(Plain(full!.Text), Does.Contain(Plain([passage])));
            }
        });
    }

    // The laws that govern most contracts are here from the first article to the last
    [TestCase("TBK", 1, 649)]
    [TestCase("TTK", 1, 930)]
    [TestCase("TTK", 1401, 1535)]
    [TestCase("IsK", 1, 122)]
    [TestCase("TKHK", 1, 88)]
    [TestCase("KVKK", 1, 33)]
    [TestCase("FSEK", 1, 91)]
    [TestCase("SMK", 1, 165)]
    public void MainLaws_HaveEveryArticle(string law, int first, int last) =>
        Assert.That(
            Enumerable.Range(first, last - first + 1).Where(no => !(Texts.Find(law, $"{no}")?.Text.Any(p => p != "") ?? false)),
            Is.Empty);

    [TestCase("TBK 344", "6098", "344")]
    [TestCase("6098 m. 344", "6098", "344")]
    [TestCase("TTK 5/A", "6102", "5/A")]
    [TestCase("kira bedelinin artırılması tüketici fiyat endeksi", "6098", "344")]
    [TestCase("IS SOZLESMESI DENEME SURESI", "4857", "15")]
    [TestCase("زيادة الإيجار", "6098", "344")]
    [TestCase("rent deposit", "6098", "342")]
    public void Search_FindsTheArticle(string query, string law, string article)
    {
        var best = Texts.Search(query, "en").Take(3).Select(r => (r.LawNumber, r.Article));

        Assert.That(best, Does.Contain((law, article)));
    }

    /// <summary>The report links to an article by the number of its law and the number in the citation.</summary>
    [Test]
    public void EveryCitation_LeadsToItsArticle() => Assert.Multiple(() =>
    {
        foreach (var article in LawLibrary.Turkey.Articles.Values)
        {
            var number = LawLibrary.Turkey.Sources[article.Source].Number;
            var best = Texts.Search($"{number} {article.Article}", "en").FirstOrDefault();
            Assert.That((best?.LawNumber, best?.Article), Is.EqualTo((number, Texts.Find(article.Source, article.Article)!.No)));
        }
    });

    [Test]
    public void Search_LimitsItselfToTheNamedLaw() =>
        Assert.That(Texts.Search("KVKK açık rıza", "ar").Select(r => r.LawNumber).Distinct(), Is.EqualTo(new[] { "6698" }));

    [Test]
    public void Search_WithoutAMatch_FindsNothing() => Assert.That(Texts.Search("qqqq", "en"), Is.Empty);
}
