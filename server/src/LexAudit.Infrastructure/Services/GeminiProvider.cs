using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using LexAudit.Application.Interfaces;
using Microsoft.Extensions.Configuration;

namespace LexAudit.Infrastructure.Services;

public class GeminiProvider : IGeminiProvider
{
    private const string DefaultUrl = "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.1-pro-preview:generateContent";
    private const string ModelsUrl = "https://generativelanguage.googleapis.com/v1beta/models";
    private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(8)];

    private readonly HttpClient _httpClient;
    private readonly string _url;

    public GeminiProvider(HttpClient httpClient, IConfiguration config)
    {
        _httpClient = httpClient;
        // Older settings end with "?key=". The key now goes in a header, where it stays out of logs.
        _url = Regex.Replace(config["Gemini:BaseUrl"] ?? DefaultUrl, @"\?key=$", "");
        Model = Regex.Match(_url, "models/([^:/]+)").Groups[1].Value;
    }

    public string Model { get; }

    public async Task<string> GenerateJsonAsync(
        string systemInstruction, string userPrompt, object jsonSchema, string apiKey, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(apiKey))
        {
            throw new InvalidOperationException("Gemini API Key is required.");
        }

        var payload = new
        {
            systemInstruction = new { parts = new[] { new { text = systemInstruction } } },
            contents = new[] { new { role = "user", parts = new[] { new { text = userPrompt } } } },
            generationConfig = new { responseMimeType = "application/json", responseJsonSchema = jsonSchema }
        };

        for (var attempt = 0; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _url) { Content = JsonContent.Create(payload) };
            request.Headers.Add("x-goog-api-key", apiKey);
            using var response = await _httpClient.SendAsync(request, ct);

            if (response.IsSuccessStatusCode)
            {
                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                return ReadText(doc.RootElement);
            }

            var busy = response.StatusCode is HttpStatusCode.TooManyRequests or >= HttpStatusCode.InternalServerError;
            if (!busy || attempt >= RetryDelays.Length)
            {
                throw new HttpRequestException(
                    $"Gemini API error {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(ct)}", null, response.StatusCode);
            }

            await Task.Delay(RetryDelays[attempt], ct);
        }
    }

    private static string ReadText(JsonElement answer)
    {
        if (!answer.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
        {
            throw new InvalidOperationException("Gemini blocked the request and returned no answer.");
        }

        var candidate = candidates[0];
        if (candidate.TryGetProperty("finishReason", out var reason) && reason.GetString() is not ("STOP" or null))
        {
            throw new InvalidOperationException($"Gemini stopped early: {reason.GetString()}.");
        }

        return string.Concat(candidate.GetProperty("content").GetProperty("parts").EnumerateArray()
            .Where(part => part.TryGetProperty("text", out _))
            .Select(part => part.GetProperty("text").GetString()));
    }

    public async Task<bool> ValidateApiKeyAsync(string apiKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) return false;

        try
        {
            // Lightweight call to fetch models to verify the API key is active
            using var request = new HttpRequestMessage(HttpMethod.Get, ModelsUrl);
            request.Headers.Add("x-goog-api-key", apiKey);
            using var response = await _httpClient.SendAsync(request, ct);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}
