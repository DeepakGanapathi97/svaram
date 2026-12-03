using System.Text.Json.Serialization;

namespace Svaram.Models;

/// <summary>Describes a Gemini model entry in Svaram's built-in model catalog.</summary>
public sealed record GeminiModelInfo(
    [property: JsonPropertyName("modelId")] string ModelId,
    [property: JsonPropertyName("displayName")] string DisplayName,
    [property: JsonPropertyName("badge")] string Badge,
    [property: JsonPropertyName("subtitle")] string Subtitle,
    [property: JsonPropertyName("isRecommended")] bool IsRecommended)
{
    /// <summary>Default model identifier used by Svaram.</summary>
    // macOS: GeminiModelInfo.defaultModelId
    public const string DefaultModelId = "gemini-3.5-flash-lite";

    /// <summary>Model identifier used for audio transcription.</summary>
    // macOS: GeminiModelInfo.transcriptionModelId
    public const string TranscriptionModelId = "gemini-3.5-flash-lite";

    /// <summary>Model identifier used for text rewriting.</summary>
    // macOS: GeminiModelInfo.rewritingModelId
    public const string RewritingModelId = "gemini-3.5-flash-lite";

    private static readonly HashSet<string> NonAudioTranscriptionTokens = new(StringComparer.Ordinal)
    {
        "tts",
        "image",
        "embedding",
        "computer",
        "customtools",
        "robotics",
        "live",
        "native",
        "vision",
    };

    private static readonly char[] TokenSeparators = ['-', '_'];
    private static readonly char[] DisplaySeparators = ['-', '_', ' ', '\t'];

    /// <summary>Gets the built-in Gemini model entries.</summary>
    public static IReadOnlyList<GeminiModelInfo> BuiltInModels { get; } =
    [
        new GeminiModelInfo(
            ModelId: DefaultModelId,
            DisplayName: "Gemini 3.5 Flash-Lite",
            Badge: "Active",
            Subtitle: "High-speed speech recognition and intelligent formatting",
            IsRecommended: true),
    ];

    /// <summary>Gets the built-in models ordered with recommended entries first.</summary>
    public static IReadOnlyList<GeminiModelInfo> SortedModels { get; } =
        BuiltInModels.OrderByDescending(m => m.IsRecommended).ToArray();

    /// <summary>Gets the stable identifier matching <see cref="ModelId"/>.</summary>
    [JsonIgnore]
    public string Id => ModelId;

    /// <summary>Returns whether a Gemini API model ID supports speech-to-text audio input for dictation.</summary>
    // macOS: GeminiModelInfo.supportsAudioTranscription
    public static bool SupportsAudioTranscription(
        string? modelId,
        IReadOnlyList<string>? supportedGenerationMethods = null)
    {
        string normalized = (modelId ?? string.Empty)
            .Trim()
            .Replace("models/", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();
        if (!normalized.StartsWith("gemini-", StringComparison.Ordinal))
        {
            return false;
        }

        if (supportedGenerationMethods is not null
            && !supportedGenerationMethods.Contains("generateContent", StringComparer.Ordinal))
        {
            return false;
        }

        string[] tokens = normalized.Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries);
        foreach (string token in tokens)
        {
            if (NonAudioTranscriptionTokens.Contains(token))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Returns whether the model ID refers to a dedicated STT-only transcription endpoint.</summary>
    // macOS: GeminiModelInfo.isTranscriptionOnlyModel
    public static bool IsTranscriptionOnlyModel(string? modelId)
    {
        string normalized = (modelId ?? string.Empty)
            .Trim()
            .Replace("models/", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();
        string[] tokens = normalized.Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries);
        return tokens.Contains("transcribe", StringComparer.Ordinal);
    }

    /// <summary>Formats a raw Gemini model ID (for example <c>gemini-3.5-flash-lite</c>) into a readable title.</summary>
    // macOS: GeminiModelInfo.displayName(for:)
    public static string FormatDisplayName(string? modelId)
    {
        string stripped = (modelId ?? string.Empty)
            .Trim()
            .Replace("models/", string.Empty, StringComparison.Ordinal);
        string source = stripped.Length == 0 ? DefaultModelId : stripped;
        string[] rawWords = source.Split(DisplaySeparators, StringSplitOptions.RemoveEmptyEntries);
        string[] words = new string[rawWords.Length];
        for (int i = 0; i < rawWords.Length; i++)
        {
            string lower = rawWords[i].ToLowerInvariant();
            if (string.Equals(lower, "stt", StringComparison.Ordinal))
            {
                words[i] = "STT";
            }
            else if (lower.Length > 0)
            {
                words[i] = char.ToUpperInvariant(lower[0]) + lower[1..];
            }
            else
            {
                words[i] = rawWords[i];
            }
        }

        return string.Join(' ', words);
    }
}
