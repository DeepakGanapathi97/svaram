namespace Svaram.SystemServices;

/// <summary>Polls up to 16 x 15 ms for held trigger modifier keys to rise before sending paste input.</summary>
// macOS: AccessibilityBridge.pasteText (16 x 15 ms modifier wait)
public static class ModifierReleasePolicy
{
    /// <summary>Maximum number of polling iterations before proceeding with paste.</summary>
    // macOS: AccessibilityBridge.pasteText (0..<16)
    public const int MaxPollAttempts = 16;

    /// <summary>Interval between modifier-state polls.</summary>
    // macOS: AccessibilityBridge.pasteText (15_000_000 ns)
    public static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(15);

    /// <summary>Waits up to 16 x 15 ms for <paramref name="areTriggerModifiersDown"/> to report false.</summary>
    public static async Task<bool> WaitForReleaseAsync(
        Func<bool> areTriggerModifiersDown,
        TimeProvider? timeProvider = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(areTriggerModifiersDown);
        TimeProvider clock = timeProvider ?? TimeProvider.System;

        for (int attempt = 0; attempt < MaxPollAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!areTriggerModifiersDown())
            {
                return true;
            }

            await Task.Delay(PollInterval, clock, cancellationToken).ConfigureAwait(false);
        }

        return !areTriggerModifiersDown();
    }
}
