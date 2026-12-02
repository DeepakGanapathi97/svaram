namespace Svaram.SystemServices;

/// <summary>Event arguments for <see cref="IHotkeySource.CancelRequested"/> allowing silent expiration or chord cancellation.</summary>
public sealed class HotkeyCancelEventArgs(bool silent) : EventArgs
{
    /// <summary>Shared arguments for a loud user-initiated cancel (Escape).</summary>
    public static readonly HotkeyCancelEventArgs LoudCancel = new(false);

    /// <summary>Shared arguments for a silent automatic cancel (expired isolated tap or chord).</summary>
    public static readonly HotkeyCancelEventArgs SilentCancel = new(true);

    /// <summary>Gets a value indicating whether the abort sound cue should be suppressed.</summary>
    public bool Silent { get; } = silent;
}

/// <summary>Represents the pure state-machine output for a single processed keyboard event.</summary>
public readonly record struct HotkeyDecision(
    bool Start,
    bool PromoteToLocked,
    bool Stop,
    bool Cancel,
    bool Suppress,
    bool SendMaskKey,
    bool CancelSilently = false,
    bool ScheduleDoubleTapTimeout = false)
{
    /// <summary>Gets a no-op decision that emits no actions, does not suppress the event, and sends no mask key.</summary>
    public static HotkeyDecision None => default;
}
