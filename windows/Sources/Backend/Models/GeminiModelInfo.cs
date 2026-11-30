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
}
