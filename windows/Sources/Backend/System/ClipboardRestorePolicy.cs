namespace Svaram.SystemServices;

/// <summary>Enforces the 500 ms clipboard restore delay and sequence-number guard after pasting.</summary>
// macOS: AccessibilityBridge.scheduleClipboardRestoreIfNeeded
public static class ClipboardRestorePolicy
{
    /// <summary>Delay after writing clipboard text before restoring the previous clipboard snapshot.</summary>
    // macOS: AccessibilityBridge.scheduleClipboardRestoreIfNeeded (500_000_000 ns)
    public static readonly TimeSpan RestoreDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>Returns whether a clipboard restore should be scheduled for the given setting and snapshot.</summary>
    public static bool ShouldScheduleRestore(bool restoreClipboardSetting, ClipboardSnapshot? previousSnapshot) =>
        restoreClipboardSetting && previousSnapshot is not null && !previousSnapshot.IsEmpty;

    /// <summary>Returns whether the clipboard should be restored given current sequence-number parity.</summary>
    public static bool ShouldRestore(
        bool restoreClipboardSetting,
        ClipboardSnapshot? previousSnapshot,
        uint writtenSequenceNumber,
        uint currentSequenceNumber) =>
        ShouldScheduleRestore(restoreClipboardSetting, previousSnapshot)
        && currentSequenceNumber == writtenSequenceNumber;

    /// <summary>Waits 500 ms via <paramref name="timeProvider"/> and restores <paramref name="previousSnapshot"/> only if sequence number is unchanged.</summary>
    public static async Task<bool> RestoreIfUnchangedAsync(
        IClipboard clipboard,
        ClipboardSnapshot? previousSnapshot,
        uint writtenSequenceNumber,
        bool restoreClipboardSetting,
        TimeProvider? timeProvider = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        cancellationToken.ThrowIfCancellationRequested();

        if (!ShouldScheduleRestore(restoreClipboardSetting, previousSnapshot))
        {
            return false;
        }

        TimeProvider clock = timeProvider ?? TimeProvider.System;
        await Task.Delay(RestoreDelay, clock, cancellationToken).ConfigureAwait(false);

        uint currentSequence = clipboard.GetSequenceNumber();
        if (!ShouldRestore(restoreClipboardSetting, previousSnapshot, writtenSequenceNumber, currentSequence))
        {
            return false;
        }

        return await clipboard.RestoreSnapshotAsync(previousSnapshot!, cancellationToken).ConfigureAwait(false);
    }
}
