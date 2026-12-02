using Svaram.Audio;

namespace Svaram.Platform;

/// <summary>Captures microphone audio through Windows WASAPI shared event-driven mode and feeds Svaram's portable VAD pipeline.</summary>
public sealed class WasapiCapture : IAudioCapture, IDisposable
{
    /// <summary>Windows Settings deep-link URI for microphone privacy permissions.</summary>
    public const string PrivacySettingsDeepLink = "ms-settings:privacy-microphone";

    /// <summary>Environment variable enabling privacy-safe VAD calibration level logging (levels and counts only).</summary>
    public const string VadCalibrationEnvironmentVariable = "SVARAM_VAD_CALIBRATION_LOG";

    /// <summary>Number of 16 kHz mono samples per 33 ms meter and VAD evaluation frame.</summary>
    // macOS: AudioCaptureService.startRecording meterTimer (~33 ms, 528 samples at 16 kHz)
    public const int MeterFrameSamples = 528;

    private const int EventWaitTimeoutMs = 33;
    private const int DisposeThreadJoinTimeoutMs = 2_000;

    private readonly Func<IAudioEndpointEnumerator> _enumeratorFactory;
    private readonly IMicrophonePrivacyReader _privacyReader;
    private readonly TimeProvider _timeProvider;
    private readonly Func<string, string?> _environmentVariableReader;
    private readonly WasapiCaptureProcessor _processor;
    private readonly Lock _stateLock = new();
    private readonly WaveformLevelBuffer _waveformBuffer = new();

    private WasapiCaptureSession? _activeSession;
    private WasapiCaptureSession? _previousSession;
    private MicrophonePermissionState _permissionState;
    private bool _isRecording;
    private bool _hasDetectedSpeech;
    private double _recordingDurationSeconds;
    private bool _disposed;

    /// <summary>Initializes a new WASAPI microphone capture service using Windows COM endpoints and the system clock.</summary>
    public WasapiCapture()
        : this(
            enumeratorFactory: CreatePlatformEnumerator,
            privacyReader: new WindowsMicrophonePrivacyReader(),
            timeProvider: null,
            environmentVariableReader: null,
            calibrationLogSink: null)
    {
    }

    /// <summary>Initializes a new WASAPI microphone capture service with an injectable clock and calibration telemetry sink.</summary>
    public WasapiCapture(
        TimeProvider? timeProvider,
        Func<string, string?>? environmentVariableReader = null,
        Action<WasapiCalibrationLogEvent>? calibrationLogSink = null)
        : this(
            enumeratorFactory: CreatePlatformEnumerator,
            privacyReader: new WindowsMicrophonePrivacyReader(),
            timeProvider: timeProvider,
            environmentVariableReader: environmentVariableReader,
            calibrationLogSink: calibrationLogSink)
    {
    }

    internal WasapiCapture(
        IAudioEndpointEnumerator endpointEnumerator,
        IMicrophonePrivacyReader privacyReader,
        TimeProvider? timeProvider = null,
        Func<string, string?>? environmentVariableReader = null,
        Action<WasapiCalibrationLogEvent>? calibrationLogSink = null)
        : this(
            enumeratorFactory: () => endpointEnumerator ?? throw new ArgumentNullException(nameof(endpointEnumerator)),
            privacyReader: privacyReader,
            timeProvider: timeProvider,
            environmentVariableReader: environmentVariableReader,
            calibrationLogSink: calibrationLogSink)
    {
    }

    private WasapiCapture(
        Func<IAudioEndpointEnumerator> enumeratorFactory,
        IMicrophonePrivacyReader privacyReader,
        TimeProvider? timeProvider,
        Func<string, string?>? environmentVariableReader,
        Action<WasapiCalibrationLogEvent>? calibrationLogSink)
    {
        _enumeratorFactory = enumeratorFactory ?? throw new ArgumentNullException(nameof(enumeratorFactory));
        _privacyReader = privacyReader ?? throw new ArgumentNullException(nameof(privacyReader));
        _timeProvider = timeProvider ?? TimeProvider.System;
        _environmentVariableReader = environmentVariableReader ?? Environment.GetEnvironmentVariable;
        _processor = new WasapiCaptureProcessor(_timeProvider, calibrationLogSink);
        _permissionState = _privacyReader.ReadConsentState();
    }

    /// <inheritdoc />
    public bool IsRecording
    {
        get
        {
            using (_stateLock.EnterScope())
            {
                return _isRecording;
            }
        }
    }

    /// <inheritdoc />
    public bool HasDetectedSpeech
    {
        get
        {
            using (_stateLock.EnterScope())
            {
                return _hasDetectedSpeech;
            }
        }
    }

    /// <inheritdoc />
    public double RecordingDurationSeconds
    {
        get
        {
            using (_stateLock.EnterScope())
            {
                return _recordingDurationSeconds;
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<double> WaveformLevels
    {
        get
        {
            using (_stateLock.EnterScope())
            {
                return _waveformBuffer.Levels;
            }
        }
    }

    /// <inheritdoc />
    public MicrophonePermissionState PermissionState
    {
        get
        {
            using (_stateLock.EnterScope())
            {
                return _permissionState;
            }
        }
    }

    /// <summary>Gets the Windows Settings deep-link URI for microphone privacy permissions.</summary>
    public Uri PrivacySettingsUri { get; } = new(PrivacySettingsDeepLink);

    /// <inheritdoc />
    public event EventHandler<IReadOnlyList<double>>? LevelsChanged;

    /// <inheritdoc />
    public event EventHandler? SilenceTimedOut;

    /// <inheritdoc />
    public event EventHandler? Interrupted;

    /// <inheritdoc />
    public void RefreshPermissionState()
    {
        if (_disposed)
        {
            return;
        }

        SetPermissionState(_privacyReader.ReadConsentState());
    }

    /// <inheritdoc />
    public async Task<MicrophonePermissionState> RequestPermissionAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        MicrophonePermissionState registryState = _privacyReader.ReadConsentState();
        if (registryState is MicrophonePermissionState.Denied or MicrophonePermissionState.Granted)
        {
            SetPermissionState(registryState);
            return registryState;
        }

        MicrophonePermissionState probedState = await WasapiEndpointOpener.ProbePermissionAsync(
            _enumeratorFactory,
            PrivacySettingsUri,
            cancellationToken).ConfigureAwait(false);
        SetPermissionState(probedState);
        return probedState;
    }

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        WasapiCaptureSession? priorSession = DetachPriorSessionForStart();
        if (priorSession is not null)
        {
            priorSession.RequestCancel();
            await priorSession.CompletionTcs.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        WasapiCaptureSession session = BeginNewSession();
        StartCaptureThread(session, cancellationToken);

        try
        {
            await session.StartupTcs.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            session.RequestCancel();
            await session.CompletionTcs.Task.ConfigureAwait(false);
            throw;
        }
        catch
        {
            await session.CompletionTcs.Task.ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<AudioCaptureResult?> StopAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        WasapiCaptureSession? session;
        using (_stateLock.EnterScope())
        {
            session = _activeSession;
        }

        if (session is null || !session.TryClaimStop())
        {
            return null;
        }

        session.RequestStop();
        try
        {
            return await session.CompletionTcs.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            session.RequestCancel();
            await session.CompletionTcs.Task.ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc />
    public void Cancel()
    {
        WasapiCaptureSession? session;
        using (_stateLock.EnterScope())
        {
            session = _activeSession;
            _isRecording = false;
            _waveformBuffer.Reset();
        }

        session?.RequestCancel();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        WasapiCaptureSession? sessionToJoin;
        using (_stateLock.EnterScope())
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            sessionToJoin = _activeSession ?? _previousSession;
            _activeSession = null;
            _isRecording = false;
            _waveformBuffer.Reset();
        }

        if (sessionToJoin is null)
        {
            return;
        }

        sessionToJoin.RequestCancel();
        Thread? thread = sessionToJoin.CaptureThread;
        if (thread is not null && thread != Thread.CurrentThread && thread.IsAlive)
        {
            thread.Join(DisposeThreadJoinTimeoutMs);
        }
    }

    private WasapiCaptureSession? DetachPriorSessionForStart()
    {
        using (_stateLock.EnterScope())
        {
            if (_activeSession is not null)
            {
                WasapiCaptureSession prior = _activeSession;
                _activeSession = null;
                _isRecording = false;
                _waveformBuffer.Reset();
                return prior;
            }

            if (_previousSession is not null && !_previousSession.CompletionTcs.Task.IsCompleted)
            {
                return _previousSession;
            }

            return null;
        }
    }

    private WasapiCaptureSession BeginNewSession()
    {
        WasapiCaptureSession session = new(_timeProvider, IsCalibrationLoggingEnabled());
        using (_stateLock.EnterScope())
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _activeSession = session;
            _previousSession = session;
            _isRecording = false;
            _hasDetectedSpeech = false;
            _recordingDurationSeconds = 0.0;
            _waveformBuffer.Reset();
        }

        return session;
    }

    private void StartCaptureThread(WasapiCaptureSession session, CancellationToken startToken)
    {
        Thread thread = new(() => RunCaptureThread(session, startToken))
        {
            IsBackground = true,
            Name = "Svaram.WasapiCapture",
        };
        if (OperatingSystem.IsWindows())
        {
            thread.SetApartmentState(ApartmentState.MTA);
        }

        session.CaptureThread = thread;
        thread.Start();
    }

    private static IAudioEndpointEnumerator CreatePlatformEnumerator()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(6, 0, 6000))
        {
            throw new PlatformNotSupportedException("WASAPI microphone capture requires Windows.");
        }

        return new ComAudioEndpointEnumerator();
    }

    private void RunCaptureThread(WasapiCaptureSession session, CancellationToken startToken)
    {
        IDisposable? mmcssScope = OperatingSystem.IsWindowsVersionAtLeast(6, 0, 6000)
            ? ComAudioHelpers.TryEnterProAudioMmcss()
            : null;
        IAudioEndpointEnumerator? enumerator = null;
        IDisposable? notificationRegistration = null;
        IAudioEndpoint? endpoint = null;
        IAudioClientSession? audioClient = null;
        IAudioCaptureClientSession? captureClient = null;
        AudioCaptureResult? captureResult = null;
        Exception? startupError = null;
        bool pendingTimeoutEvent = false;
        bool pendingInterruptedEvent = false;

        try
        {
            enumerator = _enumeratorFactory();
            notificationRegistration = enumerator.RegisterEndpointNotificationCallback(
                new WasapiCaptureNotificationSink(session, HandleNotificationInterruption));
            (endpoint, audioClient, captureClient) = InitializeAndStartCapture(enumerator, session, startToken);

            session.SilenceWatchdogTimer = _timeProvider.CreateTimer(
                static state => ((WasapiCaptureSession)state!).SignalSampleReady(),
                session,
                TimeSpan.FromMilliseconds(EventWaitTimeoutMs),
                TimeSpan.FromMilliseconds(EventWaitTimeoutMs));

            session.StartupTcs.TrySetResult();
            (pendingTimeoutEvent, pendingInterruptedEvent) = RunCaptureLoop(session, captureClient);

            if (session.StopMode == WasapiCaptureSession.StopModeStopRequested)
            {
                captureResult = CompleteStopCapture(session, audioClient, captureClient);
            }
            else
            {
                TryStopClient(audioClient);
            }
        }
        catch (MicrophoneAccessDeniedException deniedEx)
        {
            SetPermissionState(MicrophonePermissionState.Denied);
            startupError = deniedEx;
        }
        catch (Exception ex)
        {
            startupError = ex;
        }
        finally
        {
            CleanupAndNotifySession(
                session,
                mmcssScope,
                enumerator,
                notificationRegistration,
                endpoint,
                audioClient,
                captureClient,
                captureResult,
                startupError,
                pendingTimeoutEvent,
                pendingInterruptedEvent);
        }
    }

    private (IAudioEndpoint Endpoint, IAudioClientSession Client, IAudioCaptureClientSession CaptureClient)
        InitializeAndStartCapture(
            IAudioEndpointEnumerator enumerator,
            WasapiCaptureSession session,
            CancellationToken startToken)
    {
        ThrowIfStartAborted(session, startToken);

        (IAudioEndpoint endpoint, IAudioClientSession audioClient, AudioMixFormat mixFormat, AudioEndpointRole role, string endpointId) =
            WasapiEndpointOpener.OpenCaptureEndpointWithFallback(
                enumerator,
                PrivacySettingsUri,
                () => session.StopMode != WasapiCaptureSession.StopModeRunning,
                startToken);

        IAudioCaptureClientSession? captureClient = null;
        try
        {
            session.MixFormat = mixFormat;
            session.ActiveRole = role;
            session.ActiveEndpointId = endpointId;

            ThrowIfStartAborted(session, startToken);

            session.Resampler = new AudioResampler(mixFormat.SampleRateHz, mixFormat.Channels, AudioDefaults.TargetSampleRateHz);
            audioClient.SetEventHandle(session.SampleReadyEvent);
            captureClient = audioClient.GetCaptureClient();

            try
            {
                audioClient.Start();
            }
            catch (Exception ex) when (WasapiHResults.IsAccessDenied(ex) || WasapiHResults.IsDeviceInvalidated(ex))
            {
                throw WasapiEndpointOpener.CreateAccessDeniedException(PrivacySettingsUri, ex);
            }

            ThrowIfStartAborted(session, startToken);

            session.StartTimestamp = _timeProvider.GetTimestamp();
            session.SpeechDetector.Reset();
            using (_stateLock.EnterScope())
            {
                if (_disposed || !ReferenceEquals(_activeSession, session) || session.StopMode != WasapiCaptureSession.StopModeRunning)
                {
                    throw new OperationCanceledException(startToken);
                }

                _isRecording = true;
            }

            IAudioCaptureClientSession ownedCaptureClient = captureClient;
            captureClient = null;
            return (endpoint, audioClient, ownedCaptureClient);
        }
        catch
        {
            WasapiEndpointOpener.SafeDispose(captureClient);
            WasapiEndpointOpener.SafeDispose(audioClient);
            WasapiEndpointOpener.SafeDispose(endpoint);
            throw;
        }
    }

    private (bool PendingTimeout, bool PendingInterrupted) RunCaptureLoop(
        WasapiCaptureSession session,
        IAudioCaptureClientSession captureClient)
    {
        WaitHandle[] waitHandles = [session.WakeEvent.WaitHandle, session.SampleReadyEvent];
        while (session.StopMode == WasapiCaptureSession.StopModeRunning)
        {
            bool processedPacket;
            try
            {
                processedPacket = DrainAllPendingPackets(session, captureClient, WasapiCaptureSession.StopModeRunning);
            }
            catch (Exception ex) when (WasapiHResults.IsDeviceLostMidStream(ex))
            {
                bool interrupted = TryEndActiveSession(
                    session,
                    WasapiCaptureSession.StopModeInterrupted,
                    requireRecordingAndActive: false);
                return (PendingTimeout: false, PendingInterrupted: interrupted);
            }

            if (session.StopMode != WasapiCaptureSession.StopModeRunning)
            {
                break;
            }

            if (!processedPacket && TryTriggerWatchdogSilenceTimeout(session))
            {
                return (PendingTimeout: true, PendingInterrupted: false);
            }

            if (WaitHandle.WaitAny(waitHandles, EventWaitTimeoutMs) == 0)
            {
                break;
            }
        }

        return (PendingTimeout: false, PendingInterrupted: false);
    }

    private bool DrainAllPendingPackets(
        WasapiCaptureSession session,
        IAudioCaptureClientSession captureClient,
        int requiredStopMode)
    {
        bool processedAny = false;
        while (session.StopMode == requiredStopMode && captureClient.GetNextPacketSize() > 0)
        {
            if (!captureClient.ReadNextPacket((payload, frameCount, isSilent) =>
                    _processor.ProcessCapturedPacket(session, payload, frameCount, isSilent, HandleFrameOutcome)))
            {
                break;
            }

            processedAny = true;
        }

        return processedAny;
    }

    private bool TryTriggerWatchdogSilenceTimeout(WasapiCaptureSession session)
    {
        double wallElapsed = _timeProvider.GetElapsedTime(session.StartTimestamp).TotalSeconds;
        if (wallElapsed < AudioDefaults.SilenceTimeoutSeconds || session.SpeechDetector.HasDetectedSpeech)
        {
            return false;
        }

        SpeechFrameOutcome timeoutOutcome = session.SpeechDetector.ProcessFrame(
            wallElapsed,
            AudioDefaults.MinPowerDbfs,
            AudioDefaults.MinPowerDbfs);
        _processor.EmitCalibrationLogIfEnabled(session, timeoutOutcome, AudioDefaults.MinPowerDbfs, AudioDefaults.MinPowerDbfs);
        return timeoutOutcome.SilenceTimedOut
            && TryEndActiveSession(session, WasapiCaptureSession.StopModeSilenceTimeout, requireRecordingAndActive: false, timeoutOutcome);
    }

    private AudioCaptureResult? CompleteStopCapture(
        WasapiCaptureSession session,
        IAudioClientSession audioClient,
        IAudioCaptureClientSession captureClient)
    {
        TryStopClient(audioClient);
        try
        {
            DrainAllPendingPackets(session, captureClient, WasapiCaptureSession.StopModeStopRequested);
        }
        catch (Exception ex) when (WasapiHResults.IsDeviceLostMidStream(ex))
        {
        }

        if (session.StopMode != WasapiCaptureSession.StopModeStopRequested)
        {
            return null;
        }

        return _processor.FinalizeStopAudioResult(
            session,
            (duration, hasSpeech) =>
            {
                using (_stateLock.EnterScope())
                {
                    _hasDetectedSpeech = hasSpeech;
                    _recordingDurationSeconds = duration;
                }
            });
    }

    private void CleanupAndNotifySession(
        WasapiCaptureSession session,
        IDisposable? mmcssScope,
        IAudioEndpointEnumerator? enumerator,
        IDisposable? notificationRegistration,
        IAudioEndpoint? endpoint,
        IAudioClientSession? audioClient,
        IAudioCaptureClientSession? captureClient,
        AudioCaptureResult? captureResult,
        Exception? startupError,
        bool pendingTimeoutEvent,
        bool pendingInterruptedEvent)
    {
        session.SilenceWatchdogTimer?.Dispose();
        session.SilenceWatchdogTimer = null;

        bool raiseTimeout = (pendingTimeoutEvent || session.PendingSilenceTimeoutEvent) && session.TryMarkTerminalEventRaised();
        bool raiseInterrupted = pendingInterruptedEvent && session.TryMarkTerminalEventRaised();

        using (_stateLock.EnterScope())
        {
            if (ReferenceEquals(_activeSession, session))
            {
                _activeSession = null;
            }

            _isRecording = false;
            _waveformBuffer.Reset();
        }

        WasapiEndpointOpener.SafeDispose(captureClient);
        WasapiEndpointOpener.SafeDispose(audioClient);
        WasapiEndpointOpener.SafeDispose(endpoint);
        WasapiEndpointOpener.SafeDispose(notificationRegistration);
        WasapiEndpointOpener.SafeDispose(enumerator);
        mmcssScope?.Dispose();
        session.DisposeResources();

        if (startupError is not null)
        {
            if (startupError is OperationCanceledException oce)
            {
                session.StartupTcs.TrySetCanceled(oce.CancellationToken);
            }
            else
            {
                session.StartupTcs.TrySetException(startupError);
            }

            session.CompletionTcs.TrySetResult(null);
        }
        else
        {
            session.CompletionTcs.TrySetResult(captureResult);
        }

        if (raiseTimeout)
        {
            SilenceTimedOut?.Invoke(this, EventArgs.Empty);
        }

        if (raiseInterrupted)
        {
            Interrupted?.Invoke(this, EventArgs.Empty);
        }
    }

    private void HandleFrameOutcome(WasapiCaptureSession session, SpeechFrameOutcome outcome)
    {
        if (outcome.SilenceTimedOut)
        {
            if (TryEndActiveSession(session, WasapiCaptureSession.StopModeSilenceTimeout, requireRecordingAndActive: false, outcome))
            {
                session.PendingSilenceTimeoutEvent = true;
            }

            return;
        }

        IReadOnlyList<double>? levelsSnapshot = null;
        using (_stateLock.EnterScope())
        {
            if (!ReferenceEquals(_activeSession, session) || session.StopMode != WasapiCaptureSession.StopModeRunning)
            {
                return;
            }

            _hasDetectedSpeech = outcome.HasDetectedSpeech;
            _recordingDurationSeconds = outcome.DurationSeconds;
            if (outcome.ShouldUpdateLevels)
            {
                levelsSnapshot = _waveformBuffer.PushLevel(outcome.MeterLevel);
            }
        }

        if (levelsSnapshot is not null)
        {
            LevelsChanged?.Invoke(this, levelsSnapshot);
        }
    }

    private bool TryEndActiveSession(
        WasapiCaptureSession session,
        int targetMode,
        bool requireRecordingAndActive,
        SpeechFrameOutcome? timeoutOutcome = null)
    {
        using (_stateLock.EnterScope())
        {
            if (requireRecordingAndActive && (_disposed || !_isRecording || !ReferenceEquals(_activeSession, session)))
            {
                return false;
            }

            if (!session.TryTransitionFromRunning(targetMode))
            {
                return false;
            }

            if (ReferenceEquals(_activeSession, session))
            {
                _activeSession = null;
            }

            _isRecording = false;
            if (timeoutOutcome is { } outcome)
            {
                _hasDetectedSpeech = outcome.HasDetectedSpeech;
                _recordingDurationSeconds = outcome.DurationSeconds;
            }

            _waveformBuffer.Reset();
        }

        session.SignalWakeEvent();
        return true;
    }

    private void HandleNotificationInterruption(WasapiCaptureSession session)
    {
        if (!TryEndActiveSession(session, WasapiCaptureSession.StopModeInterrupted, requireRecordingAndActive: true))
        {
            return;
        }

        if (session.TryMarkTerminalEventRaised())
        {
            Interrupted?.Invoke(this, EventArgs.Empty);
        }
    }

    private void SetPermissionState(MicrophonePermissionState state)
    {
        using (_stateLock.EnterScope())
        {
            _permissionState = state;
        }
    }

    private bool IsCalibrationLoggingEnabled()
    {
        string? raw = _environmentVariableReader(VadCalibrationEnvironmentVariable)?.Trim();
        return string.Equals(raw, "1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase)
            || string.Equals(raw, "yes", StringComparison.OrdinalIgnoreCase);
    }

    private static void ThrowIfStartAborted(WasapiCaptureSession session, CancellationToken startToken)
    {
        if (startToken.IsCancellationRequested || session.StopMode != WasapiCaptureSession.StopModeRunning)
        {
            throw new OperationCanceledException(startToken);
        }
    }

    private static void TryStopClient(IAudioClientSession? audioClient)
    {
        if (audioClient is null)
        {
            return;
        }

        try
        {
            audioClient.Stop();
        }
        catch (Exception ex) when (WasapiHResults.IsDeviceLostMidStream(ex))
        {
        }
    }
}
