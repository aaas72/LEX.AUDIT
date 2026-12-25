namespace LexAudit.Application.Audit;

public static class AuditLanguage
{
    /// <summary>Turns an Accept-Language value such as "ar-EG,ar;q=0.9" into ar, tr or en.</summary>
    public static string Normalize(string? acceptLanguage)
    {
        var value = acceptLanguage?.TrimStart().ToLowerInvariant() ?? string.Empty;
        if (value.StartsWith("ar")) return "ar";
        if (value.StartsWith("tr")) return "tr";
        return "en";
    }

    /// <summary>The language name to use in prompts.</summary>
    public static string PromptName(string language) => language switch
    {
        "ar" => "Arabic",
        "tr" => "Turkish",
        _ => "English"
    };
}
