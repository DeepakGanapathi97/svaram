using Svaram.Audio;
using Svaram.Models;
using Svaram.SystemServices;

namespace Svaram.State;

public sealed partial class AppState
{
    private const double PrewarmKeepaliveIntervalSeconds = 20.0; // macOS: AppState.startVoiceSession 20_000_000_000 ns

    /// <summary>Starts a voice recording session with an optional explicit delivery target.</summary>
    // macOS: AppState.startVoiceSession
    public void StartVoiceSession(bool locked = true, DictationTarget? target = null) =>
        _ = StartVoiceSessionInternalAsync(locked, target, CancellationToken.None);

    /// <summary>Starts a voice recording session asynchronously and awaits capture startup or permission check.</summary>
    public Task StartVoiceSessionAsync(
        bool locked = true,
        DictationTarget? target = null,
        CancellationToken cancellationToken = default) =>
        StartVoiceSessionInternalAsync(locked, target, cancellationToken);

    /// <summary>Stops the active voice recording after any configured tail padding and sends it for processing.</summary>
    // macOS: AppState+VoiceSession.finishVoiceSession
    public void FinishVoiceSession() =>
        _ = FinishVoiceSessionInternalAsync(CancellationToken.None);

    /// <summary>Stops the active voice recording asynchronously and awaits capture completion.</summary>
    public Task FinishVoiceSessionAsync(CancellationToken cancellationToken = default) =>
        FinishVoiceSessionInternalAsync(cancellationToken);

    /// <summary>Toggles a voice session from UI controls (start, finish, or cancel permission request).</summary>
    // macOS: AppState.toggleVoiceSessionFromUI
    public void ToggleVoiceSessionFromUi()
    {
        if (_disposed)
        {
            return;
        }

        if (_audioCapture.IsRecording)
        {
            FinishVoiceSession();
        }
        else if (_micPermissionTask is not null || _isStartingSession)
        {
            CancelVoiceSession();
        }
        else
        {
            StartVoiceSession(locked: true);
        }
    }

    /// <summary>Cancels the active listening session, or cancels the newest processing run if invoked from the pill close button.</summary>
    // macOS: AppState.cancelVoiceSession
    public void CancelVoiceSession() => CancelVoiceSession(playAbortSound: true);

    private void CancelVoiceSession(bool playAbortSound)
    {
        if (_disposed)
        {
            return;
        }

        _hotkeySource.ResetInteractionState();
        bool wasRecording = _audioCapture.IsRecording;
        bool wasAwaitingPermission = _micPermissionTask is not null || _isStartingSession;
        bool wasProcessing = PillState.IsProcessing;

        CancelAndDispose(ref _statusResetCts);
        CancelAndDispose(ref _contextCaptureCts);
        CancelAndDispose(ref _prewarmKeepaliveCts);
        CancelAndDispose(ref _micPermissionCts);
        CancelAndDispose(ref _startSessionCts);
        CancelAndDispose(ref _tailPaddingCts);

        _micPermissionTask = null;
        _contextCaptureTask = null;
        _isStartingSession = false;
        _isFinishingSession = false;
        _currentVoiceSessionId = null;

        // Cancelling a live recording leaves earlier dictations processing; only the pill's close
        // button on a processing dictation cancels the active processing run itself.
        if (wasProcessing && !wasRecording && !wasAwaitingPermission)
        {
            using (_processingLock.EnterScope())
            {
                CancelAndDispose(ref _activeProcessingCts);
                // macOS parity: clearing _activeProcessingTask drops the ordering link so a later run starts unchained rather than awaiting an earlier uncancelled run.
                _activeProcessingTask = null;
                _activeProcessingRunId = null;
            }
        }

        _audioCapture.Cancel();
        OnPropertyChanged(nameof(IsRecording));
        OnPropertyChanged(nameof(RecordingDurationSeconds));
        if (playAbortSound && (wasRecording || wasAwaitingPermission || wasProcessing))
        {
            _soundCues.Abort();
        }

        ActiveContext = EmptyWindowsContext;
        ClearEnhanceTransformState(_activeEnhanceTargetId);
        EnhancingRecordId = null;
        PillState = PillIndicatorState.Resting;
        EmitLog("voice_session_cancelled");
    }

    /// <summary>Aborts a live session that captured no audible speech and shows a brief feedback message.</summary>
    // macOS: AppState.handleNoSpeechAbort
    public void HandleNoSpeechAbort(string reason = "No speech detected")
    {
        _ = reason;
        if (_disposed)
        {
            return;
        }

        CancelAndDispose(ref _statusResetCts);
        CancelAndDispose(ref _contextCaptureCts);
        CancelAndDispose(ref _prewarmKeepaliveCts);
        CancelAndDispose(ref _micPermissionCts);
        CancelAndDispose(ref _startSessionCts);
        CancelAndDispose(ref _tailPaddingCts);

        _micPermissionTask = null;
        _contextCaptureTask = null;
        _isStartingSession = false;
        _isFinishingSession = false;
        _currentVoiceSessionId = null;

        _audioCapture.Cancel();
        OnPropertyChanged(nameof(IsRecording));
        OnPropertyChanged(nameof(RecordingDurationSeconds));
        _soundCues.Abort();
        ActiveContext = EmptyWindowsContext;
        ClearEnhanceTransformState(_activeEnhanceTargetId);
        EnhancingRecordId = null;
        PillState = PillIndicatorState.Error("Didn't catch that");
        EmitLog("voice_session_no_speech");
        SchedulePillReset(TimeSpan.FromSeconds(NoSpeechPillResetSeconds));
    }

    private void BindHotkeyCallbacks()
    {
        _hotkeySource.SelectedHotkey = SelectedHotkey;
        _hotkeySource.StartRequested += OnHotkeyStartRequested;
        _hotkeySource.PromoteToLockedRequested += OnHotkeyPromoteToLockedRequested;
        _hotkeySource.StopRequested += OnHotkeyStopRequested;
        _hotkeySource.CancelRequested += OnHotkeyCancelRequested;
        try
        {
            _hotkeySource.StartMonitoring(
                isRecording: () => _audioCapture.IsRecording && !_isFinishingSession,
                isSessionActive: IsSessionActiveForHotkey);
            _isHotkeyHookInstalled = true;
        }
        catch (Exception)
        {
            _isHotkeyHookInstalled = false;
            EmitLog("hotkey_hook_failed");
        }
    }

    private void UnbindHotkeyCallbacks()
    {
        _hotkeySource.StartRequested -= OnHotkeyStartRequested;
        _hotkeySource.PromoteToLockedRequested -= OnHotkeyPromoteToLockedRequested;
        _hotkeySource.StopRequested -= OnHotkeyStopRequested;
        _hotkeySource.CancelRequested -= OnHotkeyCancelRequested;
        _hotkeySource.StopMonitoring();
    }

    private void BindAudioCallbacks()
    {
        _audioCapture.SilenceTimedOut += OnAudioSilenceTimedOut;
        _audioCapture.Interrupted += OnAudioInterrupted;
        _audioCapture.LevelsChanged += OnAudioLevelsChanged;
    }

    private void UnbindAudioCallbacks()
    {
        _audioCapture.SilenceTimedOut -= OnAudioSilenceTimedOut;
        _audioCapture.Interrupted -= OnAudioInterrupted;
        _audioCapture.LevelsChanged -= OnAudioLevelsChanged;
    }

    // Esc cancels only while listening; processing keeps going unless cancelled from the pill close button.
    private bool IsSessionActiveForHotkey()
    {
        bool isListeningPill = PillState.IsListening;
        return (_audioCapture.IsRecording && !_isFinishingSession) || _isStartingSession || _micPermissionTask is not null || isListeningPill;
    }

    private void OnHotkeyStartRequested(object? sender, EventArgs e) =>
        _uiDispatcher.Enqueue(() => StartVoiceSession(locked: false));

    private void OnHotkeyPromoteToLockedRequested(object? sender, EventArgs e) =>
        _uiDispatcher.Enqueue(() =>
        {
            if (_audioCapture.IsRecording || _isStartingSession || _micPermissionTask is not null || PillState == PillIndicatorState.ListeningPtt)
            {
                PillState = PillIndicatorState.ListeningLocked;
            }
        });

    private void OnHotkeyStopRequested(object? sender, EventArgs e) =>
        _uiDispatcher.Enqueue(FinishVoiceSession);

    private void OnHotkeyCancelRequested(object? sender, EventArgs e)
    {
        bool silent = e is HotkeyCancelEventArgs { Silent: true };
        _uiDispatcher.Enqueue(() => CancelVoiceSession(playAbortSound: !silent));
    }

    private void OnAudioSilenceTimedOut(object? sender, EventArgs e) =>
        _uiDispatcher.Enqueue(() =>
        {
            if (_audioCapture.IsRecording)
            {
                HandleNoSpeechAbort("No speech detected");
            }
        });

    private void OnAudioInterrupted(object? sender, EventArgs e) =>
        _uiDispatcher.Enqueue(() =>
        {
            CancelVoiceSession();
            PillState = PillIndicatorState.Error("Microphone stream interrupted");
            EmitLog("mic_interrupted");
            SchedulePillReset(TimeSpan.FromSeconds(InterruptedPillResetSeconds));
        });

    private void OnAudioLevelsChanged(object? sender, IReadOnlyList<double> levels) =>
        _uiDispatcher.Enqueue(() =>
        {
            OnPropertyChanged(nameof(WaveformLevels));
            OnPropertyChanged(nameof(RecordingDurationSeconds));
        });

    private async Task StartVoiceSessionInternalAsync(bool locked, DictationTarget? target, CancellationToken cancellationToken)
    {
        if (_disposed || _audioCapture.IsRecording || _isStartingSession || _isFinishingSession || _micPermissionTask is not null)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        CancelAndDispose(ref _statusResetCts);
        ClearEnhanceTransformState(_activeEnhanceTargetId);

        Guid sessionId = Guid.NewGuid();
        _currentVoiceSessionId = sessionId;

        DictationTarget resolvedTarget = PastePolicy.ResolveDictationTarget(
            _foregroundWatcher.IsOwnAppFrontmost,
            SelectedTab,
            target);

        ActiveDictationTarget = resolvedTarget;
        PillState = locked ? PillIndicatorState.ListeningLocked : PillIndicatorState.ListeningPtt;

        CancelAndDispose(ref _contextCaptureCts);
        if (resolvedTarget == DictationTarget.Studio)
        {
            ActiveContext = ActiveAppContext.Studio;
            _contextCaptureTask = null;
        }
        else
        {
            ActiveContext = _contextReader.CaptureBaseline();
            CancellationTokenSource contextCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
            _contextCaptureCts = contextCts;
            _contextCaptureTask = CaptureEnrichedContextAsync(sessionId, contextCts);
        }

        StartPrewarmKeepalive(cancellationToken);

        if (_audioCapture.PermissionState == MicrophonePermissionState.Granted)
        {
            await StartCaptureAsync(sessionId, cancellationToken).ConfigureAwait(false);
            return;
        }

        CancellationTokenSource permCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
        _micPermissionCts = permCts;
        Task permissionTask = RequestPermissionAndStartAsync(sessionId, permCts);
        if (!permissionTask.IsCompleted)
        {
            _micPermissionTask = permissionTask;
        }

        await permissionTask.ConfigureAwait(false);
    }

    private async Task RequestPermissionAndStartAsync(Guid sessionId, CancellationTokenSource permCts)
    {
        try
        {
            MicrophonePermissionState permission = await _audioCapture.RequestPermissionAsync(permCts.Token).ConfigureAwait(false);
            if (permCts.IsCancellationRequested || _disposed || _currentVoiceSessionId != sessionId)
            {
                return;
            }

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (!_disposed)
                {
                    OnPropertyChanged(nameof(IsMicrophonePermissionGranted));
                    OnPropertyChanged(nameof(SetupSteps));
                }
            }, CancellationToken.None).ConfigureAwait(false);

            if (permission != MicrophonePermissionState.Granted)
            {
                await _uiDispatcher.InvokeAsync(() =>
                {
                    if (_currentVoiceSessionId != sessionId)
                    {
                        return;
                    }

                    CancelAndDispose(ref _prewarmKeepaliveCts);
                    CancelAndDispose(ref _contextCaptureCts);
                    _contextCaptureTask = null;
                    _currentVoiceSessionId = null;
                    EnhancingRecordId = null;
                    PillState = PillIndicatorState.Error("Microphone permission required");
                    SchedulePillReset(TimeSpan.FromSeconds(MicErrorPillResetSeconds));
                }, CancellationToken.None).ConfigureAwait(false);
                return;
            }

            await StartCaptureAsync(sessionId, permCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (ReferenceEquals(_micPermissionCts, permCts))
            {
                _micPermissionTask = null;
                _micPermissionCts = null;
            }

            permCts.Dispose();
        }
    }

    private async Task StartCaptureAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        CancellationTokenSource startCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
        _startSessionCts = startCts;
        _isStartingSession = true;

        try
        {
            await _audioCapture.StartAsync(startCts.Token).ConfigureAwait(false);
            if (startCts.IsCancellationRequested || _disposed || _currentVoiceSessionId != sessionId)
            {
                _audioCapture.Cancel();
                return;
            }

            _soundCues.Start();
            EmitLog("voice_session_start");
            await _uiDispatcher.InvokeAsync(() =>
            {
                if (!_disposed)
                {
                    OnPropertyChanged(nameof(IsRecording));
                    OnPropertyChanged(nameof(RecordingDurationSeconds));
                }
            }, CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            await _uiDispatcher.InvokeAsync(() =>
            {
                if (_currentVoiceSessionId != sessionId)
                {
                    return;
                }

                CancelAndDispose(ref _prewarmKeepaliveCts);
                CancelAndDispose(ref _contextCaptureCts);
                _contextCaptureTask = null;
                _currentVoiceSessionId = null;
                EnhancingRecordId = null;
                PillState = PillIndicatorState.Error(ex.Message);
                SchedulePillReset(TimeSpan.FromSeconds(MicErrorPillResetSeconds));
            }, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            _isStartingSession = false;
            if (ReferenceEquals(_startSessionCts, startCts))
            {
                _startSessionCts = null;
            }

            startCts.Dispose();
        }
    }

    private async Task<ActiveAppContext?> CaptureEnrichedContextAsync(Guid sessionId, CancellationTokenSource contextCts)
    {
        try
        {
            using CancellationTokenSource budgetCts = new(ContextSanitizer.DefaultCaptureBudget, _timeProvider);
            using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(contextCts.Token, budgetCts.Token);

            Task<ActiveAppContext> captureTask = _contextReader.CaptureAsync(ContextSanitizer.DefaultCaptureBudget, linkedCts.Token);
            Task budgetDelay = Task.Delay(ContextSanitizer.DefaultCaptureBudget, _timeProvider, linkedCts.Token);
            Task winner = await Task.WhenAny(captureTask, budgetDelay).ConfigureAwait(false);
            if (!ReferenceEquals(winner, captureTask))
            {
                await linkedCts.CancelAsync().ConfigureAwait(false);
                return null;
            }

            ActiveAppContext enriched = await captureTask.ConfigureAwait(false);
            if (contextCts.IsCancellationRequested || _disposed)
            {
                return null;
            }

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (!contextCts.IsCancellationRequested && _currentVoiceSessionId == sessionId)
                {
                    ActiveContext = enriched;
                }
            }, CancellationToken.None).ConfigureAwait(false);

            return enriched;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch
        {
            return null;
        }
    }

    private void StartPrewarmKeepalive(CancellationToken cancellationToken)
    {
        CancelAndDispose(ref _prewarmKeepaliveCts);
        CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
        _prewarmKeepaliveCts = cts;
        _ = RunPrewarmKeepaliveAsync(cts);
    }

    private async Task RunPrewarmKeepaliveAsync(CancellationTokenSource cts)
    {
        try
        {
            bool needsGemini = TranscriptionSource == TranscriptionSource.GeminiCloud
                || EffectiveFormatterSource == FormatterSource.Gemini;
            string trimmedKey = _apiKey.Trim();
            if (!needsGemini || trimmedKey.Length == 0)
            {
                return;
            }

            await _geminiClient.PrewarmConnectionAsync(trimmedKey, cts.Token).ConfigureAwait(false);
            while (!cts.IsCancellationRequested && !_disposed)
            {
                await Task.Delay(TimeSpan.FromSeconds(PrewarmKeepaliveIntervalSeconds), _timeProvider, cts.Token).ConfigureAwait(false);
                if (cts.IsCancellationRequested || _disposed || !_audioCapture.IsRecording)
                {
                    break;
                }

                bool stillNeedsGemini = TranscriptionSource == TranscriptionSource.GeminiCloud
                    || EffectiveFormatterSource == FormatterSource.Gemini;
                string latestKey = _apiKey.Trim();
                if (!stillNeedsGemini || latestKey.Length == 0)
                {
                    break;
                }

                await _geminiClient.PrewarmConnectionAsync(latestKey, cts.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
        }
        finally
        {
            if (ReferenceEquals(_prewarmKeepaliveCts, cts))
            {
                _prewarmKeepaliveCts = null;
            }

            cts.Dispose();
        }
    }

    private async Task FinishVoiceSessionInternalAsync(CancellationToken cancellationToken)
    {
        if (_disposed || _isFinishingSession)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        CancelAndDispose(ref _statusResetCts);
        ClearEnhanceTransformState(_activeEnhanceTargetId);
        CancelAndDispose(ref _prewarmKeepaliveCts);
        CancelAndDispose(ref _micPermissionCts);
        CancelAndDispose(ref _startSessionCts);
        _micPermissionTask = null;
        _isStartingSession = false;
        _currentVoiceSessionId = null;

        double padding = StopTailPaddingSeconds;
        if (padding > 0.0 && double.IsFinite(padding) && _audioCapture.IsRecording)
        {
            _isFinishingSession = true;
            PillState = PillIndicatorState.Processing(InitialProcessingStatus(_enhancingRecordId, SelectedMode, ActiveContext));
            CancellationTokenSource tailCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
            _tailPaddingCts = tailCts;

            try
            {
                // Keep the microphone open briefly so trailing syllables reach the capture buffer.
                await Task.Delay(TimeSpan.FromSeconds(padding), _timeProvider, tailCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                _isFinishingSession = false;
                if (ReferenceEquals(_tailPaddingCts, tailCts))
                {
                    _tailPaddingCts = null;
                }

                tailCts.Dispose();
            }
        }

        if (_disposed || cancellationToken.IsCancellationRequested)
        {
            return;
        }

        await CompleteVoiceSessionStopAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task CompleteVoiceSessionStopAsync(CancellationToken cancellationToken)
    {
        AudioCaptureResult? capture;
        try
        {
            capture = await _audioCapture.StopAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            await _uiDispatcher.InvokeAsync(() =>
            {
                OnPropertyChanged(nameof(IsRecording));
                OnPropertyChanged(nameof(RecordingDurationSeconds));
                CancelAndDispose(ref _contextCaptureCts);
                _contextCaptureTask = null;
                ClearEnhanceTransformState(_activeEnhanceTargetId);
                ActiveContext = EmptyWindowsContext;
                EnhancingRecordId = null;
                PillState = PillIndicatorState.Error(ex.Message);
                SchedulePillReset(TimeSpan.FromSeconds(NonRetryableErrorPillResetSeconds));
            }, CancellationToken.None).ConfigureAwait(false);
            return;
        }

        await _uiDispatcher.InvokeAsync(() =>
        {
            OnPropertyChanged(nameof(IsRecording));
            OnPropertyChanged(nameof(RecordingDurationSeconds));
            if (capture is null)
            {
                CancelAndDispose(ref _contextCaptureCts);
                _contextCaptureTask = null;
                ClearEnhanceTransformState(_activeEnhanceTargetId);
                ActiveContext = EmptyWindowsContext;
                EnhancingRecordId = null;
                PillState = PillIndicatorState.Resting;
                return;
            }

            if (capture.Duration < AudioDefaults.ShortTapAbortSeconds)
            {
                _soundCues.Abort();
                CancelAndDispose(ref _contextCaptureCts);
                _contextCaptureTask = null;
                ClearEnhanceTransformState(_activeEnhanceTargetId);
                ActiveContext = EmptyWindowsContext;
                EnhancingRecordId = null;
                PillState = PillIndicatorState.Resting;
                EmitLog("voice_session_short_tap");
                return;
            }

            bool liveDetectedSpeech = capture.HasDetectedSpeech;
            bool pcmDetectedSpeech = PcmSpeechCheck.HasAudibleSpeech(capture.WavData.Span);
            if (!liveDetectedSpeech && !pcmDetectedSpeech)
            {
                _soundCues.Abort();
                CancelAndDispose(ref _contextCaptureCts);
                _contextCaptureTask = null;
                ClearEnhanceTransformState(_activeEnhanceTargetId);
                ActiveContext = EmptyWindowsContext;
                EnhancingRecordId = null;
                PillState = PillIndicatorState.Error("Didn't catch that");
                EmitLog("voice_session_no_speech");
                SchedulePillReset(TimeSpan.FromSeconds(NoSpeechPillResetSeconds));
                return;
            }

            _soundCues.Completion();

            Guid? targetEnhanceId = EnhancingRecordId;
            EnhancingRecordId = null;
            BeginEnhanceTransformState(targetEnhanceId);

            Task<ActiveAppContext?>? pendingContextTask = _contextCaptureTask;
            _contextCaptureTask = null;

            PendingDictation job = MakePendingDictation(capture);
            PillState = PillIndicatorState.Processing(InitialProcessingStatus(targetEnhanceId, job.Mode, job.Context));
            StartProcessing(job, targetEnhanceId, pendingContextTask);
        }, CancellationToken.None).ConfigureAwait(false);
    }
}
