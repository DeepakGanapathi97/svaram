namespace Svaram.State;

/// <summary>Identifies the Gemini API key verification lifecycle phase.</summary>
public enum ApiKeyVerificationKind
{
    /// <summary>No verification running or completed yet.</summary>
    Idle,

    /// <summary>A live <c>VerifyApiKey</c> check is currently in flight.</summary>
    Verifying,

    /// <summary>The supplied API key verified cleanly against Google Gemini.</summary>
    Valid,

    /// <summary>The last API key verification attempt failed.</summary>
    Invalid,
}
