using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Svaram.Tests.AI;

/// <summary>C# test mirror of backend/lib/server/prompts/compose.ts (parseComposeRequest) and usage-meter.ts header rules.</summary>
internal static partial class ComposeContractValidator
{
    private static readonly HashSet<string> ValidKinds = new(StringComparer.Ordinal)
    {
        "dictate",
        "smart_transform",
        "transform",
    };

    private static readonly HashSet<string> ValidModes = new(StringComparer.Ordinal)
    {
        "direct",
        "smart_contextual",
        "structured_prompt",
        "polish",
        "key_points",
        "formal",
        "short",
        "long",
    };

    private static readonly HashSet<string> ValidAudioMimeTypes = new(StringComparer.Ordinal)
    {
        "audio/wav",
        "audio/aac",
        "audio/mp4",
        "audio/ogg",
        "audio/webm",
        "audio/mpeg",
    };

    private static readonly HashSet<string> ValidUsageModes = new(StringComparer.Ordinal)
    {
        "smart_contextual",
        "direct",
        "structured_prompt",
        "polish",
        "key_points",
        "formal",
        "short",
        "long",
        "edit_selection",
        "transform",
    };

    private static readonly HashSet<string> ValidUsageCategories = new(StringComparer.Ordinal)
    {
        "code",
        "ai_assistant",
        "email",
        "chat",
        "notes",
        "general",
    };

    public static (bool Ok, string? Error) ValidateComposeBody(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return (false, "Body must be a JSON object.");
        }

        if (!root.TryGetProperty("kind", out JsonElement kindEl) || kindEl.ValueKind != JsonValueKind.String)
        {
            return (false, "kind must be dictate, smart_transform or transform.");
        }

        string kind = kindEl.GetString()!;
        if (!ValidKinds.Contains(kind))
        {
            return (false, "kind must be dictate, smart_transform or transform.");
        }

        if (!root.TryGetProperty("params", out JsonElement p) || p.ValueKind != JsonValueKind.Object)
        {
            return (false, "params must be a JSON object.");
        }

        if (p.TryGetProperty("mode", out JsonElement modeEl) && modeEl.ValueKind != JsonValueKind.Null)
        {
            if (modeEl.ValueKind != JsonValueKind.String || !ValidModes.Contains(modeEl.GetString()!))
            {
                return (false, "Unknown mode.");
            }
        }

        if (p.TryGetProperty("generationConfig", out _))
        {
            return (false, "Client must never set generationConfig.");
        }

        if (root.TryGetProperty("generationConfig", out _) || root.TryGetProperty("systemInstruction", out _))
        {
            return (false, "Client must never build prompts or generationConfig.");
        }

        if (p.TryGetProperty("appContext", out JsonElement ctx) && ctx.ValueKind == JsonValueKind.Object)
        {
            if (!CheckStringMax(ctx, "appName", 200)
                || !CheckStringMax(ctx, "bundleId", 200)
                || !CheckStringMax(ctx, "category", 60)
                || !CheckStringMax(ctx, "windowTitle", 500)
                || !CheckStringMax(ctx, "documentName", 500)
                || !CheckStringMax(ctx, "selectedText", 8_000)
                || !CheckStringMax(ctx, "surroundingText", 8_000))
            {
                return (false, "appContext field exceeds parseComposeRequest limits.");
            }
        }

        if (p.TryGetProperty("dictionaryTerms", out JsonElement terms) && terms.ValueKind != JsonValueKind.Null)
        {
            if (terms.ValueKind != JsonValueKind.Array || terms.GetArrayLength() > 400)
            {
                return (false, "dictionaryTerms exceeds 400 items.");
            }

            foreach (JsonElement item in terms.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String || item.GetString()!.Length > 120)
                {
                    return (false, "dictionaryTerm exceeds 120 chars.");
                }
            }
        }

        if (!CheckStringMax(p, "customInstruction", 8_000))
        {
            return (false, "customInstruction exceeds 8,000 chars.");
        }

        if (!CheckStringMax(p, "sourceText", 40_000))
        {
            return (false, "sourceText exceeds 40,000 chars.");
        }

        if (p.TryGetProperty("audioDurationSeconds", out JsonElement durEl) && durEl.ValueKind != JsonValueKind.Null)
        {
            if (durEl.ValueKind != JsonValueKind.Number || !durEl.TryGetDouble(out double d) || !double.IsFinite(d) || d < 0)
            {
                return (false, "audioDurationSeconds must be non-negative finite number.");
            }
        }

        if (string.Equals(kind, "dictate", StringComparison.Ordinal))
        {
            if (!root.TryGetProperty("audio", out JsonElement audio) || audio.ValueKind != JsonValueKind.Object)
            {
                return (false, "dictate needs audio.mimeType and audio.data.");
            }

            if (!audio.TryGetProperty("mimeType", out JsonElement mimeEl) || mimeEl.ValueKind != JsonValueKind.String
                || !audio.TryGetProperty("data", out JsonElement dataEl) || dataEl.ValueKind != JsonValueKind.String)
            {
                return (false, "dictate needs audio.mimeType and audio.data.");
            }

            if (!ValidAudioMimeTypes.Contains(mimeEl.GetString()!))
            {
                return (false, "Unsupported audio type.");
            }

            string data = dataEl.GetString()!;
            if (data.Length < 64 || !Base64Regex().IsMatch(data))
            {
                return (false, "audio.data must be base64.");
            }
        }
        else
        {
            if (root.TryGetProperty("audio", out JsonElement audioEl) && audioEl.ValueKind != JsonValueKind.Null)
            {
                return (false, "Text requests must not include audio.");
            }

            if (!p.TryGetProperty("sourceText", out JsonElement srcEl) || srcEl.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(srcEl.GetString()))
            {
                return (false, "Text requests need params.sourceText.");
            }
        }

        return (true, null);
    }

    public static bool IsValidUsageModeHeader(string? value) =>
        value is not null && ValidUsageModes.Contains(value);

    public static bool IsValidUsageCategoryHeader(string? value) =>
        value is not null && ValidUsageCategories.Contains(value);

    public static bool IsValidSecondsHeader(string? value)
    {
        if (value is null || !SecondsRegex().IsMatch(value))
        {
            return false;
        }

        return double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double seconds)
            && seconds >= 0
            && seconds <= 1800;
    }

    public static bool IsValidClientVersionHeader(string? value) =>
        value is not null && ClientVersionRegex().IsMatch(value);

    private static bool CheckStringMax(JsonElement obj, string propName, int maxLength)
    {
        if (!obj.TryGetProperty(propName, out JsonElement el) || el.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        return el.ValueKind == JsonValueKind.String && el.GetString()!.Length <= maxLength;
    }

    [GeneratedRegex(@"^[A-Za-z0-9+/]+={0,2}$", RegexOptions.CultureInvariant)]
    private static partial Regex Base64Regex();

    [GeneratedRegex(@"^\d{1,4}(\.\d{1,3})?$", RegexOptions.CultureInvariant)]
    private static partial Regex SecondsRegex();

    [GeneratedRegex(@"^\d{1,4}(\.\d{1,4}){0,3}$", RegexOptions.CultureInvariant)]
    private static partial Regex ClientVersionRegex();
}
