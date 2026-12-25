using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using LexAudit.Domain.Entities;
using LexAudit.Application.Interfaces;

namespace LexAudit.Application.Audit.Pipeline;

public class Stage0_GatekeeperValidator
{
    private readonly IPdfExtractor _pdfExtractor;
    private readonly IGeminiProvider _geminiProvider;

    public Stage0_GatekeeperValidator(IPdfExtractor pdfExtractor, IGeminiProvider geminiProvider)
    {
        _pdfExtractor = pdfExtractor;
        _geminiProvider = geminiProvider;
    }

    public async Task<(bool isValid, string errorMessage)> ValidateAsync(Contract contract, Stream fileStream, string language, CancellationToken ct)
    {
        // 1. Check Heuristics (Size and Text)
        var (isText, pageCount) = _pdfExtractor.ExtractHeuristics(fileStream);
        if (pageCount == 0)
        {
            return (false, "AUDIT.UPLOAD.ERROR_UNREADABLE");
        }
        
        contract.PageCount = pageCount; // Update entity count

        if (!isText)
        {
            return (false, "AUDIT.UPLOAD.ERROR_SCANNED");
        }

        // 2. Quota Check Removed (BYOK)
        // No page limits when using Bring Your Own Key.

        // 3. Gemini Gatekeeper (AI Validation)
        var paragraphs = await _pdfExtractor.ExtractParagraphsAsync(fileStream, ct);
        var sampleText = string.Join("\n\n", paragraphs.Take(5)); 
        
        if (string.IsNullOrWhiteSpace(sampleText))
        {
             return (false, "AUDIT.UPLOAD.ERROR_SCANNED");
        }

        var systemPrompt = @"You are a strict Gatekeeper for a legal contract auditing system.
Your job is to determine if the provided text looks like a legal contract, agreement, Terms of Service, Privacy Policy, or NDA.
If the text is obviously a cooking recipe, a casual letter, a random article, or a non-legal document, you must reject it.
Respond STRICTLY in JSON format:
{
  ""isContract"": true or false,
  ""reason"": ""If false, explain in {0} why this document is rejected. If true, leave empty.""
}";

        var apiKey = contract.User?.GeminiApiKey ?? string.Empty;
        var response = await _geminiProvider.GenerateContentAsync(
            PromptTemplate.Fill(systemPrompt, AuditLanguage.PromptName(language)), sampleText, apiKey, ct);
        
        // An unreadable answer must not block a legitimate contract
        var result = ModelJson.Parse<GatekeeperResult>(response);
        if (result is { IsContract: false })
        {
            return (false, string.IsNullOrWhiteSpace(result.Reason) ? "AUDIT.UPLOAD.ERROR_NOT_CONTRACT" : result.Reason);
        }

        return (true, string.Empty);
    }
    
    private class GatekeeperResult 
    {
        public bool IsContract { get; set; }
        public string? Reason { get; set; }
    }
}
