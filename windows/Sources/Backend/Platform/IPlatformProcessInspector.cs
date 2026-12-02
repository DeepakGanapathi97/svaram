namespace Svaram.Platform;

/// <summary>Queries the current foreground window and its owning process metadata.</summary>
internal interface IPlatformProcessInspector
{
    /// <summary>Gets the current process identifier.</summary>
    int CurrentProcessId { get; }

    /// <summary>Captures metadata for the active foreground window and resolves hosted UWP processes.</summary>
    PlatformWindowProcessSnapshot? CaptureForegroundWindow();
}
