using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using LexAudit.Application.Audit.Rules;

namespace LexAudit.Application.Audit.Pipeline;

/// <summary>Checks what the model reports against the contract itself, without using a model.</summary>
public static class EvidenceChecker
{
    /// <summary>
    /// Returns the fact with a quote taken from the contract. If the quote or the number is not in the clause,
    /// the fact is kept but marked for human review, because dropping it could hide a real risk.
    /// </summary>
    public static ClauseFact Check(ClauseFact fact, Clause clause)
    {
        var quote = FindQuote(clause.Text, fact.Quote);
        if (quote == null)
        {
            return fact with { Quote = clause.Text, Value = null, Unit = null, NeedsReview = true };
        }

        // Numbers can also be written as words, so only a quote with digits can contradict the reported value
        var numbers = Numbers(quote);
        if (fact.Value != null && numbers.Count > 0 && !numbers.Contains(fact.Value.Value))
        {
            return fact with { Quote = quote, Value = null, Unit = null, NeedsReview = true };
        }

        return fact with { Quote = quote };
    }

    /// <summary>Finds the quote in the text, ignoring spacing, case and letter variants, and returns the original wording.</summary>
    public static string? FindQuote(string text, string quote)
    {
        var (haystack, positions) = Simplify(text);
        var (needle, _) = Simplify(quote);
        if (needle.Length < 4) return null;

        var index = haystack.IndexOf(needle, System.StringComparison.Ordinal);
        if (index < 0) return null;

        var start = positions[index];
        var end = positions[index + needle.Length - 1];
        // Take the closing mark along, such as a full stop or a percent sign
        if (end + 1 < text.Length && ".%٪؟)".Contains(text[end + 1])) end++;
        return text[start..(end + 1)];
    }

    private static (string Text, List<int> Positions) Simplify(string text)
    {
        var result = new StringBuilder();
        var positions = new List<int>();
        for (var i = 0; i < text.Length; i++)
        {
            foreach (var c in text[i].ToString().Normalize(NormalizationForm.FormKC).ToLowerInvariant())
            {
                var simple = c switch
                {
                    'أ' or 'إ' or 'آ' => 'ا',
                    'ى' or 'ئ' => 'ي',
                    'ؤ' => 'و',
                    'ة' => 'ه',
                    'ı' => 'i',
                    _ => char.IsDigit(c) ? (char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c)) : c
                };
                if (!char.IsLetterOrDigit(simple)) continue;
                result.Append(simple);
                positions.Add(i);
            }
        }

        return (result.ToString(), positions);
    }

    private static HashSet<double> Numbers(string text)
    {
        var digits = string.Concat(text.Select(c =>
            char.IsDigit(c) ? CharUnicodeInfo.GetDecimalDigitValue(c).ToString(CultureInfo.InvariantCulture)
            : c == '٫' ? "." : c == '٬' ? "," : c.ToString()));

        var numbers = new HashSet<double>();
        foreach (Match match in Regex.Matches(digits, @"\d+([.,]\d+)*"))
        {
            // "1,000.50" and "1.000,50" are both in use, so either reading counts
            foreach (var reading in new[] { match.Value.Replace(",", ""), match.Value.Replace(".", "").Replace(',', '.') })
            {
                if (double.TryParse(reading, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) numbers.Add(number);
            }
        }

        return numbers;
    }
}
