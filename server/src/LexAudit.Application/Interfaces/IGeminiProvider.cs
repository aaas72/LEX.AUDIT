using System.Threading;
using System.Threading.Tasks;

namespace LexAudit.Application.Interfaces;

public interface IGeminiProvider
{
    /// <summary>The model that answers, recorded with every report.</summary>
    string Model { get; }

    /// <summary>Sends a prompt and returns JSON text that follows the given JSON Schema.</summary>
    Task<string> GenerateJsonAsync(string systemInstruction, string userPrompt, object jsonSchema, string apiKey, CancellationToken ct);

    /// <summary>
    /// Validates the provided Gemini API key by making a lightweight API call.
    /// </summary>
    Task<bool> ValidateApiKeyAsync(string apiKey, CancellationToken ct);
}
