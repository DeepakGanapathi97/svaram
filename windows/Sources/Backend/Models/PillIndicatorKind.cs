namespace Svaram.Models;

/// <summary>Identifies the active phase of the floating pill state machine.</summary>
public enum PillIndicatorKind
{
    /// <summary>Idle state when no dictation is active.</summary>
    Resting,

    /// <summary>Push-to-talk listening state.</summary>
    ListeningPtt,

    /// <summary>Hands-free locked listening state.</summary>
    ListeningLocked,

    /// <summary>Transcribing or formatting audio state with status text.</summary>
    Processing,

    /// <summary>Completed dictation state with outcome status text.</summary>
    Completed,

    /// <summary>Error state with user-facing message.</summary>
    Error,
}
