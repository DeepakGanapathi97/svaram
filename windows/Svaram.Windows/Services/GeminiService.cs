using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Svaram.Windows.Models;

namespace Svaram.Windows.Services;

public sealed class GeminiService
{
    public static readonly GeminiService Shared = new();
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(45) };

    public async Task<List<string>> VerifyApiKeyAsync(string apiKey)
    {
        string cleanKey = apiKey.Trim();
        string url = "https://generativelanguage.googleapis.com/v1beta/models";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("x-goog-api-key", cleanKey);

        using var resp = await _http.SendAsync(request);
        string body = await resp.Content.ReadAsStringAsync();

        if (!resp.IsSuccessStatusCode)
        {
            string safeMsg = RedactKey(body, cleanKey);
            throw new InvalidOperationException($"Gemini API verification failed ({(int)resp.StatusCode}): {safeMsg}");
        }

        var models = new List<string>();
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("models", out var arr))
        {
            foreach (var item in arr.EnumerateArray())
            {
                if (item.TryGetProperty("name", out var nameProp))
                {
                    string name = nameProp.GetString() ?? "";
                    if (name.StartsWith("models/")) name = name["models/".Length..];
                    if (name.StartsWith("gemini")) models.Add(name);
                }
            }
        }
        return models;
    }

    public async Task<SinglePassResult> ProcessAudioAsync(
        byte[] wavData,
        string apiKey,
        string modelId,
        OutputMode mode,
        string customSystemInstruction,
        ActiveAppContext appContext,
        IReadOnlyList<string> dictionaryTerms)
    {
        string cleanKey = apiKey.Trim();
        string cleanModel = string.IsNullOrWhiteSpace(modelId) ? "gemini-3.5-flash-lite" : modelId.Trim();
        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(cleanModel)}:generateContent";

        string base64Audio = Convert.ToBase64String(wavData);
        string systemPrompt = SmartPromptBuilder.BuildSystemInstruction(
            mode,
            skipPolishing: mode == OutputMode.Direct,
            appContext: appContext,
            dictionaryTerms: dictionaryTerms,
            customInstruction: customSystemInstruction,
            includeCursorContext: true);

        var payload = new
        {
            system_instruction = new
            {
                parts = new[] { new { text = systemPrompt } }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new object[]
                    {
                        new { inline_data = new { mime_type = "audio/wav", data = base64Audio } },
                        new { text = "Listen to this audio and return the structured response." }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.2,
                responseMimeType = (mode == OutputMode.Direct) ? "text/plain" : "application/json"
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("x-goog-api-key", cleanKey);
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var resp = await _http.SendAsync(request);
        string respJson = await resp.Content.ReadAsStringAsync();

        if (!resp.IsSuccessStatusCode)
        {
            string safeMsg = RedactKey(respJson, cleanKey);
            throw new InvalidOperationException($"Gemini API error ({(int)resp.StatusCode}): {safeMsg}");
        }

        using var doc = JsonDocument.Parse(respJson);
        string rawText = "";

        if (doc.RootElement.TryGetProperty("candidates", out var cands) && cands.GetArrayLength() > 0)
        {
            var cand = cands[0];
            if (cand.TryGetProperty("content", out var content) &&
                content.TryGetProperty("parts", out var parts) &&
                parts.GetArrayLength() > 0 &&
                parts[0].TryGetProperty("text", out var textProp))
            {
                rawText = textProp.GetString() ?? "";
            }
        }

        if (mode == OutputMode.Direct)
        {
            return new SinglePassResult(rawText.Trim(), rawText.Trim(), "Direct", "Ready");
        }

        return SmartPromptBuilder.ParseResponse(rawText, mode);
    }

    public async Task<string> TransformTextAsync(
        string sourceText,
        string apiKey,
        string modelId,
        OutputMode targetMode,
        string customSystemInstruction,
        IReadOnlyList<string> dictionaryTerms)
    {
        string cleanKey = apiKey.Trim();
        string cleanModel = string.IsNullOrWhiteSpace(modelId) ? "gemini-3.5-flash-lite" : modelId.Trim();
        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(cleanModel)}:generateContent";

        string termsBlock = (dictionaryTerms != null && dictionaryTerms.Count > 0)
            ? $"\nPersonal Dictionary: {string.Join(", ", dictionaryTerms)}"
            : "";

        string instruction = string.IsNullOrWhiteSpace(customSystemInstruction)
            ? targetMode.DefaultSystemInstruction()
            : customSystemInstruction;

        var payload = new
        {
            system_instruction = new
            {
                parts = new[] { new { text = $"{instruction}{termsBlock}\nReturn ONLY the transformed text without markdown code blocks, prefixes, or commentary." } }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new object[]
                    {
                        new { text = sourceText }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.2
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("x-goog-api-key", cleanKey);
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var resp = await _http.SendAsync(request);
        string respJson = await resp.Content.ReadAsStringAsync();

        if (!resp.IsSuccessStatusCode)
        {
            string safeMsg = RedactKey(respJson, cleanKey);
            throw new InvalidOperationException($"Gemini API error ({(int)resp.StatusCode}): {safeMsg}");
        }

        using var doc = JsonDocument.Parse(respJson);
        string rawText = doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString() ?? "";

        return rawText.Trim();
    }

    private static string RedactKey(string text, string key)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(key)) return text;
        return text.Replace(key, "[REDACTED_API_KEY]");
    }
}
