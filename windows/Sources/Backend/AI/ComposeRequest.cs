using System.Text.Json;
using System.Text.Json.Serialization;
using Svaram.Models;

namespace Svaram.AI;

/// <summary>Builds and serializes validated Svaram Cloud <c>POST /api/v1/compose</c> request payloads.</summary>
public sealed record ComposeRequest
{
    /// <summary>Initializes a compose request payload.</summary>
    [JsonConstructor]
    public ComposeRequest(ComposeKind kind, ComposeParams @params, ComposeAudioPayload? audio = null)
    {
        Kind = kind;
        Params = @params ?? throw new ArgumentNullException(nameof(@params));
        Audio = audio;
    }

    /// <summary>Gets the compose request kind.</summary>
    [JsonPropertyName("kind")]
    public ComposeKind Kind { get; init; }

    /// <summary>Gets the compose prompt parameters.</summary>
    [JsonPropertyName("params")]
    public ComposeParams Params { get; init; }

    /// <summary>Gets the attached audio payload for dictate requests, or null for text transforms.</summary>
    [JsonPropertyName("audio")]
    public ComposeAudioPayload? Audio { get; init; }

    /// <summary>Builds a compose request for speech dictation.</summary>
    public static ComposeRequest Dictate(
        ReadOnlySpan<byte> audioData,
        string mimeType = "audio/wav",
        OutputMode mode = OutputMode.SmartContextual,
        bool skipPolishing = false,
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        string customInstruction = "",
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        double? audioDurationSeconds = null)
    {
        ComposeAudioPayload audio = ComposeAudioPayload.FromBytes(audioData, mimeType);
        ComposeParams parameters = new(
            mode: mode,
            skipPolishing: skipPolishing,
            appContext: ComposeAppContext.From(appContext, includeCursorContext),
            dictionaryTerms: dictionaryTerms ?? [],
            customInstruction: customInstruction ?? string.Empty,
            includeCursorContext: includeCursorContext,
            enableDynamicPersona: enableDynamicPersona,
            audioDurationSeconds: audioDurationSeconds,
            sourceText: null);

        return new ComposeRequest(ComposeKind.Dictate, parameters, audio);
    }

    /// <summary>Builds a compose request for Smart Contextual text re-styling.</summary>
    public static ComposeRequest SmartTransform(
        string sourceText,
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true)
    {
        if (string.IsNullOrWhiteSpace(sourceText))
        {
            throw new ArgumentException("Smart transform requests require non-whitespace sourceText.", nameof(sourceText));
        }

        ComposeParams parameters = new(
            mode: OutputMode.SmartContextual,
            skipPolishing: false,
            appContext: ComposeAppContext.From(appContext, includeCursorContext),
            dictionaryTerms: dictionaryTerms ?? [],
            customInstruction: string.Empty,
            includeCursorContext: includeCursorContext,
            enableDynamicPersona: enableDynamicPersona,
            audioDurationSeconds: null,
            sourceText: sourceText);

        if (string.IsNullOrWhiteSpace(parameters.SourceText))
        {
            throw new ArgumentException("Smart transform requests require non-whitespace sourceText.", nameof(sourceText));
        }

        return new ComposeRequest(ComposeKind.SmartTransform, parameters, audio: null);
    }

    /// <summary>Builds a compose request for mode-targeted text transformation.</summary>
    public static ComposeRequest Transform(
        string sourceText,
        OutputMode targetMode,
        string customInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true)
    {
        if (string.IsNullOrWhiteSpace(sourceText))
        {
            throw new ArgumentException("Transform requests require non-whitespace sourceText.", nameof(sourceText));
        }

        ComposeParams parameters = new(
            mode: targetMode,
            skipPolishing: false,
            appContext: ComposeAppContext.From(appContext, includeCursorContext),
            dictionaryTerms: dictionaryTerms ?? [],
            customInstruction: customInstruction ?? string.Empty,
            includeCursorContext: includeCursorContext,
            enableDynamicPersona: enableDynamicPersona,
            audioDurationSeconds: null,
            sourceText: sourceText);

        if (string.IsNullOrWhiteSpace(parameters.SourceText))
        {
            throw new ArgumentException("Transform requests require non-whitespace sourceText.", nameof(sourceText));
        }

        return new ComposeRequest(ComposeKind.Transform, parameters, audio: null);
    }

    /// <summary>Serializes this compose request to UTF-8 JSON bytes using the source-generated context.</summary>
    public byte[] ToUtf8JsonBytes() =>
        JsonSerializer.SerializeToUtf8Bytes(this, ComposeJsonContext.Default.ComposeRequest);

    /// <summary>Serializes this compose request to a JSON string using the source-generated context.</summary>
    public string ToJsonString() =>
        JsonSerializer.Serialize(this, ComposeJsonContext.Default.ComposeRequest);

    internal static string Clip(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || maxLength <= 0)
        {
            return string.Empty;
        }

        if (value.Length <= maxLength)
        {
            return value;
        }

        int sliceLength = maxLength;
        if (char.IsHighSurrogate(value[sliceLength - 1]))
        {
            sliceLength--;
        }

        return value[..sliceLength];
    }
}
