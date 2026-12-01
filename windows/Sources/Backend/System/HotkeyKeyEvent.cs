namespace Svaram.SystemServices;

/// <summary>Represents a normalized low-level keyboard event consumed by <see cref="HotkeyStateMachine"/>.</summary>
public readonly record struct HotkeyKeyEvent(
    int VirtualKey,
    int ScanCode = 0,
    bool IsExtended = false,
    bool IsInjected = false,
    bool IsKeyDown = true,
    DateTimeOffset? Timestamp = null);
