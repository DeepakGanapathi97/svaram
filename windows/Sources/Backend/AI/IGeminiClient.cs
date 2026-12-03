using Svaram.Models;

namespace Svaram.AI;

/// <summary>Defines direct Google Gemini API operations for prewarm, key verification, dictation, and text transforms.</summary>
// macOS: GeminiService public actor contract
public interface IGeminiClient
{
    /// <summary>Sends a fire-and-forget <c>HEAD</c> request to warm TLS when a key is available, ignoring empty keys and errors.</summary>
    Task PrewarmConnectionAsync(string apiKey, CancellationToken cancellationToken = default);

    /// <summary>Verifies a user-supplied Gemini API key and returns available model identifiers.</summary>
    Task<IReadOnlyList<string>> VerifyApiKeyAsync(string apiKey, CancellationToken cancellationToken = default);

    /// <summary>Verifies a user-supplied Gemini API key with an explicit timeout and returns available model identifiers.</summary>
    Task<IReadOnlyList<string>> VerifyApiKeyAsync(string apiKey, TimeSpan timeout, CancellationToken cancellationToken = default);

    /// <summary>Processes captured speech audio directly through Gemini with streaming, hedging, retry, and local cleanup.</summary>
    Task<GeminiDictationResult> ProcessAudioAsync(
        ReadOnlyMemory<byte> audioData,
        double? audioDurationSeconds = null,
        string mimeType = GeminiRequestBuilder.DefaultOpusMimeType,
        string apiKey = "",
        string modelId = GeminiModelInfo.DefaultModelId,
        OutputMode mode = OutputMode.SmartContextual,
        bool skipPolishing = false,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        Action<string>? onStatusUpdate = null,
        CancellationToken cancellationToken = default);

    /// <summary>Re-styles existing text directly through Gemini in Smart Contextual mode.</summary>
    Task<GeminiSmartTransformResult> SmartTransformTextAsync(
        string sourceText,
        string apiKey = "",
        string modelId = GeminiModelInfo.DefaultModelId,
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        CancellationToken cancellationToken = default);

    /// <summary>Transforms existing text into a target output mode directly through Gemini.</summary>
    Task<string> TransformTextAsync(
        string sourceText,
        OutputMode targetMode,
        string apiKey = "",
        string modelId = GeminiModelInfo.DefaultModelId,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        CancellationToken cancellationToken = default);
}
