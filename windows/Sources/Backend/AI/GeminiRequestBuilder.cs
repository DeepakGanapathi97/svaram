using System.Buffers.Binary;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Svaram.AI.Prompts;
using Svaram.Models;

namespace Svaram.AI;

/// <summary>Builds direct Google Gemini API URIs, headers, audio checks, and request bodies matching macOS.</summary>
public static class GeminiRequestBuilder
{
    private static readonly Uri DefaultGoogleBaseUri = new("https://generativelanguage.googleapis.com/v1beta", UriKind.Absolute);

    private static readonly HashSet<string> SupportedAudioMimeTypes = new(StringComparer.Ordinal)
    {
        "audio/wav",
        "audio/aac",
        "audio/mp4",
        "audio/m4a",
        "audio/ogg",
        "audio/webm",
        "audio/mpeg",
        "audio/flac",
    };

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        TypeInfoResolver = GeminiJsonContext.Default,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // macOS: GeminiService.envelopeResponseSchema
    private static readonly GeminiResponseSchema EnvelopeResponseSchema = new(
        Type: "object",
        Properties: new Dictionary<string, GeminiSchemaProperty>(StringComparer.Ordinal)
        {
            ["original_transcript"] = new("string"),
            ["decision"] = new("string"),
            ["formatted_text"] = new("string"),
        },
        Required: ["original_transcript", "decision", "formatted_text"],
        PropertyOrdering: ["original_transcript", "decision", "formatted_text"]);

    private static readonly GeminiThinkingConfig MinimalThinkingConfig = new("minimal");

    /// <summary>Gets the canonical Google Gemini v1beta API base URI.</summary>
    // macOS: GeminiService.baseURL
    public static Uri DefaultBaseUri => DefaultGoogleBaseUri;

    /// <summary>Gets the HTTP header name used to send the user's Gemini API key directly to Google.</summary>
    // macOS: GeminiService x-goog-api-key header
    public const string ApiKeyHeaderName = "x-goog-api-key";

    /// <summary>Gets the primary Windows compressed audio MIME type (<c>audio/ogg</c>).</summary>
    public const string DefaultOpusMimeType = "audio/ogg";

    /// <summary>Gets the fallback WAV audio MIME type (<c>audio/wav</c>).</summary>
    public const string DefaultWavMimeType = "audio/wav";

    /// <summary>Gets the minimum WAV RIFF/WAVE header size in bytes.</summary>
    private const int WavHeaderBytes = 44;

    /// <summary>Gets the default 16 kHz mono PCM16 byte rate in bytes per second.</summary>
    private const long DefaultPcmBytesPerSecond = 32_000L;

    /// <summary>Gets the minimum WAV byte count required before calling Gemini (1024 bytes exclusive).</summary>
    // macOS: GeminiService.processAudio minByteCount for audio/wav
    public const int MinimumWavAudioBytes = 1024;

    /// <summary>Gets the minimum compressed audio byte count required before calling Gemini (64 bytes exclusive).</summary>
    // macOS: GeminiService.processAudio minByteCount for non-WAV MIME types
    public const int MinimumNonWavAudioBytes = 64;

    /// <summary>Gets the default expected output token budget used for text transforms.</summary>
    // macOS: GeminiService.executeGenerateContent default expectedOutputTokens
    public const int DefaultTransformExpectedOutputTokens = 400;

    /// <summary>Normalizes a custom or injected base URI by trimming trailing slashes.</summary>
    public static Uri NormalizeBaseUri(Uri? baseUri)
    {
        Uri effective = baseUri ?? DefaultBaseUri;
        string trimmed = effective.AbsoluteUri.TrimEnd('/');
        return new Uri(trimmed, UriKind.Absolute);
    }

    /// <summary>Builds the direct Gemini SSE generation endpoint URI for a model identifier.</summary>
    // macOS: GeminiService.performGenerateContent URL
    public static Uri BuildStreamGenerateContentUri(Uri? baseUri, string? modelId)
    {
        string effectiveModel = string.IsNullOrEmpty(modelId) ? GeminiModelInfo.DefaultModelId : modelId;
        string encodedModel = Uri.EscapeDataString(effectiveModel);
        string root = NormalizeBaseUri(baseUri).AbsoluteUri.TrimEnd('/');
        return new Uri($"{root}/models/{encodedModel}:streamGenerateContent?alt=sse", UriKind.Absolute);
    }

    /// <summary>Builds the lightweight HEAD prewarm URI matching macOS <c>models?pageSize=1</c>.</summary>
    // macOS: GeminiService.prewarmConnection URL
    public static Uri BuildPrewarmUri(Uri? baseUri)
    {
        string root = NormalizeBaseUri(baseUri).AbsoluteUri.TrimEnd('/');
        return new Uri($"{root}/models?pageSize=1", UriKind.Absolute);
    }

    /// <summary>Builds the API key verification URI matching macOS <c>models?pageSize=100</c>.</summary>
    // macOS: GeminiService.verifyApiKey URL
    public static Uri BuildVerifyApiKeyUri(Uri? baseUri)
    {
        string root = NormalizeBaseUri(baseUri).AbsoluteUri.TrimEnd('/');
        return new Uri($"{root}/models?pageSize=100", UriKind.Absolute);
    }

    /// <summary>Normalizes an audio MIME type string, defaulting blank input to <c>audio/wav</c> to match macOS.</summary>
    // macOS: GeminiService.processAudio mimeType normalization
    public static string NormalizeAudioMimeType(string? mimeType) =>
        string.IsNullOrWhiteSpace(mimeType) ? "audio/wav" : mimeType.Trim().ToLowerInvariant();

    /// <summary>Returns whether the normalized MIME type is accepted by the audio upload pipeline.</summary>
    public static bool IsSupportedAudioMimeType(string normalizedMimeType) =>
        SupportedAudioMimeTypes.Contains(normalizedMimeType);

    /// <summary>Returns the exclusive minimum byte threshold for the normalized audio MIME type.</summary>
    // macOS: GeminiService.processAudio minByteCount
    public static int MinimumAudioByteCount(string normalizedMimeType) =>
        string.Equals(normalizedMimeType, "audio/wav", StringComparison.Ordinal)
            ? MinimumWavAudioBytes
            : MinimumNonWavAudioBytes;

    /// <summary>Resolves finite non-negative audio duration, deriving WAV PCM duration when omitted on <c>audio/wav</c>.</summary>
    // macOS: GeminiService.processAudio resolvedDuration
    public static double? ResolveAudioDurationSeconds(
        ReadOnlySpan<byte> audioData,
        string? mimeType,
        double? audioDurationSeconds)
    {
        if (audioDurationSeconds is double explicitDuration
            && double.IsFinite(explicitDuration)
            && explicitDuration >= 0.0)
        {
            return explicitDuration;
        }

        if (audioDurationSeconds is null
            && string.Equals(NormalizeAudioMimeType(mimeType), "audio/wav", StringComparison.Ordinal))
        {
            return TryReadWavPcmDurationSeconds(audioData);
        }

        return null;
    }

    /// <summary>Builds the direct Gemini request payload for audio dictation.</summary>
    // macOS: GeminiService.processAudio + performGenerateContent body
    internal static GeminiGenerateContentRequest BuildDictationRequest(
        ReadOnlyMemory<byte> audioData,
        string? mimeType = DefaultOpusMimeType,
        double? audioDurationSeconds = null,
        OutputMode mode = OutputMode.SmartContextual,
        bool skipPolishing = false,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        bool includeThinking = true,
        bool includeResponseSchema = true)
    {
        string normalizedMime = NormalizeAudioMimeType(mimeType);
        if (!IsSupportedAudioMimeType(normalizedMime))
        {
            throw new ArgumentException($"Unsupported audio MIME type '{mimeType}'.", nameof(mimeType));
        }

        int minByteCount = MinimumAudioByteCount(normalizedMime);
        if (audioData.Length <= minByteCount)
        {
            throw GeminiServiceException.EmptyAudio();
        }

        ActiveAppContext effectiveContext = appContext ?? ActiveAppContext.Empty;
        string normalizedCustom = NormalizeOptionalLf(customSystemInstruction);
        double? resolvedDuration = ResolveAudioDurationSeconds(audioData.Span, normalizedMime, audioDurationSeconds);

        string systemInstruction = SmartPromptBuilder.BuildSystemInstruction(
            mode: mode,
            skipPolishing: skipPolishing,
            appContext: effectiveContext,
            dictionaryTerms: dictionaryTerms,
            customInstruction: normalizedCustom,
            includeCursorContext: includeCursorContext,
            enableDynamicPersona: enableDynamicPersona,
            sourceText: null,
            audioDurationSeconds: resolvedDuration);

        bool isSmartOrStyled = mode != OutputMode.Direct && !skipPolishing;
        string userInstruction = UserTurnBuilder.DictationUserText(isSmartOrStyled);
        string base64Audio = Convert.ToBase64String(audioData.Span);

        GeminiContentPart[] parts =
        [
            new GeminiContentPart(InlineData: new GeminiInlineAudioData(normalizedMime, base64Audio)),
            new GeminiContentPart(Text: userInstruction),
        ];

        GeminiGenerationConfig genConfig = new(
            MaxOutputTokens: PipelineDefaults.DefaultMaxOutputTokens,
            Temperature: 0.0,
            ResponseMimeType: isSmartOrStyled ? "application/json" : null,
            ResponseSchema: isSmartOrStyled && includeResponseSchema ? EnvelopeResponseSchema : null,
            ThinkingConfig: includeThinking ? MinimalThinkingConfig : null);

        return BuildEnvelopeRequest(systemInstruction, parts, genConfig);
    }

    /// <summary>Builds the direct Gemini request payload for SmartContextual text transformation.</summary>
    // macOS: GeminiService.smartTransformText + performGenerateContent body
    internal static GeminiGenerateContentRequest BuildSmartTransformRequest(
        string? sourceText,
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        bool includeThinking = true,
        bool includeResponseSchema = true)
    {
        string safeSource = sourceText ?? string.Empty;
        ActiveAppContext effectiveContext = appContext ?? ActiveAppContext.Empty;

        string systemInstruction = SmartPromptBuilder.BuildSystemInstruction(
            mode: OutputMode.SmartContextual,
            skipPolishing: false,
            appContext: effectiveContext,
            dictionaryTerms: dictionaryTerms,
            customInstruction: string.Empty,
            includeCursorContext: includeCursorContext,
            enableDynamicPersona: enableDynamicPersona,
            sourceText: safeSource);

        string userText = UserTurnBuilder.SmartTransformUserText(safeSource);
        GeminiContentPart[] parts = [new GeminiContentPart(Text: userText)];

        GeminiGenerationConfig genConfig = new(
            MaxOutputTokens: PipelineDefaults.DefaultMaxOutputTokens,
            Temperature: 0.0,
            ResponseMimeType: "application/json",
            ResponseSchema: includeResponseSchema ? EnvelopeResponseSchema : null,
            ThinkingConfig: includeThinking ? MinimalThinkingConfig : null);

        return BuildEnvelopeRequest(systemInstruction, parts, genConfig);
    }

    /// <summary>Builds the direct Gemini request payload for named-mode text transformation.</summary>
    // macOS: GeminiService.transformText + performGenerateContent body
    internal static GeminiGenerateContentRequest BuildTransformRequest(
        string? sourceText,
        OutputMode targetMode,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        bool includeThinking = true)
    {
        string safeSource = sourceText ?? string.Empty;
        ActiveAppContext effectiveContext = appContext ?? ActiveAppContext.Empty;
        string normalizedCustom = NormalizeOptionalLf(customSystemInstruction);

        string systemInstruction = SmartPromptBuilder.BuildTextTransformSystemInstruction(
            targetMode: targetMode,
            customSystemInstruction: normalizedCustom,
            appContext: effectiveContext,
            dictionaryTerms: dictionaryTerms,
            includeCursorContext: includeCursorContext,
            enableDynamicPersona: enableDynamicPersona,
            sourceText: safeSource);

        string userText = UserTurnBuilder.TransformUserText(targetMode, safeSource);
        GeminiContentPart[] parts = [new GeminiContentPart(Text: userText)];

        GeminiGenerationConfig genConfig = new(
            MaxOutputTokens: PipelineDefaults.DefaultMaxOutputTokens,
            Temperature: targetMode == OutputMode.Direct ? 0.0 : 0.2,
            ThinkingConfig: includeThinking ? MinimalThinkingConfig : null);

        return BuildEnvelopeRequest(systemInstruction, parts, genConfig);
    }

    /// <summary>Serializes a direct Gemini request payload to UTF-8 JSON bytes using the source-generated context.</summary>
    internal static byte[] SerializeToUtf8Bytes(GeminiGenerateContentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return JsonSerializer.SerializeToUtf8Bytes(request, SerializerOptions);
    }

    /// <summary>Creates an HTTP POST request targeting Google Gemini SSE generation with direct headers only.</summary>
    // macOS: GeminiService.performGenerateContent URLRequest headers
    public static HttpRequestMessage BuildGenerateContentHttpRequest(
        Uri endpointUri,
        string trimmedApiKey,
        byte[] utf8JsonBody)
    {
        ArgumentNullException.ThrowIfNull(endpointUri);
        ArgumentException.ThrowIfNullOrWhiteSpace(trimmedApiKey);
        ArgumentNullException.ThrowIfNull(utf8JsonBody);

        HttpRequestMessage message = new(HttpMethod.Post, endpointUri);
        message.Headers.TryAddWithoutValidation(ApiKeyHeaderName, trimmedApiKey);
        message.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("text/event-stream"));

        ByteArrayContent content = new(utf8JsonBody);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        message.Content = content;
        return message;
    }

    private static GeminiGenerateContentRequest BuildEnvelopeRequest(
        string systemInstruction,
        IReadOnlyList<GeminiContentPart> parts,
        GeminiGenerationConfig generationConfig)
    {
        GeminiContent[] contents = [new GeminiContent("user", parts)];
        GeminiSystemInstruction? instruction = string.IsNullOrEmpty(systemInstruction)
            ? null
            : new GeminiSystemInstruction([new GeminiTextPart(systemInstruction)]);

        return new GeminiGenerateContentRequest(contents, generationConfig, instruction);
    }

    private static string NormalizeOptionalLf(string? value) =>
        string.IsNullOrEmpty(value) ? string.Empty : LineEndings.NormalizeToLf(value);

    private static double? TryReadWavPcmDurationSeconds(ReadOnlySpan<byte> wavData)
    {
        if (wavData.Length < WavHeaderBytes
            || !wavData[..4].SequenceEqual("RIFF"u8)
            || !wavData.Slice(8, 4).SequenceEqual("WAVE"u8))
        {
            return null;
        }

        long byteRate = DefaultPcmBytesPerSecond;
        long? dataOffset = null;
        long dataDeclaredSize = 0;

        int offset = 12;
        while (offset + 8 <= wavData.Length)
        {
            ReadOnlySpan<byte> chunkId = wavData.Slice(offset, 4);
            long chunkSize = BinaryPrimitives.ReadUInt32LittleEndian(wavData.Slice(offset + 4, 4));
            int payloadOffset = offset + 8;

            if (chunkId.SequenceEqual("fmt "u8)
                && chunkSize >= 12
                && (long)payloadOffset + 12 <= wavData.Length)
            {
                uint parsedRate = BinaryPrimitives.ReadUInt32LittleEndian(wavData.Slice(payloadOffset + 8, 4));
                if (parsedRate > 0)
                {
                    byteRate = parsedRate;
                }
            }
            else if (chunkId.SequenceEqual("data"u8))
            {
                dataOffset = payloadOffset;
                dataDeclaredSize = chunkSize;
                break;
            }

            long nextOffset = payloadOffset + chunkSize + (chunkSize & 1L);
            if (nextOffset <= offset || nextOffset > wavData.Length)
            {
                break;
            }

            offset = (int)nextOffset;
        }

        if (dataOffset is not long payloadStart)
        {
            int fallbackDataIdx = wavData[12..].IndexOf("data"u8);
            if (fallbackDataIdx < 0 || 12 + fallbackDataIdx + 8 > wavData.Length)
            {
                return null;
            }

            payloadStart = 12 + fallbackDataIdx + 8;
            dataDeclaredSize = wavData.Length - payloadStart;
        }

        long availableBytes = Math.Max(0L, Math.Min(dataDeclaredSize, wavData.Length - payloadStart));
        return (double)availableBytes / byteRate;
    }
}
