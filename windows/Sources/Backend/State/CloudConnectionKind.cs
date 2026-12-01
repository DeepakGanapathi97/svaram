namespace Svaram.State;

/// <summary>Identifies the status of a Svaram Cloud connectivity check.</summary>
public enum CloudConnectionKind
{
    /// <summary>No connectivity check has been run yet or the check was cancelled.</summary>
    Idle,

    /// <summary>A connectivity check is currently in flight.</summary>
    Checking,

    /// <summary>Svaram Cloud responded and is ready for dictation.</summary>
    Connected,

    /// <summary>The connectivity check failed or timed out.</summary>
    Error,
}
