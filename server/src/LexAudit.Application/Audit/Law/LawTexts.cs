using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LexAudit.Application.Audit.Law;

/// <summary>
/// The full text of the laws that govern contracts, to search and to read an article in its context.
/// A search finds articles about a subject. It does not say that one applies to a contract: only the rules in
/// <see cref="LawLibrary"/> do that.
/// </summary>
public sealed partial class LawTexts
{
    private const string ResourcePrefix = "LexAudit.Turkey.";

    // Words in a heading or in a rule about the article say more about it than words in its text
    private const int TitleWeight = 3;

    // Turkish and Arabic add endings to words, so the start of a word finds its other forms
    private const int StemLength = 5;

    private static readonly Lazy<LawTexts> ShippedTurkey = new(() => new(LawLibrary.Turkey, LoadAll()));

    public static LawTexts Turkey => ShippedTurkey.Value;

    private readonly LawLibrary _library;
    private readonly List<Entry> _entries;
    private readonly Dictionary<string, int> _articlesPerWord;
    private readonly double _averageLength;

    private LawTexts(LawLibrary library, IEnumerable<LawText> laws)
    {
        _library = library;
        var rules = library.Rules
            .SelectMany(r => r.Articles.Select(key => (library.Articles[key], r)))
            .ToLookup(x => (x.Item1.Source, Whole(x.Item1.Article)), x => x.r);

        _entries = laws.SelectMany(law => law.Articles.Select(article =>
        {
            var about = rules[(law.Law, article.No)].Distinct().ToList();
            return new Entry(law.Law, article, about, CountWords(article, about));
        })).ToList();
        _articlesPerWord = _entries.SelectMany(e => e.Words.Keys).GroupBy(w => w).ToDictionary(g => g.Key, g => g.Count());
        _averageLength = _entries.Average(e => e.Length);
    }

    /// <summary>The article that a passage such as "1530/6" comes from.</summary>
    public FullArticle? Find(string law, string article) =>
        _entries.FirstOrDefault(e => e.Law == law && e.Article.No == Whole(article))?.Article;

    /// <summary>
    /// The articles that fit the words best. The name or number of a law, as in "TBK 344" or "6098 344", limits the search to it.
    /// </summary>
    public List<LawSearchResult> Search(string query, string language, int limit = 20)
    {
        var text = Fold(query);
        var law = _library.Sources.FirstOrDefault(s => Mentions(text, s.Value.Number) || Mentions(text, s.Key)).Key;
        if (law != null) text = text.Replace(Fold(_library.Sources[law].Number), " ").Replace(Fold(law), " ");
        text = Paragraph().Replace(text, "$1");
        var stems = Words(text).Select(Stem).Distinct().ToList();

        return _entries
            .Where(e => law == null || e.Law == law)
            .Select(e => (Entry: e, Score: Score(e, stems, text)))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(limit)
            .Select(x => Result(x.Entry, language))
            .ToList();
    }

    // BM25, the usual ranking for text search: rare words count more, and long articles do not win by their length
    private double Score(Entry entry, List<string> stems, string query)
    {
        const double saturation = 1.2, lengthEffect = 0.75;
        var score = stems.Where(entry.Words.ContainsKey).Sum(stem =>
        {
            double count = entry.Words[stem];
            var rarity = Math.Log(1 + (_entries.Count - _articlesPerWord[stem] + 0.5) / (_articlesPerWord[stem] + 0.5));
            return rarity * count * (saturation + 1)
                / (count + saturation * (1 - lengthEffect + lengthEffect * entry.Length / _averageLength));
        });
        // Someone who types an article number wants that article first, and "Geçici 2" before 2
        return Mentions(query, entry.Article.No) ? score + 100 + entry.Article.No.Length : score;
    }

    /// <param name="query">Folded text.</param>
    private static bool Mentions(string query, string name) =>
        Regex.IsMatch(query, $@"(?<!\w){Regex.Escape(Fold(name))}(?!\w)");

    private LawSearchResult Result(Entry entry, string language)
    {
        var source = _library.Sources[entry.Law];
        return new LawSearchResult(
            source.Name[language], source.Number, entry.Article.No,
            string.Join(" › ", entry.Article.Path.Append(entry.Article.Heading).Where(h => h != "")),
            entry.Article.Text, source.Url, entry.Rules.Select(r => r.Title[language]).ToList());
    }

    private static Dictionary<string, int> CountWords(FullArticle article, List<LegalRule> rules)
    {
        var counts = new Dictionary<string, int>();
        void Add(string text, int weight)
        {
            foreach (var stem in Words(text).Select(Stem)) counts[stem] = counts.GetValueOrDefault(stem) + weight;
        }

        foreach (var paragraph in article.Text) Add(paragraph, 1);
        foreach (var chapter in article.Path) Add(chapter, 1);
        Add(article.Heading, TitleWeight);
        // The laws are in Turkish. The rules let someone find an article in Arabic or English too
        foreach (var rule in rules)
        {
            foreach (var title in rule.Title.Values) Add(title, TitleWeight);
            foreach (var reason in rule.Reason.Values) Add(reason, 1);
        }
        return counts;
    }

    // "1530/6" is a paragraph of article 1530, while "5/A" is an article of its own
    private static string Whole(string article) => Paragraph().Replace(article, "$1");

    private static string Stem(string word) => word.Length > StemLength ? word[..StemLength] : word;

    private static IEnumerable<string> Words(string text) =>
        Word().Matches(Fold(text)).Select(m => ArabicPrefix().Replace(m.Value, "")).Where(w => w.Length > 1 || char.IsDigit(w[0]));

    /// <summary>Lower case without accents, so that "İşçi", "işçi" and "isci" are the same word.</summary>
    private static string Fold(string text)
    {
        var folded = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            folded.Append(c switch { 'ı' or 'I' => 'i', 'ة' => 'ه', 'ى' => 'ي', _ => char.ToLowerInvariant(c) });
        }
        return folded.ToString();
    }

    private static IEnumerable<LawText> LoadAll()
    {
        var assembly = typeof(LawTexts).Assembly;
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(ResourcePrefix)).Order())
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            yield return JsonSerializer.Deserialize<LawText>(stream, options)!;
        }
    }

    [GeneratedRegex(@"(\d+)/\d+")]
    private static partial Regex Paragraph();

    [GeneratedRegex(@"[\p{L}\d]+(/\p{L}\b)?")]
    private static partial Regex Word();

    // "The", "and the", "with the" and "for the" are written as one word with the noun
    [GeneratedRegex(@"^(وال|بال|كال|فال|ال|لل)(?=\p{L}{3})")]
    private static partial Regex ArabicPrefix();

    private sealed record Entry(string Law, FullArticle Article, List<LegalRule> Rules, Dictionary<string, int> Words)
    {
        public int Length { get; } = Words.Values.Sum();
    }

    /// <param name="Law">A key of <see cref="LawLibrary.Sources"/>.</param>
    private sealed record LawText(string Law, List<FullArticle> Articles);
}

/// <param name="Path">The parts of the law that contain the article, from the outside in.</param>
/// <param name="Text">Its paragraphs, word for word.</param>
public sealed record FullArticle(string No, List<string> Path, string Heading, List<string> Text);

/// <param name="Rules">The titles of the rules that rest on this article.</param>
public sealed record LawSearchResult(
    string Law, string LawNumber, string Article, string Heading, List<string> Text, string Url, List<string> Rules);
