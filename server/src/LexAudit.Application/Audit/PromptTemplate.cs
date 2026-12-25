using System;
using System.Text.RegularExpressions;

namespace LexAudit.Application.Audit;

public static class PromptTemplate
{
    /// <summary>
    /// Replaces {0}, {1}... in one pass. Unlike string.Format, it leaves the JSON braces in a prompt alone,
    /// and it never expands placeholders that appear inside the contract text.
    /// </summary>
    public static string Fill(string template, params object[] values) =>
        Regex.Replace(template, @"\{(\d+)\}", match =>
            int.TryParse(match.Groups[1].Value, out var index) && index < values.Length
                ? values[index].ToString() ?? string.Empty
                : match.Value);
}
