namespace Svaram.Models;

/// <summary>Holds shared macOS-parity pipeline timeouts, fidelity thresholds, backend URLs, and FX defaults.</summary>
public static class PipelineDefaults
{
    /// <summary>Default per-request timeout in seconds for cloud requests.</summary>
    // macOS: GeminiService.defaultRequestTimeout
    public const double DefaultRequestTimeoutSeconds = 90.0;

    /// <summary>Default total resource timeout in seconds for streaming cloud requests.</summary>
    // macOS: GeminiService.defaultResourceTimeout
    public const double DefaultResourceTimeoutSeconds = 120.0;

    /// <summary>Default maximum output token limit per generation call.</summary>
    // macOS: GeminiService.defaultMaxOutputTokens
    public const int DefaultMaxOutputTokens = 8192;

    /// <summary>Delay in seconds before retrying a transient non-429 failure.</summary>
    // macOS: GeminiService.transientRetryDelaySeconds
    public const double TransientRetryDelaySeconds = 0.6;

    /// <summary>Tail recording duration in seconds kept after stop hotkey press.</summary>
    // macOS: AppState.defaultStopTailPaddingSeconds
    public const double DefaultStopTailPaddingSeconds = 0.4;

    /// <summary>Maximum time in seconds that quit defers for in-flight dictations.</summary>
    // macOS: AppState.quitDeferralTimeoutSeconds
    public const double QuitDeferralTimeoutSeconds = 10.0;

    /// <summary>Minimum spoken word count before ContentFidelityGuard activates.</summary>
    // macOS: ContentFidelityGuard.minimumTranscriptWords
    public const int FidelityMinimumTranscriptWords = 40;

    /// <summary>Smallest retained spoken-word ratio permitted before falling back to transcript.</summary>
    // macOS: ContentFidelityGuard.minimumRetainedRatio
    public const double FidelityMinimumRetainedRatio = 0.5;

    /// <summary>Fallback USD-to-INR exchange rate when live FX lookup has not succeeded.</summary>
    // macOS: AppState.usdToInrRate fallback (86.50)
    public const double DefaultUsdToInrRate = 86.50;

    /// <summary>Gets the default Svaram Cloud backend base URI.</summary>
    // macOS: GeminiService.defaultBackendBaseURL
    public static Uri DefaultBackendBaseUrl { get; } =
        new("https://svaram-admin-console.vercel.app/api/v1/gemini");

    /// <summary>Gets the ordered primary and fallback exchange rate endpoints for USD to INR.</summary>
    // macOS: ExchangeRateService.fetchUSDToINRRate URLs
    public static IReadOnlyList<Uri> ExchangeRateUrls { get; } =
    [
        new("https://open.er-api.com/v6/latest/USD"),
        new("https://api.frankfurter.dev/v1/latest?base=USD&symbols=INR"),
    ];
}
