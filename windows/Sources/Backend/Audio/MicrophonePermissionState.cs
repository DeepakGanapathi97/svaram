namespace Svaram.Audio;

/// <summary>Represents the current microphone capture permission state.</summary>
public enum MicrophonePermissionState
{
    /// <summary>Permission status has not been determined yet.</summary>
    Unknown = 0,

    /// <summary>Microphone capture permission is granted.</summary>
    Granted = 1,

    /// <summary>Microphone capture permission was denied by the user or policy.</summary>
    Denied = 2,
}
