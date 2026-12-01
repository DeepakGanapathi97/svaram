using System.Text.Json.Serialization;
using Svaram.Models;

namespace Svaram.AI;

/// <summary>Represents the clipped parameter block sent inside a Svaram Cloud compose request.</summary>
public sealed record ComposeParams
{
    /// <summary>Maximum character length permitted for customInstruction.</summary>
    // backend: prompts/compose.ts LIMITS.customInstruction
    public const int MaxCustomInstructionLength = 8_000;

    /// <summary>Maximum character length permitted for sourceText.</summary>
    // backend: prompts/compose.ts LIMITS.sourceText
    public const int MaxSourceTextLength = 40_000;

    /// <summary>Maximum number of personal dictionary terms sent per request.</summary>
    // backend: prompts/compose.ts LIMITS.dictionaryTerms
    public const int MaxDictionaryTerms = 400;

    /// <summary>Maximum character length permitted per dictionary term.</summary>
    // backend: prompts/compose.ts LIMITS.dictionaryTerm
    public const int MaxDictionaryTermLength = 120;

    /// <summary>Initializes clipped compose parameters matching the server contract.</summary>
    public ComposeParams(
        OutputMode? mode,
        bool skipPolishing,
        ComposeAppContext appContext,
        IReadOnlyList<string> dictionaryTerms,
        string customInstruction,
        bool includeCursorContext,
        bool enableDynamicPersona,
        double? audioDurationSeconds,
        string? sourceText)
    {
        Mode = mode;
        SkipPolishing = skipPolishing;
        AppContext = appContext ?? ComposeAppContext.From(null, includeCursorContext);
        DictionaryTerms = ClipDictionaryTerms(dictionaryTerms);
        string normalizedCustom = customInstruction is null ? string.Empty : LineEndings.NormalizeToLf(customInstruction);
        CustomInstruction = ComposeRequest.Clip(normalizedCustom, MaxCustomInstructionLength);
        IncludeCursorContext = includeCursorContext;
        EnableDynamicPersona = enableDynamicPersona;
        AudioDurationSeconds = audioDurationSeconds is double duration && double.IsFinite(duration) && duration >= 0.0
            ? duration
            : null;
        SourceText = sourceText is null ? null : ComposeRequest.Clip(sourceText, MaxSourceTextLength);
    }

    [JsonConstructor]
    internal ComposeParams(
        string? modeWireValue,
        bool skipPolishing,
        ComposeAppContext appContext,
        IReadOnlyList<string> dictionaryTerms,
        string customInstruction,
        bool includeCursorContext,
        bool enableDynamicPersona,
        double? audioDurationSeconds,
        string? sourceText)
        : this(
            mode: OutputModeExtensions.TryParseRawValue(modeWireValue, out OutputMode parsed) ? parsed : null,
            skipPolishing: skipPolishing,
            appContext: appContext,
            dictionaryTerms: dictionaryTerms,
            customInstruction: customInstruction,
            includeCursorContext: includeCursorContext,
            enableDynamicPersona: enableDynamicPersona,
            audioDurationSeconds: audioDurationSeconds,
            sourceText: sourceText)
    {
    }

    /// <summary>Gets the target output mode for dictate or transform requests.</summary>
    [JsonIgnore]
    public OutputMode? Mode { get; init; }

    [JsonInclude]
    [JsonPropertyName("mode")]
    internal string? ModeWireValue => Mode?.ToRawValue();

    /// <summary>Gets a value indicating whether polishing should be skipped in dictate mode.</summary>
    [JsonPropertyName("skipPolishing")]
    public bool SkipPolishing { get; init; }

    /// <summary>Gets the clipped target application context.</summary>
    [JsonPropertyName("appContext")]
    public ComposeAppContext AppContext { get; init; }

    /// <summary>Gets the clipped personal dictionary terms.</summary>
    [JsonPropertyName("dictionaryTerms")]
    public IReadOnlyList<string> DictionaryTerms { get; init; }

    /// <summary>Gets the clipped custom system instruction.</summary>
    [JsonPropertyName("customInstruction")]
    public string CustomInstruction { get; init; }

    /// <summary>Gets a value indicating whether cursor context is enabled for prompt grounding.</summary>
    [JsonPropertyName("includeCursorContext")]
    public bool IncludeCursorContext { get; init; }

    /// <summary>Gets a value indicating whether dynamic persona selection is enabled.</summary>
    [JsonPropertyName("enableDynamicPersona")]
    public bool EnableDynamicPersona { get; init; }

    /// <summary>Gets the finite non-negative audio duration in seconds when known.</summary>
    [JsonPropertyName("audioDurationSeconds")]
    public double? AudioDurationSeconds { get; init; }

    /// <summary>Gets the clipped source text for smart_transform and transform requests.</summary>
    [JsonPropertyName("sourceText")]
    public string? SourceText { get; init; }

    private static string[] ClipDictionaryTerms(IReadOnlyList<string>? terms)
    {
        if (terms is null || terms.Count == 0)
        {
            return [];
        }

        int cap = Math.Min(terms.Count, MaxDictionaryTerms);
        List<string> clipped = new(cap);
        for (int i = 0; i < terms.Count && clipped.Count < MaxDictionaryTerms; i++)
        {
            if (terms[i] is string term)
            {
                clipped.Add(ComposeRequest.Clip(term, MaxDictionaryTermLength));
            }
        }

        return clipped.ToArray();
    }
}
