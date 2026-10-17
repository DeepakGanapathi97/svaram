using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Svaram.Windows.Models;

namespace Svaram.Windows.Services;

public sealed record GeminiAudioResult(string OriginalTranscript, string StructuredOutput);

/// <summary>
/// Zero-local-LLM Gemini API service for Svaram on Windows.
/// Sends 16 kHz mono WAV audio + UI Automation window context directly to the user's Gemini API key.
/// </summary>
public sealed class GeminiService
{
    public static readonly GeminiService Shared = new();
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(45) };

    public async Task<List<string>> VerifyApiKeyAsync(string apiKey)
    {
        string url = $"https://generativelanguage.googleapis.com/v1beta/models?key={Uri.EscapeDataString(apiKey.Trim())}";
        using var resp = await _http.GetAsync(url);
        string body = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Gemini API verification failed ({(int)resp.StatusCode}). Check your API key.");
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

    public async Task<GeminiAudioResult> ProcessAudioAsync(
        byte[] wavData,
        string apiKey,
        string modelId,
        OutputMode mode,
        string customSystemInstruction,
        ActiveAppContext appContext,
        IReadOnlyList<string> dictionaryTerms)
    {
        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(modelId)}:generateContent?key={Uri.EscapeDataString(apiKey.Trim())}";
        string base64Audio = Convert.ToBase64String(wavData);
        string termsBlock = dictionaryTerms.Count > 0
            ? $"Personal Dictionary / Preferred Spelling: {string.Join(", ", dictionaryTerms)}"
            : "";

        string systemPrompt = $"""
            {customSystemInstruction}
            {termsBlock}

            Active Target Application: {appContext.AppName} ({appContext.WindowTitle})
            Selected Text in Target App: {appContext.SelectedText}
            Surrounding Cursor Context: {appContext.SurroundingText}

            Return strictly valid JSON with two string fields:
            - "originalTranscript": exact verbatim transcript of what the speaker said
            - "structuredOutput": the final {mode.Title()} output ready to paste directly at the user's cursor
            """;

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
                        new { text = "Process this voice recording and return JSON with originalTranscript and structuredOutput." }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.2,
                responseMimeType = "application/json"
            }
        };

        using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var resp = await _http.PostAsync(url, content);
        string respJson = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Gemini API error ({(int)resp.StatusCode}): {respJson}");
        }

        using var doc = JsonDocument.Parse(respJson);
        string rawText = doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString() ?? "{}";

        using var inner = JsonDocument.Parse(rawText);
        string transcript = inner.RootElement.TryGetProperty("originalTranscript", out var tProp)
            ? tProp.GetString() ?? ""
            : "";
        string structured = inner.RootElement.TryGetProperty("structuredOutput", out var sProp)
            ? sProp.GetString() ?? ""
            : rawText;

        return new GeminiAudioResult(transcript.Trim(), structured.Trim());
    }

    public async Task<string> TransformTextAsync(
        string sourceText,
        string apiKey,
        string modelId,
        OutputMode targetMode,
        string customSystemInstruction,
        IReadOnlyList<string> dictionaryTerms)
    {
        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(modelId)}:generateContent?key={Uri.EscapeDataString(apiKey.Trim())}";
        string termsBlock = dictionaryTerms.Count > 0
            ? $"Personal Dictionary: {string.Join(", ", dictionaryTerms)}"
            : "";

        var payload = new
        {
            system_instruction = new
            {
                parts = new[] { new { text = $"{customSystemInstruction}\n{termsBlock}\nReturn ONLY the transformed text without markdown wrappers or commentary." } }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = sourceText } }
                }
            },
            generationConfig = new { temperature = 0.2 }
        };

        using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var resp = await _http.PostAsync(url, content);
        string respJson = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Gemini API error ({(int)resp.StatusCode})");
        }

        using var doc = JsonDocument.Parse(respJson);
        return (doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString() ?? "").Trim();
    }
}
