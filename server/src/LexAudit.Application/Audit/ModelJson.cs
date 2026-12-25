using System.Text.Json;

namespace LexAudit.Application.Audit;

/// <summary>Reads the JSON that the model returns, with or without a markdown fence around it.</summary>
public static class ModelJson
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static T? Parse<T>(string? text) where T : class
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var json = text.Trim();
        if (json.StartsWith("```"))
        {
            var firstLineEnd = json.IndexOf('\n');
            json = firstLineEnd < 0 ? string.Empty : json[(firstLineEnd + 1)..];
            if (json.TrimEnd().EndsWith("```")) json = json.TrimEnd()[..^3];
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
