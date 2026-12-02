using Svaram.Models;

namespace Svaram.SystemServices;

/// <summary>Tracks foreground window ownership, focus state, and target window restoration across dictations.</summary>
public interface IForegroundWatcher : IDisposable
{
    /// <summary>Gets the current Svaram process identifier.</summary>
    int OwnProcessId { get; }

    /// <summary>Gets a value indicating whether Svaram itself is currently the foreground application.</summary>
    bool IsOwnAppFrontmost { get; }

    /// <summary>Gets a value indicating whether an editable text field inside Svaram currently has focus.</summary>
    bool IsOwnTextFieldFocused { get; }

    /// <summary>Gets the most recent non-ignored external application context.</summary>
    ActiveAppContext LastTargetApp { get; }

    /// <summary>Occurs when a new non-ignored external target application becomes foreground.</summary>
    event EventHandler<ActiveAppContext>? TargetAppChanged;

    /// <summary>Starts monitoring foreground window changes.</summary>
    void StartMonitoring();

    /// <summary>Stops monitoring foreground window changes.</summary>
    void StopMonitoring();

    /// <summary>Returns whether the current foreground window still matches <paramref name="target"/>.</summary>
    bool IsForegroundTarget(ActiveAppContext target);

    /// <summary>Attempts to restore foreground focus to <paramref name="target"/> before pasting.</summary>
    Task<bool> TryRestoreTargetFocusAsync(ActiveAppContext target, CancellationToken cancellationToken = default);
}
