namespace Svaram.Platform;

/// <summary>Indicates that Windows microphone capture was denied by system privacy settings or endpoint access policy.</summary>
public sealed class MicrophoneAccessDeniedException : UnauthorizedAccessException
{
    /// <summary>Initializes a new access-denied exception with the Windows microphone privacy settings deep link.</summary>
    public MicrophoneAccessDeniedException(
        string message,
        Uri? settingsUri = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        SettingsUri = settingsUri ?? new Uri(WasapiCapture.PrivacySettingsDeepLink);
    }

    /// <summary>Gets the Windows Settings deep-link URI for microphone privacy controls.</summary>
    public Uri SettingsUri { get; }
}
