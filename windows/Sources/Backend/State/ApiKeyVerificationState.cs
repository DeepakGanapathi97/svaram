namespace Svaram.State;

/// <summary>Represents the immutable Gemini API key verification state shown in Setup and Preferences.</summary>
// macOS: AppState.VerificationState
public readonly record struct ApiKeyVerificationState
{
    private ApiKeyVerificationState(ApiKeyVerificationKind kind, int modelCount, string message)
    {
        Kind = kind;
        ModelCount = modelCount;
        Message = message;
    }

    /// <summary>Gets the idle verification state.</summary>
    public static ApiKeyVerificationState Idle { get; } = new(ApiKeyVerificationKind.Idle, 0, string.Empty);

    /// <summary>Gets the in-flight verifying state.</summary>
    public static ApiKeyVerificationState Verifying { get; } =
        new(ApiKeyVerificationKind.Verifying, 0, AppState.GeminiKeyCheckingMessage);

    /// <summary>Gets the verification phase kind.</summary>
    public ApiKeyVerificationKind Kind { get; }

    /// <summary>Gets the number of models returned during verification.</summary>
    public int ModelCount { get; }

    /// <summary>Gets the user-facing status or error message.</summary>
    public string Message { get; }

    /// <summary>Gets whether verification is idle.</summary>
    public bool IsIdle => Kind == ApiKeyVerificationKind.Idle;

    /// <summary>Gets whether verification is currently in flight.</summary>
    public bool IsVerifying => Kind == ApiKeyVerificationKind.Verifying;

    /// <summary>Gets whether the API key verified as valid.</summary>
    public bool IsValid => Kind == ApiKeyVerificationKind.Valid;

    /// <summary>Gets whether verification failed.</summary>
    public bool IsInvalid => Kind == ApiKeyVerificationKind.Invalid;

    /// <summary>Creates a valid state for <paramref name="modelCount"/> discovered models.</summary>
    public static ApiKeyVerificationState Valid(int modelCount) =>
        new(ApiKeyVerificationKind.Valid, Math.Max(0, modelCount), AppState.GeminiKeyReadyStatus);

    /// <summary>Creates an invalid state with a secret-safe error message.</summary>
    public static ApiKeyVerificationState Invalid(string message) =>
        new(ApiKeyVerificationKind.Invalid, 0, message ?? string.Empty);
}
