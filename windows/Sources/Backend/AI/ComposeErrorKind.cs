namespace Svaram.AI;

/// <summary>Classifies errors surfaced by <see cref="ComposeClient"/>.</summary>
// macOS: GeminiServiceError cases
public enum ComposeErrorKind
{
    /// <summary>Cloud client configuration or key is missing.</summary>
    MissingClientKey,

    /// <summary>Captured audio is empty or shorter than the minimum threshold.</summary>
    EmptyAudio,

    /// <summary>HTTP error returned by the Svaram Cloud compose or proxy API.</summary>
    ApiError,

    /// <summary>Model returned an empty response with no usable transcript or formatted text.</summary>
    EmptyModelOutput,

    /// <summary>Transport or socket error prevented completing the request.</summary>
    NetworkError,

    /// <summary>Request or resource timeout elapsed before completion.</summary>
    Timeout,
}
