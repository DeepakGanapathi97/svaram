namespace Svaram.AI;

/// <summary>Represents a consumer-safe Gemini API failure with status code, error status, and redacted copy.</summary>
// macOS: GeminiServiceError
public sealed class GeminiServiceException : Exception
{
    /// <summary>Initializes a <see cref="GeminiServiceException"/> with error classification and secret-redacted copy.</summary>
    public GeminiServiceException(
        GeminiErrorKind kind,
        string consumerMessage,
        int? httpStatusCode = null,
        string? errorStatus = null,
        TimeSpan? retryAfter = null,
        Exception? innerException = null)
        : base(GeminiStreamParser.RedactSecrets(consumerMessage), innerException)
    {
        Kind = kind;
        HttpStatusCode = httpStatusCode;
        ErrorStatus = errorStatus;
        RetryAfter = retryAfter;
        ConsumerMessage = Message;
    }

    /// <summary>Gets the failure classification.</summary>
    public GeminiErrorKind Kind { get; }

    /// <summary>Gets the HTTP status code when an HTTP response was received.</summary>
    public int? HttpStatusCode { get; }

    /// <summary>Gets the Gemini <c>error.status</c> string when present in JSON.</summary>
    public string? ErrorStatus { get; }

    /// <summary>Gets the parsed <c>Retry-After</c> duration when supplied by the server.</summary>
    public TimeSpan? RetryAfter { get; }

    /// <summary>Gets the secret-redacted error message matching macOS <c>GeminiServiceError</c> copy.</summary>
    public string ConsumerMessage { get; }

    /// <summary>Creates an exception matching macOS <c>GeminiServiceError.missingApiKey</c>.</summary>
    public static GeminiServiceException MissingApiKey() =>
        new(
            GeminiErrorKind.MissingApiKey,
            "Add a Gemini API key in Preferences");

    /// <summary>Creates an exception matching macOS <c>GeminiServiceError.emptyAudio</c>.</summary>
    public static GeminiServiceException EmptyAudio() =>
        new(
            GeminiErrorKind.EmptyAudio,
            "No audio was captured. Press your shortcut key to speak.");

    /// <summary>Creates an exception matching macOS <c>GeminiServiceError.emptyModelOutput</c>.</summary>
    public static GeminiServiceException EmptyModelOutput() =>
        new(
            GeminiErrorKind.EmptyModelOutput,
            "Didn't catch that. Try speaking clearly or checking your microphone.");

    /// <summary>Creates an API error classifying 400 <c>API_KEY_INVALID</c>, 401, 403, and 429 while preserving macOS copy.</summary>
    public static GeminiServiceException ApiError(
        int statusCode,
        string message,
        string? errorStatus = null,
        string? errorReason = null,
        TimeSpan? retryAfter = null,
        Exception? innerException = null)
    {
        string redacted = GeminiStreamParser.RedactSecrets(message);
        string? trimmedStatus = string.IsNullOrWhiteSpace(errorStatus) ? null : errorStatus.Trim();
        string? trimmedReason = string.IsNullOrWhiteSpace(errorReason) ? null : errorReason.Trim();

        GeminiErrorKind kind = ClassifyApiError(statusCode, trimmedStatus, trimmedReason, redacted);
        return new GeminiServiceException(
            kind,
            $"Service error ({statusCode}): {redacted}",
            httpStatusCode: statusCode,
            errorStatus: trimmedStatus,
            retryAfter: retryAfter,
            innerException: innerException);
    }

    /// <summary>Creates a timeout exception with secret-redacted copy.</summary>
    public static GeminiServiceException Timeout(string message, Exception? innerException = null) =>
        new(
            GeminiErrorKind.Timeout,
            $"Service error (408): {GeminiStreamParser.RedactSecrets(message)}",
            httpStatusCode: 408,
            errorStatus: "DEADLINE_EXCEEDED",
            innerException: innerException);

    /// <summary>Creates a transport-level network failure exception with secret-redacted copy.</summary>
    public static GeminiServiceException NetworkError(string message, Exception? innerException = null) =>
        new(
            GeminiErrorKind.NetworkError,
            $"Service error (0): {GeminiStreamParser.RedactSecrets(message)}",
            httpStatusCode: 0,
            innerException: innerException);

    private static GeminiErrorKind ClassifyApiError(
        int statusCode,
        string? errorStatus,
        string? errorReason,
        string redactedMessage)
    {
        if (statusCode is 401 or 403)
        {
            return GeminiErrorKind.InvalidApiKey;
        }

        if (statusCode == 400
            && (string.Equals(errorReason, "API_KEY_INVALID", StringComparison.OrdinalIgnoreCase)
                || string.Equals(errorStatus, "API_KEY_INVALID", StringComparison.OrdinalIgnoreCase)
                || redactedMessage.Contains("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase)))
        {
            return GeminiErrorKind.InvalidApiKey;
        }

        if (statusCode == 429)
        {
            return GeminiErrorKind.QuotaExceeded;
        }

        return GeminiErrorKind.ApiError;
    }
}
