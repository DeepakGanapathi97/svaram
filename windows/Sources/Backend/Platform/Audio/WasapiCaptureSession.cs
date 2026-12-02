using Svaram.Audio;

namespace Svaram.Platform;

internal sealed class WasapiCaptureSession(TimeProvider timeProvider, bool calibrationEnabled)
{
    public const int StopModeRunning = 0;
    public const int StopModeStopRequested = 1;
    public const int StopModeCancelRequested = 2;
    public const int StopModeInterrupted = 3;
    public const int StopModeSilenceTimeout = 4;

    private int _stopMode = StopModeRunning;
    private int _stopClaimed;
    private int _terminalEventRaised;

    public SpeechDetector SpeechDetector { get; } = new(timeProvider);
    public bool CalibrationEnabled { get; } = calibrationEnabled;
    public EventWaitHandle SampleReadyEvent { get; } = new(false, EventResetMode.AutoReset);
    public ManualResetEventSlim WakeEvent { get; } = new(false);
    public MemoryStream PcmStream { get; } = new(capacity: AudioDefaults.TargetBytesPerSecond * 4);
    public short[] MeterFrameBuffer { get; } = new short[WasapiCapture.MeterFrameSamples];
    public short[] DrainScratch { get; } = new short[4096];
    public TaskCompletionSource StartupTcs { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource<AudioCaptureResult?> CompletionTcs { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public AudioMixFormat MixFormat { get; set; }
    public AudioResampler? Resampler { get; set; }
    public Thread? CaptureThread { get; set; }
    public ITimer? SilenceWatchdogTimer { get; set; }
    public long StartTimestamp { get; set; }
    public int MeterFrameCount { get; set; }
    public long StreamSampleCount { get; set; }
    public bool PendingSilenceTimeoutEvent { get; set; }
    public string? ActiveEndpointId { get; set; }
    public AudioEndpointRole ActiveRole { get; set; }

    public int StopMode => Volatile.Read(ref _stopMode);

    public bool TryClaimStop() => Interlocked.CompareExchange(ref _stopClaimed, 1, 0) == 0;

    public bool TryTransitionFromRunning(int targetMode) =>
        Interlocked.CompareExchange(ref _stopMode, targetMode, StopModeRunning) == StopModeRunning;

    public bool TryMarkTerminalEventRaised() =>
        Interlocked.CompareExchange(ref _terminalEventRaised, 1, 0) == 0;

    public void RequestStop()
    {
        Interlocked.CompareExchange(ref _stopMode, StopModeStopRequested, StopModeRunning);
        SignalWakeEvent();
    }

    public void RequestCancel()
    {
        while (true)
        {
            int current = Volatile.Read(ref _stopMode);
            if (current is StopModeCancelRequested or StopModeInterrupted or StopModeSilenceTimeout)
            {
                break;
            }

            if (Interlocked.CompareExchange(ref _stopMode, StopModeCancelRequested, current) == current)
            {
                break;
            }
        }

        SignalWakeEvent();
    }

    public void SignalSampleReady()
    {
        if (Volatile.Read(ref _stopMode) != StopModeRunning)
        {
            return;
        }

        try
        {
            SampleReadyEvent.Set();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public void SignalWakeEvent()
    {
        try
        {
            WakeEvent.Set();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public void DisposeResources()
    {
        SampleReadyEvent.Dispose();
        WakeEvent.Dispose();
        PcmStream.Dispose();
    }
}
