using Svaram.Models;

namespace Svaram.SystemServices;

/// <summary>Platform source for global dictation hotkey events implemented in Svaram.Platform.</summary>
public interface IHotkeySource : IDisposable
{
    /// <summary>Gets or sets the active hotkey option monitored by the hook.</summary>
    HotkeyOption SelectedHotkey { get; set; }

    /// <summary>Gets or sets an optional user-recorded custom hotkey binding, or <c>null</c> to use <see cref="SelectedHotkey"/>.</summary>
    CustomHotkeyBinding? CustomHotkey { get; set; }

    /// <summary>Gets a value indicating whether trigger modifier keys are currently held down.</summary>
    bool AreTriggerModifiersDown { get; }

    /// <summary>Occurs when a hotkey press starts a dictation session.</summary>
    event EventHandler? StartRequested;

    /// <summary>Occurs when a dictation session promotes to locked hands-free mode.</summary>
    event EventHandler? PromoteToLockedRequested;

    /// <summary>Occurs when a subsequent hotkey press finishes recording.</summary>
    event EventHandler? StopRequested;

    /// <summary>Occurs when Escape or a conflicting shortcut chord cancels the active session.</summary>
    event EventHandler? CancelRequested;

    /// <summary>Starts listening for global hotkey events using the supplied state queries.</summary>
    void StartMonitoring(Func<bool> isRecording, Func<bool> isSessionActive);

    /// <summary>Stops listening for global hotkey events.</summary>
    void StopMonitoring();

    /// <summary>Clears transient double-tap or lock state after UI-triggered completion or cancellation.</summary>
    void ResetInteractionState() { }

    /// <summary>Enters temporary raw key-capture mode so the UI shortcut recorder observes held key chords safely.</summary>
    void BeginShortcutCapture(Action<IReadOnlyList<int>, bool> onCaptureUpdate) { }

    /// <summary>Exits temporary raw key-capture mode and resumes normal global hotkey monitoring.</summary>
    void EndShortcutCapture() { }
}
