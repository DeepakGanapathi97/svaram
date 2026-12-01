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

        CancelAndDispose(ref _statusResetCts);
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

    private void SchedulePillReset(TimeSpan delay)
    {
        CancelAndDispose(ref _statusResetCts);
        if (_disposed)
        {
            return;
        }

        CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
        _statusResetCts = cts;
        _ = RunPillResetTimerAsync(delay, cts);
    }

    private async Task RunPillResetTimerAsync(TimeSpan delay, CancellationTokenSource cts)
    {
        try
        {
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, _timeProvider, cts.Token).ConfigureAwait(false);
            }

            if (cts.IsCancellationRequested || _disposed)
            {
                return;
            }

            await _uiDispatcher.InvokeAsync(() =>
            {
                bool hasActiveProcessing;
                using (_processingLock.EnterScope())
                {
                    hasActiveProcessing = _activeProcessingTask is not null;
                }

                if (!cts.IsCancellationRequested && !_audioCapture.IsRecording && !_isStartingSession && !_isFinishingSession && !hasActiveProcessing)
                {
                    PillState = PillIndicatorState.Resting;
                    ActiveContext = EmptyWindowsContext;
                }
            }, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (ReferenceEquals(_statusResetCts, cts))
            {
                _statusResetCts = null;
            }

            cts.Dispose();
        }
    }
}
