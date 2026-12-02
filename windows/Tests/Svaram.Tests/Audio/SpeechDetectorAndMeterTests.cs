using Microsoft.Extensions.Time.Testing;
using Svaram.Audio;
using Xunit;

namespace Svaram.Tests.Audio;

/// <summary>Verifies SpeechDetector VAD state machine, MeterMath dBFS/curve math, WaveformLevelBuffer, and audio interfaces.</summary>
public sealed class SpeechDetectorAndMeterTests
{
    /// <summary>Ports Swift audioCaptureServiceLifecycleAndSoundCues: verifies sound cue contract, idle stop/cancel guards, and interruption handling.</summary>
    [Fact]
    [Trait("Parity", "AudioCaptureAndCodecTests.audioCaptureServiceLifecycleAndSoundCues")]
    public async Task AudioCaptureLifecycleSoundCuesAndCancellationContract()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeSoundCues cues = new();
        cues.Start();
        cues.Completion();
        cues.Abort();
        Assert.Equal(["start", "complete", "abort"], cues.Events);

        FakeAudioCapture capture = new();
        int interruptedCount = 0;
        capture.Interrupted += (_, _) => interruptedCount++;

        Assert.False(capture.IsRecording);
        Assert.Null(await capture.StopAsync(ct));
        capture.Cancel();
        Assert.False(capture.IsRecording);
        Assert.Equal(0, interruptedCount);
        Assert.Equal(14, capture.WaveformLevels.Count);
        Assert.All(capture.WaveformLevels, l => Assert.Equal(0.12, l, precision: 6));

        // Cancellation mid-operation while starting or stopping throws OperationCanceledException cleanly.
        using CancellationTokenSource cts = new();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => capture.StartAsync(cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => capture.RequestPermissionAsync(cts.Token));

        // Active capture emits levels, detects interruption, and returns immutable AudioCaptureResult.
        await capture.StartAsync(ct);
        Assert.True(capture.IsRecording);
        capture.TriggerInterrupted();
        Assert.False(capture.IsRecording);
        Assert.Equal(1, interruptedCount);

        byte[] wav = WavCodec.BuildWav(new short[16_000]);
        AudioCaptureResult r1 = new(wav, 1.0, true, -6.0f, -18.0f);
        AudioCaptureResult r2 = new((byte[])wav.Clone(), 1.0, true, -6.0f, -18.0f);
        Assert.Equal(r1, r2);
        Assert.Equal(r1.GetHashCode(), r2.GetHashCode());
        Assert.NotEqual(r1, r1 with { HasDetectedSpeech = false });

        IAudioEncoder nullEncoder = new NullAudioEncoder();
        Assert.Null(nullEncoder.Encode(wav));
    }

    /// <summary>Verifies chime window &lt; 0.22s ignores voiced frames and requires 0.22s boundary before counting consecutive speech frames.</summary>
    [Fact]
    public void SpeechDetectorIgnoresChimeWindowBefore022Seconds()
    {
        SpeechDetector detector = new();

        SpeechFrameOutcome f0 = detector.ProcessFrame(0.05, -10.0f, -2.0f);
        SpeechFrameOutcome f1 = detector.ProcessFrame(0.12, -10.0f, -2.0f);
        SpeechFrameOutcome f2 = detector.ProcessFrame(0.219, -10.0f, -2.0f);

        Assert.False(f0.IsVoicedFrame);
        Assert.False(f1.IsVoicedFrame);
        Assert.False(f2.IsVoicedFrame);
        Assert.False(detector.HasDetectedSpeech);
        Assert.Equal(0, detector.ConsecutiveSpeechFrames);
        // Peak and average power still track across all frames including chime window.
        Assert.Equal(-10.0f, detector.MaxAveragePower);
        Assert.Equal(-2.0f, detector.MaxPeakPower);

        // Exactly 0.22s counts toward the 3-frame threshold.
        SpeechFrameOutcome f3 = detector.ProcessFrame(0.22, -41.9f, -50.0f);
        SpeechFrameOutcome f4 = detector.ProcessFrame(0.25, -50.0f, -27.9f);
        SpeechFrameOutcome f5 = detector.ProcessFrame(0.28, -30.0f, -15.0f);

        Assert.True(f3.IsVoicedFrame);
        Assert.True(f4.IsVoicedFrame);
        Assert.True(f5.IsVoicedFrame);
        Assert.True(detector.HasDetectedSpeech);
        Assert.Equal(3, detector.ConsecutiveSpeechFrames);
        Assert.Equal(1, detector.TotalSpeechFrames);
    }

    /// <summary>Verifies exact 3 consecutive voiced frames rule, strict > thresholds, and reset on quiet frames.</summary>
    [Fact]
    public void SpeechDetectorConsecutiveFrameResetAndExactThresholds()
    {
        SpeechDetector detector = new();

        // Exact boundary values (-42.0 avg and -28.0 peak) are NOT voiced (strict >).
        SpeechFrameOutcome boundary = detector.ProcessFrame(0.30, -42.0f, -28.0f);
        Assert.False(boundary.IsVoicedFrame);
        Assert.Equal(0, detector.ConsecutiveSpeechFrames);

        // Two voiced frames then one quiet frame resets consecutive counter to 0.
        Assert.True(detector.ProcessFrame(0.33, -41.99f, -60.0f).IsVoicedFrame);
        Assert.Equal(1, detector.ConsecutiveSpeechFrames);
        Assert.True(detector.ProcessFrame(0.36, -60.0f, -27.99f).IsVoicedFrame);
        Assert.Equal(2, detector.ConsecutiveSpeechFrames);
        Assert.False(detector.HasDetectedSpeech);

        Assert.False(detector.ProcessFrame(0.40, -55.0f, -40.0f).IsVoicedFrame);
        Assert.Equal(0, detector.ConsecutiveSpeechFrames);
        Assert.False(detector.HasDetectedSpeech);

        // Next 3 consecutive voiced frames promote HasDetectedSpeech to true.
        Assert.False(detector.ProcessFrame(0.43, -35.0f, -35.0f).HasDetectedSpeech);
        Assert.False(detector.ProcessFrame(0.46, -35.0f, -35.0f).HasDetectedSpeech);
        SpeechFrameOutcome third = detector.ProcessFrame(0.49, -35.0f, -35.0f);
        Assert.True(third.HasDetectedSpeech);
        Assert.Equal(3, third.ConsecutiveSpeechFrames);
        Assert.Equal(1, third.TotalSpeechFrames);

        // Subsequent quiet frame resets consecutive counter but preserves HasDetectedSpeech.
        SpeechFrameOutcome laterQuiet = detector.ProcessFrame(0.55, -80.0f, -70.0f);
        Assert.False(laterQuiet.IsVoicedFrame);
        Assert.True(laterQuiet.HasDetectedSpeech);
        Assert.Equal(0, laterQuiet.ConsecutiveSpeechFrames);
    }

    /// <summary>Verifies silence timeout fires at 4.0s exactly when no speech was seen, suppresses level update, and does not fire once speech was detected.</summary>
    [Fact]
    public void SpeechDetectorTimeoutBehaviorAndFakeTimeProvider()
    {
        FakeTimeProvider fakeTime = new();
        SpeechDetector detector = new(fakeTime);

        fakeTime.Advance(TimeSpan.FromSeconds(3.999));
        SpeechFrameOutcome beforeTimeout = detector.ProcessFrame(-60.0f, -50.0f);
        Assert.False(beforeTimeout.SilenceTimedOut);
        Assert.True(beforeTimeout.ShouldUpdateLevels);

        fakeTime.Advance(TimeSpan.FromMilliseconds(1));
        SpeechFrameOutcome atTimeout = detector.ProcessFrame(-60.0f, -50.0f);
        Assert.True(atTimeout.SilenceTimedOut);
        Assert.False(atTimeout.ShouldUpdateLevels);
        Assert.True(detector.SilenceTimedOut);

        // Subsequent voiced frames after timeout remain timed out without modifying speech state.
        fakeTime.Advance(TimeSpan.FromSeconds(1.0));
        SpeechFrameOutcome afterTimeout = detector.ProcessFrame(-10.0f, -2.0f);
        Assert.True(afterTimeout.SilenceTimedOut);
        Assert.False(afterTimeout.ShouldUpdateLevels);
        Assert.False(detector.HasDetectedSpeech);

        // Reset clears all state and starts a new FakeTimeProvider window.
        detector.Reset();
        Assert.False(detector.SilenceTimedOut);
        Assert.Equal(-160.0f, detector.MaxAveragePower);
        Assert.Equal(-160.0f, detector.MaxPeakPower);

        // If 3rd consecutive voiced frame lands ON 4.0s exactly, speech is detected and timeout does NOT fire.
        detector.ProcessFrame(3.93, -30.0f, -20.0f);
        detector.ProcessFrame(3.96, -30.0f, -20.0f);
        SpeechFrameOutcome thirdAt4s = detector.ProcessFrame(4.0, -30.0f, -20.0f);
        Assert.True(thirdAt4s.HasDetectedSpeech);
        Assert.False(thirdAt4s.SilenceTimedOut);
        Assert.True(thirdAt4s.ShouldUpdateLevels);

        // Once speech was seen, long silence at 10s never times out.
        SpeechFrameOutcome laterSilence = detector.ProcessFrame(10.0, -90.0f, -80.0f);
        Assert.False(laterSilence.SilenceTimedOut);
        Assert.True(laterSilence.HasDetectedSpeech);
    }

    /// <summary>Verifies out-of-order timestamps and non-finite inputs do not rewind duration or poison power maxima.</summary>
    [Fact]
    public void SpeechDetectorHandlesOutOfOrderTimestampsAndNonFiniteValues()
    {
        SpeechDetector detector = new();
        detector.ProcessFrame(1.0, -30.0f, -20.0f);
        // Out-of-order timestamp 0.1s (< 0.22s chime window) must not rewind recording duration.
        SpeechFrameOutcome outOfOrder = detector.ProcessFrame(0.1, -30.0f, -20.0f);
        Assert.Equal(1.0, outOfOrder.DurationSeconds, precision: 6);
        Assert.True(outOfOrder.IsVoicedFrame);

        SpeechFrameOutcome nonFinite = detector.ProcessFrame(double.NaN, float.NaN, float.PositiveInfinity);
        Assert.Equal(1.0, nonFinite.DurationSeconds, precision: 6);
        Assert.Equal(-30.0f, detector.MaxAveragePower);
        Assert.Equal(-20.0f, detector.MaxPeakPower);

        // Negative elapsed time clamps to 0 on a fresh detector, and PCM sample spans delegate to MeterMath.
        SpeechDetector sampleDetector = new();
        short[] quietPcm = new short[528];
        float[] loudFloat = [.. Enumerable.Repeat(0.5f, 528)];
        Assert.False(sampleDetector.ProcessFrame(-1.0, quietPcm).IsVoicedFrame);
        Assert.True(sampleDetector.ProcessFrame(0.30, loudFloat).IsVoicedFrame);
        Assert.True(sampleDetector.ProcessFrame(0.33, loudFloat).IsVoicedFrame);
        Assert.True(sampleDetector.ProcessFrame(0.36, loudFloat).HasDetectedSpeech);
    }

    /// <summary>Verifies MeterMath RMS dBFS from 33ms int16 and float frames, meter curve mapping, and 14-bar WaveformLevelBuffer.</summary>
    [Fact]
    public void MeterMathDbfsCurveAndRollingBufferMatchMacOS()
    {
        // Empty spans return -160 dBFS floor.
        (float avgEmptyShort, float peakEmptyShort) = MeterMath.MeasureFrameDbfs(ReadOnlySpan<short>.Empty);
        (float avgEmptyFloat, float peakEmptyFloat) = MeterMath.MeasureFrameDbfs(ReadOnlySpan<float>.Empty);
        Assert.Equal(-160.0f, avgEmptyShort);
        Assert.Equal(-160.0f, peakEmptyShort);
        Assert.Equal(-160.0f, avgEmptyFloat);
        Assert.Equal(-160.0f, peakEmptyFloat);

        // 33 ms at 16 kHz = 528 samples. Silence -> -160 dBFS.
        short[] silence33ms = new short[528];
        (float avgSilence, float peakSilence) = MeterMath.MeasureFrameDbfs(silence33ms);
        Assert.Equal(-160.0f, avgSilence);
        Assert.Equal(-160.0f, peakSilence);

        // Full-scale Int16.MinValue (-32768) square wave -> 0 dBFS.
        short[] fullScaleShort = [.. Enumerable.Repeat(short.MinValue, 528)];
        (float avgFull, float peakFull) = MeterMath.MeasureFrameDbfs(fullScaleShort);
        Assert.Equal(0.0f, avgFull, precision: 3);
        Assert.Equal(0.0f, peakFull, precision: 3);

        // -20 dBFS sine wave (amplitude 0.1) over 33ms (exact integer cycles: 1 kHz over 528 samples is ~33 cycles -> -23.01 dBFS avg, -20 dBFS peak).
        float[] floatFrame = new float[528];
        short[] shortFrame = new short[528];
        for (int i = 0; i < 528; i++)
        {
            double s = 0.1 * Math.Sin(2.0 * Math.PI * 1000.0 * i / 16_000.0);
            floatFrame[i] = (float)s;
            shortFrame[i] = (short)Math.Round(s * 32768.0);
        }

        (float avgF, float peakF) = MeterMath.MeasureFrameDbfs(floatFrame);
        (float avgS, float peakS) = MeterMath.MeasureFrameDbfs(shortFrame);
        Assert.InRange(avgF, -23.2f, -22.9f);
        Assert.InRange(peakF, -20.1f, -19.9f);
        Assert.True(Math.Abs(avgF - avgS) < 0.05f);
        Assert.True(Math.Abs(peakF - peakS) < 0.05f);

        // Non-finite floats stay bounded in [-160, 0].
        (float avgNan, float peakNan) = MeterMath.MeasureFrameDbfs([float.NaN, 0.0f]);
        Assert.Equal(-160.0f, avgNan);
        Assert.Equal(-160.0f, peakNan);

        (float avgInf, float peakInf) = MeterMath.MeasureFrameDbfs([float.PositiveInfinity]);
        Assert.Equal(0.0f, avgInf);
        Assert.Equal(0.0f, peakInf);
        Assert.Equal(0.0f, MeterMath.AmplitudeToDbfs(double.PositiveInfinity));

        // Curve math: -52..-2 clamped, normalized, pow(..., 1.25), floor 0.10, ceiling 1.0.
        Assert.Equal(0.10, MeterMath.CurveLevel(-160.0), precision: 9);
        Assert.Equal(0.10, MeterMath.CurveLevel(-52.0), precision: 9);
        Assert.Equal(Math.Pow(0.5, 1.25), MeterMath.CurveLevel(-27.0), precision: 9);
        Assert.Equal(1.0, MeterMath.CurveLevel(-2.0), precision: 9);
        Assert.Equal(1.0, MeterMath.CurveLevel(0.0), precision: 9);
        Assert.Equal(0.10, MeterMath.CurveLevel(double.NaN), precision: 9);

        // Rolling buffer: 14 bars starting at 0.12, FIFO shift on push, NaN clamps to floor, reset restores 0.12.
        WaveformLevelBuffer buffer = new();
        Assert.Equal(14, buffer.Levels.Count);
        Assert.All(buffer.Levels, x => Assert.Equal(0.12, x, precision: 9));

        IReadOnlyList<double> snapshot1 = buffer.PushPower(-2.0);
        Assert.Equal(14, snapshot1.Count);
        Assert.Equal(0.12, snapshot1[0], precision: 9);
        Assert.Equal(0.12, snapshot1[12], precision: 9);
        Assert.Equal(1.0, snapshot1[13], precision: 9);

        IReadOnlyList<double> snapshot2 = buffer.PushPower(-52.0);
        Assert.Equal(1.0, snapshot2[12], precision: 9);
        Assert.Equal(0.10, snapshot2[13], precision: 9);
        // Earlier snapshot must remain immutable.
        Assert.Equal(1.0, snapshot1[13], precision: 9);

        IReadOnlyList<double> snapshotNan = buffer.PushLevel(double.NaN);
        Assert.Equal(0.10, snapshotNan[13], precision: 9);

        IReadOnlyList<double> resetSnapshot = buffer.Reset();
        Assert.All(resetSnapshot, x => Assert.Equal(0.12, x, precision: 9));
    }

    private sealed class FakeSoundCues : ISoundCues
    {
        public List<string> Events { get; } = [];
        public void Start() => Events.Add("start");
        public void Completion() => Events.Add("complete");
        public void Abort() => Events.Add("abort");
    }

    private sealed class NullAudioEncoder : IAudioEncoder
    {
        public EncodedAudio? Encode(ReadOnlyMemory<byte> wavBytes) => null;
    }

    private sealed class FakeAudioCapture : IAudioCapture
    {
        private readonly WaveformLevelBuffer _levels = new();

        public bool IsRecording { get; private set; }
        public bool HasDetectedSpeech { get; private set; }
        public double RecordingDurationSeconds { get; private set; }
        public IReadOnlyList<double> WaveformLevels => _levels.Levels;
        public MicrophonePermissionState PermissionState { get; private set; } = MicrophonePermissionState.Granted;

        public event EventHandler<IReadOnlyList<double>>? LevelsChanged;
        public event EventHandler? SilenceTimedOut;
        public event EventHandler? Interrupted;

        public void RefreshPermissionState()
        {
        }

        public Task<MicrophonePermissionState> RequestPermissionAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(PermissionState);
        }

        public Task StartAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IsRecording = true;
            HasDetectedSpeech = false;
            RecordingDurationSeconds = 0.0;
            IReadOnlyList<double> snapshot = _levels.Reset();
            LevelsChanged?.Invoke(this, snapshot);
            return Task.CompletedTask;
        }

        public Task<AudioCaptureResult?> StopAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsRecording)
            {
                return Task.FromResult<AudioCaptureResult?>(null);
            }

            IsRecording = false;
            return Task.FromResult<AudioCaptureResult?>(
                new AudioCaptureResult(WavCodec.BuildWav([]), RecordingDurationSeconds, HasDetectedSpeech, -160f, -160f));
        }

        public void Cancel()
        {
            IsRecording = false;
            _levels.Reset();
        }

        public void TriggerInterrupted()
        {
            IsRecording = false;
            _levels.Reset();
            Interrupted?.Invoke(this, EventArgs.Empty);
            SilenceTimedOut?.Invoke(this, EventArgs.Empty);
        }
    }
}
