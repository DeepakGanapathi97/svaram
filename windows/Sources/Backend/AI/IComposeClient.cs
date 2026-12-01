using Svaram.Models;

namespace Svaram.AI;

/// <summary>Streams dictation and text transform requests through Svaram Cloud.</summary>
public interface IComposeClient
{
    /// <summary>Sends a fire-and-forget prewarm request to keep the cloud connection warm.</summary>
    Task PrewarmConnectionAsync(CancellationToken cancellationToken = default);

    /// <summary>Checks backend connectivity and returns available Gemini model identifiers.</summary>
    Task<IReadOnlyList<string>> VerifyBackendConnectivityAsync(CancellationToken cancellationToken = default);

    /// <summary>Checks backend connectivity with an explicit timeout and returns available Gemini model identifiers.</summary>
    Task<IReadOnlyList<string>> VerifyBackendConnectivityAsync(TimeSpan timeout, CancellationToken cancellationToken = default);

    /// <summary>Processes captured speech audio through <c>POST /api/v1/compose</c> with a required duration.</summary>
    Task<ComposeDictationResult> ProcessAudioAsync(
        ReadOnlyMemory<byte> audioData,
        double audioDurationSeconds,
        string mimeType = "audio/wav",
        double? speechDurationSeconds = null,
        OutputMode mode = OutputMode.SmartContextual,
        bool skipPolishing = false,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        Action<string>? onStatusUpdate = null,
        CancellationToken cancellationToken = default);

    /// <summary>Re-styles existing text with Smart Contextual routing through <c>POST /api/v1/compose</c>.</summary>
    Task<ComposeSmartTransformResult> SmartTransformTextAsync(
        string sourceText,
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        CancellationToken cancellationToken = default);

    /// <summary>Transforms existing text into a target output mode through <c>POST /api/v1/compose</c>.</summary>
    Task<string> TransformTextAsync(
        string sourceText,
        OutputMode targetMode,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        CancellationToken cancellationToken = default);
}
