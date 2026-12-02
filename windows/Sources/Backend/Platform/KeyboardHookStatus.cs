namespace Svaram.Platform;

/// <summary>Reports installation health and recovery telemetry for <see cref="KeyboardHook"/>.</summary>
public readonly record struct KeyboardHookStatus(
    KeyboardHookState State,
    bool IsInstalled,
    int ReinstallCount,
    int LastWin32Error,
    DateTimeOffset UpdatedAt)
{
    /// <summary>Gets a default stopped hook status.</summary>
    public static KeyboardHookStatus Stopped => new(
        KeyboardHookState.Stopped,
        IsInstalled: false,
        ReinstallCount: 0,
        LastWin32Error: 0,
        UpdatedAt: DateTimeOffset.MinValue);
}
