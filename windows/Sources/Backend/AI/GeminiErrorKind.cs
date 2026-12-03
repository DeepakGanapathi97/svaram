namespace Svaram.AI;

/// <summary>Classifies failures from direct Google Gemini API requests and responses.</summary>
// macOS: GeminiServiceError
public enum GeminiErrorKind
{
    /// <summary>No Gemini API key was provided or saved.</summary>
    MissingApiKey,

    /// <summary>Gemini rejected the configured API key (400 API_KEY_INVALID, 401, or 403).</summary>
    InvalidApiKey,

    /// <summary>Gemini rate limit or quota was exceeded (HTTP 429).</summary>
    QuotaExceeded,

    /// <summary>Audio input is missing or shorter than the minimum byte threshold.</summary>
    EmptyAudio,

    /// <summary>Gemini returned a non-2xx HTTP status other than invalid-key or quota errors.</summary>
    ApiError,

    /// <summary>Gemini returned HTTP 2xx with empty candidate text.</summary>
    EmptyModelOutput,

    /// <summary>A transport-level network failure occurred before a valid HTTP response arrived.</summary>
    NetworkError,

    /// <summary>A per-request, connectivity-check, stall, or total resource timeout elapsed.</summary>
    Timeout,
}
