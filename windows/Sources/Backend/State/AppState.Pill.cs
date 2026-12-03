using Svaram.Models;

namespace Svaram.State;

public sealed partial class AppState
{
    private const double NoSpeechPillResetSeconds = 1.8; // macOS: AppState.handleNoSpeechAbort schedulePillReset(after: 1.8)
    private const double MicErrorPillResetSeconds = 4.0; // macOS: AppState.startVoiceSession schedulePillReset(after: 4.0)
    private const double InterruptedPillResetSeconds = 3.0; // macOS: AppState.bindAudioCallbacks schedulePillReset(after: 3.0)
    private const double DefaultPreviewPillSeconds = 5.0; // macOS: AppState.previewFloatingPill duration = 5.0
    private const double EmptyOutputPillResetSeconds = 6.0; // macOS: AppState+VoiceSession schedulePillReset(after: 6.0)
    private const double RetryableErrorPillResetSeconds = 6.0; // macOS: AppState+VoiceSession schedulePillReset(after: canRetry ? 6.0 : 3.0)
    private const double NonRetryableErrorPillResetSeconds = 3.0; // macOS: AppState+VoiceSession schedulePillReset(after: 3.0)
    private const double StudioCompletedPillResetSeconds = 1.6; // macOS: AppState+VoiceSession schedulePillReset(after: 1.6)
    private const double ExternalCompletedPillResetSeconds = 2.2; // macOS: AppState+VoiceSession schedulePillReset(after: 2.2)

    /// <summary>Briefly shows the floating pill in listening state for preview purposes.</summary>
    // macOS: AppState.previewFloatingPill
    public void PreviewFloatingPill(double durationSeconds = DefaultPreviewPillSeconds)
    {
        if (_disposed)
        {
            return;
        }

        CancelStatusReset();
        PillState = PillIndicatorState.ListeningLocked;
        double safeDuration = double.IsFinite(durationSeconds) && durationSeconds >= 0.0
            ? durationSeconds
            : DefaultPreviewPillSeconds;
        SchedulePillReset(TimeSpan.FromSeconds(safeDuration));
    }

    // macOS: AppState+VoiceSession.ownsPill
    private bool OwnsPill(Guid runId) =>
        _activeProcessingRunId == runId
        && !_audioCapture.IsRecording
        && !_isStartingSession
        && _micPermissionTask is null
        && !_isFinishingSession;

    private void ReleaseProcessingOwnershipAndSchedulePillReset(Guid processingRunId, TimeSpan delay)
    {
        using (_processingLock.EnterScope())
        {
            if (_activeProcessingRunId == processingRunId)
            {
                _activeProcessingRunId = null;
                _activeProcessingTask = null;
                _activeProcessingCts = null;
            }
        }

        SchedulePillReset(delay);
    }

    /// <summary>Waits until all currently scheduled pill and copy-indicator reset tasks complete.</summary>
    public async Task WaitForScheduledUiResetsAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            Task? pillTask;
            using (_statusResetLock.EnterScope())
            {
                pillTask = _statusResetTask;
            }

            Task? copiedTask;
            using (_transformLock.EnterScope())
            {
                copiedTask = _copiedResetTask;
            }

            if (pillTask is null && copiedTask is null)
            {
                return;
            }

            if (pillTask is not null)
            {
                await pillTask.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            if (copiedTask is not null)
            {
                await copiedTask.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private void CancelStatusReset()
    {
        CancellationTokenSource? previous;
        using (_statusResetLock.EnterScope())
        {
            previous = _statusResetCts;
            _statusResetCts = null;
            _statusResetTask = null;
        }

        CancelSafe(previous);
    }

    private void SchedulePillReset(TimeSpan delay)
    {
        CancellationTokenSource? previous;
        CancellationTokenSource? next = null;
        CancellationToken token = CancellationToken.None;

        using (_statusResetLock.EnterScope())
        {
            previous = _statusResetCts;
            _statusResetCts = null;
            _statusResetTask = null;
            if (!_disposed)
            {
                next = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
                token = next.Token;
                _statusResetCts = next;
            }
        }

        CancelSafe(previous);
        if (next is null)
        {
            return;
        }

        Task resetTask = RunPillResetTimerAsync(delay, next, token);
        using (_statusResetLock.EnterScope())
        {
            if (ReferenceEquals(_statusResetCts, next))
            {
                _statusResetTask = resetTask;
            }
        }
    }

    private async Task RunPillResetTimerAsync(TimeSpan delay, CancellationTokenSource cts, CancellationToken token)
    {
        try
        {
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, _timeProvider, token).ConfigureAwait(false);
            }

            if (token.IsCancellationRequested || _disposed)
            {
                return;
            }

            await _uiDispatcher.InvokeAsync(() =>
            {
                using (_statusResetLock.EnterScope())
                {
                    if (token.IsCancellationRequested || !ReferenceEquals(_statusResetCts, cts))
                    {
                        return;
                    }
                }

                bool hasActiveProcessing;
                using (_processingLock.EnterScope())
                {
                    hasActiveProcessing = _activeProcessingTask is not null;
                }

                if (!_audioCapture.IsRecording
                    && !_isStartingSession
                    && !_isFinishingSession
                    && (!hasActiveProcessing || PillState.IsError || PillState.IsCompleted))
                {
                    PillState = PillIndicatorState.Resting;
                    ActiveContext = EmptyWindowsContext;
                }
            }, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            using (_statusResetLock.EnterScope())
            {
                if (ReferenceEquals(_statusResetCts, cts))
                {
                    _statusResetCts = null;
                    _statusResetTask = null;
                }
            }

            cts.Dispose();
        }
    }

    private static void CancelSafe(CancellationTokenSource? cts)
    {
        if (cts is null)
        {
            return;
        }

        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }
}
