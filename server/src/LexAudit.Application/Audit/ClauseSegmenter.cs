using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using LexAudit.Application.Interfaces;

namespace LexAudit.Application.Audit;

public record Clause(string Id, int Page, string Text);

/// <summary>Splits the lines of a contract into clauses, using numbering first and spacing second.</summary>
public static class ClauseSegmenter
{
    private const int HeadingLength = 60;

    // "1.", "2.3", "4.1.2)", "(a)", "Article 5", "المادة (3)", "البند الأول", "MADDE 7"
    private static readonly Regex Numbered = new(
        @"^\s*(\d{1,2}(\.\d{1,2}){1,3}[.)\-]?\s|\d{1,2}\s?[.)\-](\s|$|\p{L})|\(\s?(\d{1,2}|[a-z]|[ivx]{1,4})\s?\)\s" +
        @"|(article|section|clause|madde)\s+\d+|(المادة|البند|الفقرة|مادة|بند)\s+(\(?\s?\d+|(ال)?(أول|ثان|ثالث|رابع|خامس|سادس|سابع|ثامن|تاسع|عاشر|حادي)))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex PageNumber = new(
        @"^\W*(page|sayfa|صفحة)?\W*\d{1,3}\W*((of|/|من)\W*\d{1,3})?\W*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static List<Clause> Split(ExtractedDocument document)
    {
        var clauses = new List<(int Page, StringBuilder Text)>();
        TextLine? previous = null;

        foreach (var line in WithoutHeadersAndFooters(document))
        {
            var current = clauses.Count > 0 ? clauses[^1].Text : null;
            var starts = current == null
                || (Numbered.IsMatch(line.Text) && !IsNumberOnly(current.ToString()))
                || (StartsBlock(line, previous!) && !IsHeading(current.ToString()) && EndsSentence(current.ToString()));

            if (starts) clauses.Add((line.Page, new StringBuilder(line.Text)));
            else current!.Append(' ').Append(line.Text);
            previous = line;
        }

        return clauses
            .Select(c => (c.Page, Text: c.Text.ToString().Trim()))
            .Where(c => c.Text.Count(char.IsLetter) >= 10)
            .Select((c, i) => new Clause($"C{i + 1:D3}", c.Page, c.Text))
            .ToList();
    }

    private static bool StartsBlock(TextLine line, TextLine previous) => line.StartsBlock || line.Page != previous.Page;

    private static bool IsNumberOnly(string text) => !text.Any(char.IsLetter);

    private static bool IsHeading(string text) => text.Length <= HeadingLength && !EndsSentence(text) || IsNumberOnly(text);

    private static bool EndsSentence(string text) => text.TrimEnd().EndsWith('.') || ".;:؛!?؟".Contains(text.TrimEnd()[^1]);

    private static IEnumerable<TextLine> WithoutHeadersAndFooters(ExtractedDocument document)
    {
        // A header or footer is the same first or last line on most pages, apart from its page number
        var edges = document.Lines
            .GroupBy(l => l.Page)
            .SelectMany(page => page.Take(2).Concat(page.TakeLast(2)).Select(l => Key(l.Text)).Distinct())
            .GroupBy(key => key)
            .Where(g => document.PageCount >= 2 && g.Count() > document.PageCount / 2)
            .Select(g => g.Key)
            .ToHashSet();

        // A bare "3." can be a clause number on its own line, so only page numbers at a page edge are dropped
        var edgeLines = document.Lines
            .GroupBy(l => l.Page)
            .SelectMany(page => new[] { page.First(), page.Last() })
            .ToHashSet(ReferenceEqualityComparer.Instance);

        return document.Lines.Where(l =>
            !edges.Contains(Key(l.Text)) &&
            !(edgeLines.Contains(l) && PageNumber.IsMatch(l.Text) && !l.Text.TrimEnd().EndsWith('.')));
    }

    private static string Key(string text) => Regex.Replace(text, @"\d+", "#").Trim();
}
