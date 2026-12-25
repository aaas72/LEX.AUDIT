using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace LexAudit.Infrastructure.Services;

public readonly record struct Glyph(string Text, double Left, double Right, double Size);

/// <summary>Turns glyphs in the order they are drawn, left to right, into text in the order it is read.</summary>
public static class BidiText
{
    private const double WordGap = 0.2; // in font sizes

    /// <param name="pageIsRightToLeft">Decides the direction of a line without letters, such as a clause number.</param>
    public static string ToReadingOrder(IReadOnlyList<Glyph> glyphs, bool pageIsRightToLeft)
    {
        var units = new List<string>();
        for (var i = 0; i < glyphs.Count; i++)
        {
            if (i > 0 && glyphs[i].Left - glyphs[i - 1].Right > glyphs[i].Size * WordGap) units.Add(" ");

            // Arabic letters are often stored as their drawn shapes. Vowel marks sit above other letters, so their order is unreliable.
            var text = Regex.Replace(glyphs[i].Text, "[\u064B-\u0652\u0670\u0640\uFE70-\uFE7F\u200E\u200F\u202A-\u202E]", "");
            text = text.Normalize(NormalizationForm.FormKC);
            if (text.Length > 0) units.Add(text);
        }

        var rightToLeft = glyphs.Any(g => g.Text.Any(char.IsLetter)) ? IsRightToLeft(glyphs) : pageIsRightToLeft;
        var ordered = new List<string>();
        foreach (var run in SplitRuns(units, rightToLeft))
        {
            var text = string.Concat(run.IsRightToLeft ? Enumerable.Reverse(run.Units) : run.Units);
            if (rightToLeft) ordered.Insert(0, text);
            else ordered.Add(text);
        }

        return FixBrackets(Regex.Replace(string.Concat(ordered), @"\s+", " ").Trim());
    }

    // Some files store the drawn shape of a bracket in right-to-left text and others store its meaning
    private static string FixBrackets(string text)
    {
        var firstOpen = text.IndexOf('(');
        var firstClose = text.IndexOf(')');
        var reversed = firstOpen >= 0 && firstClose >= 0 && firstClose < firstOpen && text.LastIndexOf('(') > text.LastIndexOf(')');
        return !reversed ? text : string.Concat(text.Select(c => c switch { '(' => ')', ')' => '(', _ => c }));
    }

    public static bool IsRightToLeft(IEnumerable<Glyph> glyphs)
    {
        int rtl = 0, ltr = 0;
        foreach (var glyph in glyphs)
        {
            if (IsRtl(glyph.Text)) rtl++;
            else if (glyph.Text.Any(char.IsLetter)) ltr++;
        }

        return rtl > ltr;
    }

    private static IEnumerable<(bool IsRightToLeft, List<string> Units)> SplitRuns(List<string> units, bool rightToLeft)
    {
        var start = 0;
        while (start < units.Count)
        {
            // A run in the other direction starts and ends with a letter or digit of that direction
            var end = start;
            if (IsOpposite(units[start], rightToLeft))
            {
                var hasLetter = false;
                for (var i = start; i < units.Count; i++)
                {
                    if (IsOpposite(units[i], rightToLeft))
                    {
                        hasLetter |= units[i].Any(char.IsLetter);
                        end = i;
                    }
                    else if (IsStrong(units[i], rightToLeft) || (units[i] == " " && !ContinuesPhrase(units, i, hasLetter, rightToLeft)))
                    {
                        break;
                    }
                }

                yield return (!rightToLeft, units.GetRange(start, end - start + 1));
            }
            else
            {
                while (end + 1 < units.Count && !IsOpposite(units[end + 1], rightToLeft)) end++;
                yield return (rightToLeft, units.GetRange(start, end - start + 1));
            }

            start = end + 1;
        }
    }

    // "USD 10" is one phrase inside Arabic text, but two numbers with a space between them are not
    private static bool ContinuesPhrase(List<string> units, int space, bool hasLetter, bool rightToLeft)
    {
        if (hasLetter || !rightToLeft) return true;
        for (var i = space + 1; i < units.Count && units[i] != " "; i++)
        {
            if (units[i].Any(char.IsLetter)) return !IsRtl(units[i]);
        }

        return false;
    }

    private static bool IsOpposite(string unit, bool rightToLeft) =>
        rightToLeft ? !IsRtl(unit) && unit.Any(char.IsLetterOrDigit) : IsRtl(unit);

    private static bool IsStrong(string unit, bool rightToLeft) =>
        rightToLeft ? IsRtl(unit) : unit.Any(char.IsLetter) && !IsRtl(unit);

    private static bool IsRtl(string text) => text.Any(c =>
        c is >= '\u0590' and <= '\u08FF' or >= '\uFB1D' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFC'
        && !char.IsDigit(c) && !char.IsPunctuation(c));
}
