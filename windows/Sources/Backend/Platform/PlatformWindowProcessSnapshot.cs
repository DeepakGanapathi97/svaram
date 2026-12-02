namespace Svaram.Platform;

/// <summary>Captures fast Win32 foreground window and resolved process metadata.</summary>
internal sealed record PlatformWindowProcessSnapshot(
    IntPtr WindowHandle,
    int ProcessId,
    string ImagePath,
    string ExecutableName,
    string FileDescription,
    string WindowTitle,
    string ApplicationUserModelId = "",
    bool IsApplicationFrameHost = false);
