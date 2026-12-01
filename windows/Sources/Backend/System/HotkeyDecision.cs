namespace Svaram.SystemServices;

/// <summary>Represents the pure state-machine output for a single processed keyboard event.</summary>
public readonly record struct HotkeyDecision(
    bool Start,
    bool PromoteToLocked,
    bool Stop,
    bool Cancel,
    bool Suppress,
    bool SendMaskKey)
{
    /// <summary>Gets a no-op decision that emits no actions, does not suppress the event, and sends no mask key.</summary>
    public static HotkeyDecision None => default;
}
