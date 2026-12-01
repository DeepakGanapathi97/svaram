namespace Svaram.SystemServices;

/// <summary>Provides sequence-number-guarded clipboard snapshots, text writes, and multi-format restores.</summary>
public interface IClipboard
{
    /// <summary>Returns the current OS clipboard sequence number.</summary>
    uint GetSequenceNumber();

    /// <summary>Captures a multi-format snapshot of the current clipboard contents, or null if empty.</summary>
    Task<ClipboardSnapshot?> CaptureSnapshotAsync(CancellationToken cancellationToken = default);

    /// <summary>Writes text to the clipboard, optionally excluding it from clipboard history and cloud sync, and returns the new sequence number.</summary>
    Task<uint> SetTextAsync(string text, bool excludeFromHistory = true, CancellationToken cancellationToken = default);

    /// <summary>Restores a previously captured multi-format clipboard snapshot.</summary>
    Task<bool> RestoreSnapshotAsync(ClipboardSnapshot snapshot, CancellationToken cancellationToken = default);
}
