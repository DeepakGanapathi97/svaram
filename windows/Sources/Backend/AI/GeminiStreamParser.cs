using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Svaram.Models;

namespace Svaram.AI;

/// <summary>Parses Gemini JSON/SSE payloads, streams decision tags, and redacts API secrets from error text.</summary>
public static partial class GeminiStreamParser
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Parses candidate text parts (excluding thought parts) and token usage metadata from UTF-8 JSON bytes.</summary>
    // macOS: GeminiStreamParser.parseCandidatesAndUsage
    public static (string Text, string RawJoinedText, GeminiUsageMetadata? Usage) ParseCandidatesAndUsage(ReadOnlySpan<byte> utf8Json)
    {
        if (utf8Json.IsEmpty || !TryParseJsonObject(utf8Json, out JsonDocument? doc))
        {
            return (string.Empty, string.Empty, null);
        }

        using (doc)
        {
            return ExtractCandidatesAndUsage(doc.RootElement);
        }
    }

    /// <summary>Parses candidate text parts (excluding thought parts) and token usage metadata from a JSON string.</summary>
    // macOS: GeminiStreamParser.parseCandidatesAndUsage
    public static (string Text, string RawJoinedText, GeminiUsageMetadata? Usage) ParseCandidatesAndUsage(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return (string.Empty, string.Empty, null);
        }

        if (!TryParseJsonObject(json, out JsonDocument? doc))
        {
            return (string.Empty, string.Empty, null);
        }

        using (doc)
        {
            return ExtractCandidatesAndUsage(doc.RootElement);
        }
    }

    /// <summary>Extracts the completed decision tag string once its closing quote has arrived in streamed JSON.</summary>
    // macOS: GeminiStreamParser.extractCompletedDecisionTag
    public static string? ExtractCompletedDecisionTag(string? partialJson)
    {
        if (string.IsNullOrEmpty(partialJson))
        {
            return null;
        }

        int keyIdx = partialJson.IndexOf("\"decision\"", StringComparison.Ordinal);
        if (keyIdx < 0)
        {
            return null;
        }

        int idx = keyIdx + "\"decision\"".Length;
        while (idx < partialJson.Length && char.IsWhiteSpace(partialJson[idx]))
        {
            idx++;
        }

        if (idx >= partialJson.Length || partialJson[idx] != ':')
        {
            return null;
        }

        idx++;
        while (idx < partialJson.Length && char.IsWhiteSpace(partialJson[idx]))
        {
            idx++;
        }

        if (idx >= partialJson.Length || partialJson[idx] != '"')
        {
            return null;
        }

        idx++;
        StringBuilder value = new();
        bool escaping = false;

        while (idx < partialJson.Length)
        {
            char ch = partialJson[idx];
            if (escaping)
            {
                escaping = false;
                value.Append(ch);
            }
            else if (ch == '\\')
            {
                escaping = true;
            }
            else if (ch == '"')
            {
                string clean = value.ToString().Trim();
                return clean.Length == 0 ? null : clean;
            }
            else
            {
                value.Append(ch);
            }

            idx++;
        }

        return null;
    }

    /// <summary>Redacts URL query key parameters and Google API keys from diagnostic text.</summary>
    // macOS: GeminiStreamParser.redactSecrets
    public static string RedactSecrets(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        string result = KeyQuerySecretRegex().Replace(raw, "$1[REDACTED]");
        result = GoogleApiKeyRegex().Replace(result, "[REDACTED_API_KEY]");
        return result;
    }

    /// <summary>Extracts and redacts an API or proxy error message from UTF-8 response bytes.</summary>
    // macOS: GeminiStreamParser.extractErrorMessage
    public static string? ExtractErrorMessage(ReadOnlySpan<byte> utf8Data)
    {
        if (TryParseJsonObject(utf8Data, out JsonDocument? doc))
        {
            using (doc)
            {
                return ExtractErrorFromJsonObject(doc.RootElement);
            }
        }

        try
        {
            string plain = StrictUtf8.GetString(utf8Data);
            return RedactSecrets(plain);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    /// <summary>Extracts and redacts an API or proxy error message from raw response text.</summary>
    // macOS: GeminiStreamParser.extractErrorMessage
    public static string? ExtractErrorMessage(string? rawText)
    {
        if (rawText is null)
        {
            return null;
        }

        if (TryParseJsonObject(rawText, out JsonDocument? doc))
        {
            using (doc)
            {
                return ExtractErrorFromJsonObject(doc.RootElement);
            }
        }

        return RedactSecrets(rawText);
    }

    internal static (string? Message, string? ErrorStatus, string? ErrorReason) ExtractErrorDetails(ReadOnlySpan<byte> utf8Data)
    {
        if (TryParseJsonObject(utf8Data, out JsonDocument? doc))
        {
            using (doc)
            {
                JsonElement root = doc.RootElement;
                string? msg = ExtractErrorFromJsonObject(root);
                string? status = null;
                string? reason = null;

                if (root.TryGetProperty("error", out JsonElement errObj) && errObj.ValueKind == JsonValueKind.Object)
                {
                    if (errObj.TryGetProperty("status", out JsonElement statusEl) && statusEl.ValueKind == JsonValueKind.String)
                    {
                        status = statusEl.GetString();
                    }

                    if (errObj.TryGetProperty("details", out JsonElement detailsEl) && detailsEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement detail in detailsEl.EnumerateArray())
                        {
                            if (detail.ValueKind == JsonValueKind.Object
                                && detail.TryGetProperty("reason", out JsonElement reasonEl)
                                && reasonEl.ValueKind == JsonValueKind.String)
                            {
                                string? candidate = reasonEl.GetString();
                                if (!string.IsNullOrWhiteSpace(candidate))
                                {
                                    reason = candidate.Trim();
                                    break;
                                }
                            }
                        }
                    }
                }
                else if (root.TryGetProperty("status", out JsonElement topStatus) && topStatus.ValueKind == JsonValueKind.String)
                {
                    status = topStatus.GetString();
                }

                return (
                    msg,
                    string.IsNullOrWhiteSpace(status) ? null : status.Trim(),
                    reason);
            }
        }

        try
        {
            string plain = StrictUtf8.GetString(utf8Data);
            return (string.IsNullOrWhiteSpace(plain) ? null : RedactSecrets(plain), null, null);
        }
        catch (DecoderFallbackException)
        {
            return (null, null, null);
        }
    }

    private static (string Text, string RawJoinedText, GeminiUsageMetadata? Usage) ExtractCandidatesAndUsage(JsonElement root)
    {
        GeminiUsageMetadata? usageMeta = null;
        if (root.TryGetProperty("usageMetadata", out JsonElement usage) && usage.ValueKind == JsonValueKind.Object)
        {
            int prompt = TryGetInt32(usage, "promptTokenCount") ?? 0;
            int cand = TryGetInt32(usage, "candidatesTokenCount") ?? 0;
            int thoughts = TryGetInt32(usage, "thoughtsTokenCount") ?? 0;
            int total = TryGetInt32(usage, "totalTokenCount") ?? (prompt + cand + thoughts);
            usageMeta = new GeminiUsageMetadata(
                promptTokenCount: prompt,
                candidatesTokenCount: cand,
                totalTokenCount: total,
                thoughtsTokenCount: thoughts);
        }

        if (!root.TryGetProperty("candidates", out JsonElement candidates)
            || candidates.ValueKind != JsonValueKind.Array
            || candidates.GetArrayLength() == 0)
        {
            return (string.Empty, string.Empty, usageMeta);
        }

        JsonElement first = candidates[0];
        if (first.ValueKind != JsonValueKind.Object
            || !first.TryGetProperty("content", out JsonElement content)
            || content.ValueKind != JsonValueKind.Object
            || !content.TryGetProperty("parts", out JsonElement parts)
            || parts.ValueKind != JsonValueKind.Array)
        {
            return (string.Empty, string.Empty, usageMeta);
        }

        StringBuilder joined = new();
        foreach (JsonElement part in parts.EnumerateArray())
        {
            if (part.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (part.TryGetProperty("thought", out JsonElement thoughtEl) && thoughtEl.ValueKind == JsonValueKind.True)
            {
                continue;
            }

            if (part.TryGetProperty("text", out JsonElement textEl) && textEl.ValueKind == JsonValueKind.String)
            {
                joined.Append(textEl.GetString());
            }
        }

        string rawJoined = joined.ToString();
        return (rawJoined.Trim(), rawJoined, usageMeta);
    }

    private static string? ExtractErrorFromJsonObject(JsonElement root)
    {
        if (root.TryGetProperty("error", out JsonElement err)
            && err.ValueKind == JsonValueKind.Object
            && err.TryGetProperty("message", out JsonElement errMsg)
            && errMsg.ValueKind == JsonValueKind.String)
        {
            return RedactSecrets(errMsg.GetString());
        }

        if (root.TryGetProperty("message", out JsonElement msg) && msg.ValueKind == JsonValueKind.String)
        {
            return RedactSecrets(msg.GetString());
        }

        return null;
    }

    private static int? TryGetInt32(JsonElement obj, string propertyName) =>
        obj.TryGetProperty(propertyName, out JsonElement el)
        && el.ValueKind == JsonValueKind.Number
        && el.TryGetInt32(out int value)
            ? value
            : null;

    private static bool TryParseJsonObject(ReadOnlySpan<byte> utf8Bytes, out JsonDocument doc)
    {
        doc = null!;
        if (utf8Bytes.IsEmpty)
        {
            return false;
        }

        try
        {
            Utf8JsonReader reader = new(utf8Bytes);
            if (!JsonDocument.TryParseValue(ref reader, out JsonDocument? parsed))
            {
                return false;
            }

            if (reader.Read() || parsed.RootElement.ValueKind != JsonValueKind.Object)
            {
                parsed.Dispose();
                return false;
            }

            doc = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryParseJsonObject(string json, out JsonDocument doc)
    {
        doc = null!;
        if (string.IsNullOrWhiteSpace(json) || MarkdownSanitizer.ContainsLoneSurrogate(json))
        {
            return false;
        }

        try
        {
            JsonDocument parsed = JsonDocument.Parse(json);
            if (parsed.RootElement.ValueKind != JsonValueKind.Object)
            {
                parsed.Dispose();
                return false;
            }

            doc = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    [GeneratedRegex(@"([?&]key=)[^&\s""']+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KeyQuerySecretRegex();

    [GeneratedRegex(@"AIza[0-9A-Za-z\-_]{8,}", RegexOptions.CultureInvariant)]
    private static partial Regex GoogleApiKeyRegex();
}
