using System.Text;
using System.Text.Json;
using Svaram.Models;

namespace Svaram.AI;

/// <summary>Parses single-pass JSON envelopes, truncated streams, and legacy tagged model responses.</summary>
public static class ResponseParser
{
    private static readonly char[] SwiftNewlineChars = ['\n', '\v', '\f', '\r', '\u0085', '\u2028', '\u2029'];
    private static readonly string[] TemplateLinePrefixes = ["line 1:", "line 2:", "line 3:", "line 3+:"];

    /// <summary>Parses raw model output into structured transcript, formatted text, action tag, and display status.</summary>
    // macOS: ResponseParser.parseResponse
    public static SinglePassResult ParseResponse(
        string rawText,
        string appName = "Active App",
        OutputMode fallbackMode = OutputMode.SmartContextual,
        ActiveAppContext? appContext = null,
        string customInstruction = "",
        bool? isCustomInstructionExplicit = null)
    {
        string safeRaw = rawText ?? string.Empty;
        string safeAppName = appName ?? string.Empty;
        ActiveAppContext effectiveContext = appContext ?? ActiveAppContext.Empty;
        string safeInstruction = customInstruction ?? string.Empty;

        string trimmed = safeRaw.Trim();
        if (trimmed.Length == 0)
        {
            return new SinglePassResult(
                originalTranscript: string.Empty,
                structuredOutput: string.Empty,
                actionTag: fallbackMode.GetTitle(),
                displayStatus: fallbackMode.GetCompletedStatusText());
        }

        bool explicitCustom = isCustomInstructionExplicit
            ?? !ModeStylePreset.IsBuiltInSystemInstruction(safeInstruction, fallbackMode);

        if (TryExtractJsonObject(trimmed, out JsonDocument? jsonDoc))
        {
            using (jsonDoc)
            {
                JsonElement root = jsonDoc.RootElement;
                if (LooksLikeEnvelopeDictionary(root, fallbackMode))
                {
                    string orig = MarkdownSanitizer.SanitizeOutput(
                        GetStringPropertyOrEmpty(root, "original_transcript"),
                        allowMarkdownStars: true);
                    string rawDecision = GetStringPropertyOrEmpty(root, "decision").Trim();
                    string tag = rawDecision.Length > 0 ? rawDecision : fallbackMode.GetTitle();
                    bool allowStars = fallbackMode == OutputMode.Direct || MarkdownSanitizer.ShouldAllowMarkdownStars(
                        appContext: effectiveContext,
                        customInstruction: safeInstruction,
                        spokenOrSourceText: orig,
                        isCustomInstructionExplicit: explicitCustom);
                    string cleanFormatted = MarkdownSanitizer.StripAIDashes(
                        MarkdownSanitizer.SanitizeOutput(
                            GetStringPropertyOrEmpty(root, "formatted_text"),
                            allowMarkdownStars: allowStars),
                        allowAIDashes: fallbackMode == OutputMode.Direct);

                    string finalStructured = cleanFormatted.Length == 0 ? orig : cleanFormatted;
                    string finalOriginal = orig.Length == 0 ? finalStructured : orig;
                    return BuildResult(finalOriginal, finalStructured, tag, safeAppName);
                }
            }
        }

        if (LooksLikeTruncatedEnvelope(trimmed)
            && TryRecoverEnvelopeFields(trimmed, fallbackMode, out string recOrig, out string recDecision, out string recFormatted))
        {
            string cleanOrig = MarkdownSanitizer.SanitizeOutput(recOrig, allowMarkdownStars: true);
            bool allowStars = fallbackMode == OutputMode.Direct || MarkdownSanitizer.ShouldAllowMarkdownStars(
                appContext: effectiveContext,
                customInstruction: safeInstruction,
                spokenOrSourceText: cleanOrig,
                isCustomInstructionExplicit: explicitCustom);
            string cleanFormatted = MarkdownSanitizer.StripAIDashes(
                MarkdownSanitizer.SanitizeOutput(recFormatted, allowMarkdownStars: allowStars),
                allowAIDashes: fallbackMode == OutputMode.Direct);
            string finalStructured = cleanFormatted.Length == 0 ? cleanOrig : cleanFormatted;
            string finalOriginal = cleanOrig.Length == 0 ? finalStructured : cleanOrig;
            return BuildResult(finalOriginal, finalStructured, recDecision, safeAppName);
        }

        if (fallbackMode == OutputMode.Direct)
        {
            return BuildResult(trimmed, trimmed, fallbackMode.GetTitle(), safeAppName);
        }

        string originalTranscript = string.Empty;
        string actionTag = fallbackMode.GetTitle();
        List<string> contentLines = [];

        foreach (string line in trimmed.Split(SwiftNewlineChars))
        {
            string lineTrimmed = MarkdownSanitizer.TrimHorizontalWhitespace(line);
            if (TryExtractTagValue(lineTrimmed, "ORIGINAL:", out string origMatch))
            {
                originalTranscript = origMatch;
                continue;
            }

            if (TryExtractTagValue(lineTrimmed, "DECISION:", out string decMatch))
            {
                actionTag = decMatch;
                continue;
            }

            if (IsTemplatePlaceholder(lineTrimmed))
            {
                continue;
            }

            contentLines.Add(line);
        }

        string rawStructured = string.Join('\n', contentLines).Trim();
        string starContextText = originalTranscript.Length == 0 ? rawStructured : originalTranscript;
        bool legacyAllowStars = MarkdownSanitizer.ShouldAllowMarkdownStars(
            appContext: effectiveContext,
            customInstruction: safeInstruction,
            spokenOrSourceText: starContextText,
            isCustomInstructionExplicit: explicitCustom);
        string cleanStructured = MarkdownSanitizer.StripAIDashes(
            MarkdownSanitizer.SanitizeOutput(rawStructured, allowMarkdownStars: legacyAllowStars),
            allowAIDashes: fallbackMode == OutputMode.Direct);
        string legacyFinalStructured = cleanStructured.Length == 0 ? originalTranscript : cleanStructured;
        string legacyFinalOriginal = originalTranscript.Length == 0 ? legacyFinalStructured : originalTranscript;

        return BuildResult(legacyFinalOriginal, legacyFinalStructured, actionTag, safeAppName);
    }

    /// <summary>Recovers formatted text or transcript from leaked or truncated JSON envelopes and clears silence tokens.</summary>
    // macOS: ResponseParser.stripJSONArtifactsIfNeeded
    public static string StripJSONArtifactsIfNeeded(string text, bool allowMarkdownStars = false)
    {
        string safeText = text ?? string.Empty;
        string trimmed = safeText.Trim();
        if (MarkdownSanitizer.IsSilentToken(trimmed))
        {
            return string.Empty;
        }

        if (LooksLikeTruncatedEnvelope(trimmed))
        {
            if (TryExtractJsonObject(trimmed, out JsonDocument? doc))
            {
                using (doc)
                {
                    JsonElement root = doc.RootElement;
                    string fmt = MarkdownSanitizer.StripAIDashes(
                        MarkdownSanitizer.SanitizeOutput(
                            GetStringPropertyOrEmpty(root, "formatted_text"),
                            allowMarkdownStars: allowMarkdownStars));
                    if (fmt.Length > 0)
                    {
                        return fmt;
                    }

                    string orig = MarkdownSanitizer.SanitizeOutput(
                        GetStringPropertyOrEmpty(root, "original_transcript"),
                        allowMarkdownStars: true);
                    return orig.Length > 0 ? orig : string.Empty;
                }
            }

            if (TryRecoverEnvelopeFields(
                trimmed,
                OutputMode.SmartContextual,
                out string recOrig,
                out _,
                out string recFmt))
            {
                string fmt = MarkdownSanitizer.StripAIDashes(
                    MarkdownSanitizer.SanitizeOutput(recFmt, allowMarkdownStars: allowMarkdownStars));
                if (fmt.Length > 0)
                {
                    return fmt;
                }

                string orig = MarkdownSanitizer.SanitizeOutput(recOrig, allowMarkdownStars: true);
                return orig.Length > 0 ? orig : string.Empty;
            }
        }

        return safeText;
    }

    private static bool LooksLikeEnvelopeDictionary(JsonElement root, OutputMode fallbackMode)
    {
        if (root.TryGetProperty("formatted_text", out _) || root.TryGetProperty("original_transcript", out _))
        {
            return true;
        }

        return fallbackMode != OutputMode.Direct && root.TryGetProperty("decision", out _);
    }

    private static bool LooksLikeTruncatedEnvelope(string text) =>
        text.Contains('{')
        && (text.Contains("\"formatted_text\"", StringComparison.Ordinal)
            || text.Contains("\"original_transcript\"", StringComparison.Ordinal));

    private static bool TryRecoverEnvelopeFields(
        string rawText,
        OutputMode fallbackMode,
        out string original,
        out string decision,
        out string formatted)
    {
        string? orig = ExtractJsonStringField("original_transcript", rawText);
        string? fmt = ExtractJsonStringField("formatted_text", rawText);
        if (orig is null && fmt is null)
        {
            original = string.Empty;
            decision = fallbackMode.GetTitle();
            formatted = string.Empty;
            return false;
        }

        string? dec = ExtractJsonStringField("decision", rawText)?.Trim();
        original = (orig ?? string.Empty).Trim();
        decision = !string.IsNullOrEmpty(dec) ? dec : fallbackMode.GetTitle();
        formatted = (fmt ?? string.Empty).Trim();
        return true;
    }

    private static string? ExtractJsonStringField(string field, string rawText)
    {
        string needle = $"\"{field}\"";
        int searchStart = 0;
        int valueStart = -1;

        while (searchStart < rawText.Length)
        {
            int keyIdx = rawText.IndexOf(needle, searchStart, StringComparison.Ordinal);
            if (keyIdx < 0)
            {
                break;
            }

            int keyEnd = keyIdx + needle.Length;
            int backslashCount = 0;
            int probe = keyIdx;
            while (probe > 0 && rawText[probe - 1] == '\\')
            {
                backslashCount++;
                probe--;
            }

            if (backslashCount % 2 != 0)
            {
                searchStart = keyEnd;
                continue;
            }

            int idx = keyEnd;
            while (idx < rawText.Length && char.IsWhiteSpace(rawText[idx]))
            {
                idx++;
            }

            if (idx >= rawText.Length || rawText[idx] != ':')
            {
                searchStart = keyEnd;
                continue;
            }

            idx++;
            while (idx < rawText.Length && char.IsWhiteSpace(rawText[idx]))
            {
                idx++;
            }

            if (idx >= rawText.Length || rawText[idx] != '"')
            {
                searchStart = keyEnd;
                continue;
            }

            valueStart = idx + 1;
            break;
        }

        if (valueStart < 0)
        {
            return null;
        }

        StringBuilder outBuilder = new();
        bool escaping = false;
        int cursor = valueStart;

        while (cursor < rawText.Length)
        {
            char ch = rawText[cursor];
            if (escaping)
            {
                escaping = false;
                switch (ch)
                {
                    case '"':
                        outBuilder.Append('"');
                        break;
                    case '\\':
                        outBuilder.Append('\\');
                        break;
                    case '/':
                        outBuilder.Append('/');
                        break;
                    case 'b':
                        outBuilder.Append('\b');
                        break;
                    case 'f':
                        outBuilder.Append('\f');
                        break;
                    case 'n':
                        outBuilder.Append('\n');
                        break;
                    case 'r':
                        outBuilder.Append('\r');
                        break;
                    case 't':
                        outBuilder.Append('\t');
                        break;
                    case 'u':
                        int hexStart = cursor + 1;
                        if (hexStart + 4 <= rawText.Length
                            && TryParseSwiftUnicodeEscape(rawText.AsSpan(hexStart, 4), out string decoded))
                        {
                            outBuilder.Append(decoded);
                            cursor = hexStart + 4;
                            continue;
                        }

                        outBuilder.Append('u');
                        break;
                    default:
                        outBuilder.Append(ch);
                        break;
                }

                cursor++;
                continue;
            }

            if (ch == '\\')
            {
                escaping = true;
                cursor++;
                continue;
            }

            if (ch == '"')
            {
                return outBuilder.ToString();
            }

            outBuilder.Append(ch);
            cursor++;
        }

        string result = outBuilder.ToString();
        if (result.EndsWith("```", StringComparison.Ordinal))
        {
            result = result[..^3].Trim();
        }

        return result;
    }

    private static bool TryParseSwiftUnicodeEscape(ReadOnlySpan<char> hex4, out string decoded)
    {
        decoded = string.Empty;
        int start = hex4[0] == '+' ? 1 : 0;

        uint value = 0;
        for (int i = start; i < hex4.Length; i++)
        {
            char c = hex4[i];
            uint digit;
            if (c is >= '0' and <= '9')
            {
                digit = (uint)(c - '0');
            }
            else if (c is >= 'a' and <= 'f')
            {
                digit = (uint)(c - 'a' + 10);
            }
            else if (c is >= 'A' and <= 'F')
            {
                digit = (uint)(c - 'A' + 10);
            }
            else
            {
                return false;
            }

            value = (value << 4) | digit;
        }

        if (!Rune.TryCreate(value, out Rune rune))
        {
            return false;
        }

        decoded = rune.ToString();
        return true;
    }

    private static bool TryExtractJsonObject(string text, out JsonDocument doc)
    {
        doc = null!;
        string? candidate = null;
        if (text.StartsWith('{') && text.EndsWith('}'))
        {
            candidate = text;
        }
        else
        {
            int firstBrace = text.IndexOf('{');
            int lastBrace = text.LastIndexOf('}');
            if (firstBrace >= 0 && firstBrace < lastBrace)
            {
                candidate = text[firstBrace..(lastBrace + 1)];
            }
        }

        if (candidate is null || MarkdownSanitizer.ContainsLoneSurrogate(candidate))
        {
            return false;
        }

        try
        {
            doc = JsonDocument.Parse(candidate);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string GetStringPropertyOrEmpty(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString()!
            : string.Empty;

    private static bool TryExtractTagValue(string line, string prefix, out string value)
    {
        int idx = line.IndexOf(prefix, StringComparison.Ordinal);
        if (idx < 0)
        {
            value = string.Empty;
            return false;
        }

        string after = MarkdownSanitizer.TrimHorizontalWhitespace(line[(idx + prefix.Length)..]);
        if (after.EndsWith(']'))
        {
            after = MarkdownSanitizer.TrimHorizontalWhitespace(after[..^1]);
        }

        if (after.Length == 0)
        {
            value = string.Empty;
            return false;
        }

        value = after;
        return true;
    }

    private static bool IsTemplatePlaceholder(string line)
    {
        string lower = line.ToLowerInvariant();
        bool hasTemplatePrefix = false;
        for (int i = 0; i < TemplateLinePrefixes.Length; i++)
        {
            if (lower.StartsWith(TemplateLinePrefixes[i], StringComparison.Ordinal))
            {
                hasTemplatePrefix = true;
                break;
            }
        }

        if (!hasTemplatePrefix)
        {
            return false;
        }

        return lower.Contains("[original:", StringComparison.Ordinal)
            || lower.Contains("[decision:", StringComparison.Ordinal)
            || lower.Contains("[structured", StringComparison.Ordinal)
            || lower.Contains("[verbatim", StringComparison.Ordinal);
    }

    private static SinglePassResult BuildResult(
        string original,
        string structured,
        string tag,
        string appName)
    {
        if (structured.Length == 0)
        {
            return new SinglePassResult(
                originalTranscript: string.Empty,
                structuredOutput: string.Empty,
                actionTag: tag,
                displayStatus: "No speech detected");
        }

        string tagLower = tag.Trim().ToLowerInvariant();
        bool isDirectVerbatim = string.Equals(tagLower, "direct", StringComparison.Ordinal)
            || string.Equals(tagLower, "direct transcript", StringComparison.Ordinal);
        string statusTag = isDirectVerbatim ? "Direct Transcript" : tag;
        string trimmedApp = appName.Trim();
        string displayStatus = trimmedApp.Length == 0 ? statusTag : $"{trimmedApp} • {statusTag}";

        return new SinglePassResult(
            originalTranscript: original,
            structuredOutput: structured,
            actionTag: tag,
            displayStatus: displayStatus);
    }
}
