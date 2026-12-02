namespace Svaram.Audio;

/// <summary>Tracks live frame-level voice activity, chime transient suppression, and 4.0s silence timeout.</summary>
// macOS: AudioCaptureService.sampleWaveform
public sealed class SpeechDetector
{
    private readonly TimeProvider _timeProvider;
    private readonly double _chimeTransientWindowSeconds;
    private readonly float _averagePowerThresholdDbfs;
    private readonly float _peakPowerThresholdDbfs;
    private readonly int _requiredConsecutiveFrames;
    private readonly double _silenceTimeoutSeconds;

    private long _startTimestamp;

    /// <summary>Initializes a speech detector state machine with macOS-parity VAD and timeout thresholds.</summary>
    public SpeechDetector(
        TimeProvider? timeProvider = null,
        double chimeTransientWindowSeconds = AudioDefaults.ChimeTransientWindowSeconds,
        float averagePowerThresholdDbfs = AudioDefaults.VadAveragePowerThresholdDbfs,
        float peakPowerThresholdDbfs = AudioDefaults.VadPeakPowerThresholdDbfs,
        int requiredConsecutiveFrames = AudioDefaults.VadRequiredConsecutiveFrames,
        double silenceTimeoutSeconds = AudioDefaults.SilenceTimeoutSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(chimeTransientWindowSeconds);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requiredConsecutiveFrames);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(silenceTimeoutSeconds);

        _timeProvider = timeProvider ?? TimeProvider.System;
        _chimeTransientWindowSeconds = chimeTransientWindowSeconds;
        _averagePowerThresholdDbfs = averagePowerThresholdDbfs;
        _peakPowerThresholdDbfs = peakPowerThresholdDbfs;
        _requiredConsecutiveFrames = requiredConsecutiveFrames;
        _silenceTimeoutSeconds = silenceTimeoutSeconds;

        Reset();
    }

    /// <summary>Gets whether at least the required consecutive voiced frames have been observed since reset.</summary>
    public bool HasDetectedSpeech { get; private set; }

    /// <summary>Gets the current streak of consecutive voiced frames after the chime transient window.</summary>
    public int ConsecutiveSpeechFrames { get; private set; }

    /// <summary>Gets the count of voiced frames counted after speech detection became active.</summary>
    public int TotalSpeechFrames { get; private set; }

    /// <summary>Gets the maximum average frame power in dBFS observed in the current session.</summary>
    public float MaxAveragePower { get; private set; } = AudioDefaults.MinPowerDbfs;

    /// <summary>Gets the maximum peak frame power in dBFS observed in the current session.</summary>
    public float MaxPeakPower { get; private set; } = AudioDefaults.MinPowerDbfs;

    /// <summary>Gets whether the session reached the silence timeout without detecting speech.</summary>
    public bool SilenceTimedOut { get; private set; }

    /// <summary>Gets the latest monotonic elapsed recording duration in seconds.</summary>
    public double LastDurationSeconds { get; private set; }

    /// <summary>Resets all speech detection state and anchors the clock start timestamp for a new session.</summary>
    public void Reset()
    {
        _startTimestamp = _timeProvider.GetTimestamp();
        HasDetectedSpeech = false;
        ConsecutiveSpeechFrames = 0;
        TotalSpeechFrames = 0;
        MaxAveragePower = AudioDefaults.MinPowerDbfs;
        MaxPeakPower = AudioDefaults.MinPowerDbfs;
        SilenceTimedOut = false;
        LastDurationSeconds = 0.0;
    }

    /// <summary>Evaluates one frame's power levels using elapsed time measured from the injected <see cref="TimeProvider"/>.</summary>
    public SpeechFrameOutcome ProcessFrame(float averagePowerDbfs, float peakPowerDbfs)
    {
        double elapsedSeconds = _timeProvider.GetElapsedTime(_startTimestamp).TotalSeconds;
        return ProcessFrame(elapsedSeconds, averagePowerDbfs, peakPowerDbfs);
    }

    /// <summary>Evaluates one signed 16-bit PCM frame at the specified elapsed recording duration in seconds.</summary>
    public SpeechFrameOutcome ProcessFrame(double elapsedSeconds, ReadOnlySpan<short> pcm16Samples)
    {
        (float avg, float peak) = MeterMath.MeasureFrameDbfs(pcm16Samples);
        return ProcessFrame(elapsedSeconds, avg, peak);
    }

    /// <summary>Evaluates one normalized floating-point PCM frame at the specified elapsed recording duration in seconds.</summary>
    public SpeechFrameOutcome ProcessFrame(double elapsedSeconds, ReadOnlySpan<float> floatSamples)
    {
        (float avg, float peak) = MeterMath.MeasureFrameDbfs(floatSamples);
        return ProcessFrame(elapsedSeconds, avg, peak);
    }

    /// <summary>Evaluates one meter frame's average and peak dBFS values at the specified elapsed recording duration.</summary>
    public SpeechFrameOutcome ProcessFrame(double elapsedSeconds, float averagePowerDbfs, float peakPowerDbfs)
    {
        double sanitizedElapsed = double.IsFinite(elapsedSeconds) && elapsedSeconds > 0.0 ? elapsedSeconds : 0.0;
        double effectiveDuration = Math.Max(LastDurationSeconds, sanitizedElapsed);
        LastDurationSeconds = effectiveDuration;

        if (SilenceTimedOut)
        {
            return new SpeechFrameOutcome(
                IsVoicedFrame: false,
                HasDetectedSpeech,
                SilenceTimedOut: true,
                ShouldUpdateLevels: false,
                MeterLevel: AudioDefaults.MeterCurveFloor,
                DurationSeconds: effectiveDuration,
                ConsecutiveSpeechFrames,
                TotalSpeechFrames,
                MaxAveragePower,
                MaxPeakPower);
        }

        if (float.IsFinite(averagePowerDbfs) && averagePowerDbfs > MaxAveragePower)
        {
            MaxAveragePower = averagePowerDbfs;
        }

        if (float.IsFinite(peakPowerDbfs) && peakPowerDbfs > MaxPeakPower)
        {
            MaxPeakPower = peakPowerDbfs;
        }

        bool pastChimeTransient = effectiveDuration >= _chimeTransientWindowSeconds;
        bool isVoiced = pastChimeTransient
            && ((float.IsFinite(averagePowerDbfs) && averagePowerDbfs > _averagePowerThresholdDbfs)
                || (float.IsFinite(peakPowerDbfs) && peakPowerDbfs > _peakPowerThresholdDbfs));

        if (isVoiced)
        {
            ConsecutiveSpeechFrames++;
            if (ConsecutiveSpeechFrames >= _requiredConsecutiveFrames)
            {
                HasDetectedSpeech = true;
                TotalSpeechFrames++;
            }
        }
        else
        {
            ConsecutiveSpeechFrames = 0;
        }

        if (effectiveDuration >= _silenceTimeoutSeconds && !HasDetectedSpeech)
        {
            SilenceTimedOut = true;
            return new SpeechFrameOutcome(
                IsVoicedFrame: isVoiced,
                HasDetectedSpeech: false,
                SilenceTimedOut: true,
                ShouldUpdateLevels: false,
                MeterLevel: AudioDefaults.MeterCurveFloor,
                DurationSeconds: effectiveDuration,
                ConsecutiveSpeechFrames,
                TotalSpeechFrames,
                MaxAveragePower,
                MaxPeakPower);
        }

        double meterLevel = MeterMath.CurveLevel(float.IsFinite(averagePowerDbfs) ? averagePowerDbfs : AudioDefaults.MinPowerDbfs);
        return new SpeechFrameOutcome(
            IsVoicedFrame: isVoiced,
            HasDetectedSpeech,
            SilenceTimedOut: false,
            ShouldUpdateLevels: true,
            MeterLevel: meterLevel,
            DurationSeconds: effectiveDuration,
            ConsecutiveSpeechFrames,
            TotalSpeechFrames,
            MaxAveragePower,
            MaxPeakPower);
    }
}
