namespace Svaram.AI;

/// <summary>Represents a consumer-safe cloud service failure with HTTP status, Gemini error status, and redacted message.</summary>
// macOS: GeminiServiceError
public sealed class ComposeServiceException : Exception
{
    /// <summary>Initializes a <see cref="ComposeServiceException"/> with error details and a secret-redacted message.</summary>
    public ComposeServiceException(
        ComposeErrorKind kind,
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
    public ComposeErrorKind Kind { get; }

    /// <summary>Gets the HTTP status code when an HTTP response was received.</summary>
    public int? HttpStatusCode { get; }

    /// <summary>Gets the Gemini or proxy <c>error.status</c> string when present in JSON.</summary>
    public string? ErrorStatus { get; }

    /// <summary>Gets the parsed <c>Retry-After</c> duration when supplied by the server.</summary>
    public TimeSpan? RetryAfter { get; }

    /// <summary>Gets the user-facing error message matching macOS <c>GeminiServiceError</c> copy.</summary>
    public string ConsumerMessage { get; }

    /// <summary>Creates an exception matching macOS <c>GeminiServiceError.missingApiKey</c>.</summary>
    public static ComposeServiceException MissingClientKey() =>
        new(
            ComposeErrorKind.MissingClientKey,
            "Cloud service configuration unavailable. Check your connection in Preferences.");

    /// <summary>Creates an exception matching macOS <c>GeminiServiceError.emptyAudio</c>.</summary>
    public static ComposeServiceException EmptyAudio() =>
        new(
            ComposeErrorKind.EmptyAudio,
            "No audio was captured. Press your shortcut key to speak.");

    /// <summary>Creates an exception matching macOS <c>GeminiServiceError.emptyModelOutput</c>.</summary>
    public static ComposeServiceException EmptyModelOutput() =>
        new(
            ComposeErrorKind.EmptyModelOutput,
            "Didn't catch that. Try speaking clearly or checking your microphone.");

    /// <summary>Creates an exception matching macOS <c>GeminiServiceError.apiError</c>.</summary>
    public static ComposeServiceException ApiError(
        int statusCode,
        string message,
        string? errorStatus = null,
        TimeSpan? retryAfter = null,
        Exception? innerException = null)
    {
        string redacted = GeminiStreamParser.RedactSecrets(message);
        return new ComposeServiceException(
            ComposeErrorKind.ApiError,
            $"Service error ({statusCode}): {redacted}",
            httpStatusCode: statusCode,
            errorStatus: string.IsNullOrWhiteSpace(errorStatus) ? null : errorStatus.Trim(),
            retryAfter: retryAfter,
            innerException: innerException);
    }

    /// <summary>Creates a timeout exception with a secret-redacted consumer message.</summary>
    public static ComposeServiceException Timeout(string message, Exception? innerException = null) =>
        new(
            ComposeErrorKind.Timeout,
            $"Service error (408): {GeminiStreamParser.RedactSecrets(message)}",
            httpStatusCode: 408,
            errorStatus: "DEADLINE_EXCEEDED",
            innerException: innerException);

    /// <summary>Creates a transport-level network failure exception with a secret-redacted consumer message.</summary>
    public static ComposeServiceException NetworkError(string message, Exception? innerException = null) =>
        new(
            ComposeErrorKind.NetworkError,
            $"Service error (0): {GeminiStreamParser.RedactSecrets(message)}",
            httpStatusCode: 0,
            innerException: innerException);
}
