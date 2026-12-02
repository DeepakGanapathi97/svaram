using System.Diagnostics;
using System.Runtime.InteropServices;
using Svaram.Audio;

namespace Svaram.Platform;

internal sealed class WasapiCaptureProcessor(
    TimeProvider timeProvider,
    Action<WasapiCalibrationLogEvent>? calibrationLogSink)
{
    public void ProcessCapturedPacket(
        WasapiCaptureSession session,
        ReadOnlySpan<byte> payload,
        int frameCount,
        bool isSilent,
        Action<WasapiCaptureSession, SpeechFrameOutcome> onOutcome)
    {
        if (frameCount <= 0
            || session.Resampler is null
            || session.StopMode is not (WasapiCaptureSession.StopModeRunning or WasapiCaptureSession.StopModeStopRequested))
        {
            return;
        }

        WasapiPacketPcmConverter.PushPacketToResampler(session.Resampler, session.MixFormat, payload, frameCount, isSilent);
        DrainResampledAudio(session, onOutcome);
    }

    public AudioCaptureResult? FinalizeStopAudioResult(
        WasapiCaptureSession session,
        Action<double, bool> onFinalStats)
    {
        if (session.Resampler is not null)
        {
            short[] tail = session.Resampler.FlushAndDrain();
            if (tail.Length > 0)
            {
                WasapiPacketPcmConverter.AppendShortsToPcmStream(session.PcmStream, tail);
            }
        }

        int pcmBytes = checked((int)session.PcmStream.Length);
        if (AudioDefaults.WavHeaderBytes + pcmBytes <= AudioDefaults.MinimumCaptureBytes)
        {
            return null;
        }

        int sampleCount = pcmBytes / 2;
        byte[] rawBuffer = session.PcmStream.GetBuffer();
        ReadOnlySpan<short> pcmShorts = MemoryMarshal.Cast<byte, short>(rawBuffer.AsSpan(0, sampleCount * 2));
        byte[] rawWav = WavCodec.BuildWav(pcmShorts, AudioDefaults.TargetSampleRateHz, AudioDefaults.TargetChannels);

        double wallDuration = timeProvider.GetElapsedTime(session.StartTimestamp).TotalSeconds;
        double wavDuration = WavCodec.PcmDurationSeconds(rawWav) ?? 0.0;
        double duration = Math.Max(wallDuration, wavDuration);

        byte[] paddedWav = WavCodec.AppendTrailingSilence(rawWav, AudioDefaults.TrailingSilenceSeconds);

        float maxPeak = session.SpeechDetector.MaxPeakPower;
        float maxAvg = session.SpeechDetector.MaxAveragePower;
        if (session.StreamSampleCount == 0 && !pcmShorts.IsEmpty)
        {
            (maxAvg, maxPeak) = MeterMath.MeasureFrameDbfs(pcmShorts);
        }

        onFinalStats(duration, session.SpeechDetector.HasDetectedSpeech);

        return new AudioCaptureResult(
            WavData: paddedWav,
            Duration: duration,
            HasDetectedSpeech: session.SpeechDetector.HasDetectedSpeech,
            PeakPower: maxPeak,
            AveragePower: maxAvg);
    }

    public void EmitCalibrationLogIfEnabled(
        WasapiCaptureSession session,
        SpeechFrameOutcome outcome,
        float avgDbfs,
        float peakDbfs)
    {
        if (!session.CalibrationEnabled)
        {
            return;
        }

        WasapiCalibrationLogEvent evt = new(
            EventName: outcome.SilenceTimedOut ? "vad_calibration_timeout" : "vad_calibration_frame",
            ElapsedSeconds: outcome.DurationSeconds,
            AveragePowerDbfs: avgDbfs,
            PeakPowerDbfs: peakDbfs,
            IsVoicedFrame: outcome.IsVoicedFrame,
            HasDetectedSpeech: outcome.HasDetectedSpeech,
            ConsecutiveSpeechFrames: outcome.ConsecutiveSpeechFrames,
            TotalSpeechFrames: outcome.TotalSpeechFrames,
            InputSampleRateHz: session.MixFormat.SampleRateHz,
            InputChannels: session.MixFormat.Channels);

        if (calibrationLogSink is not null)
        {
            calibrationLogSink(evt);
            return;
        }

        Trace.WriteLine(
            $"[Svaram.VAD] event={evt.EventName} t={evt.ElapsedSeconds:F3}s avg={evt.AveragePowerDbfs:F1}dBFS peak={evt.PeakPowerDbfs:F1}dBFS voiced={evt.IsVoicedFrame} speech={evt.HasDetectedSpeech} streak={evt.ConsecutiveSpeechFrames} total={evt.TotalSpeechFrames} rate={evt.InputSampleRateHz} ch={evt.InputChannels}");
    }

    private void DrainResampledAudio(WasapiCaptureSession session, Action<WasapiCaptureSession, SpeechFrameOutcome> onOutcome)
    {
        if (session.Resampler is null)
        {
            return;
        }

        while (true)
        {
            int read = session.Resampler.Read(session.DrainScratch);
            if (read == 0)
            {
                break;
            }

            ReadOnlySpan<short> span = session.DrainScratch.AsSpan(0, read);
            WasapiPacketPcmConverter.AppendShortsToPcmStream(session.PcmStream, span);
            FeedMeterFrames(session, span, onOutcome);
            if (session.StopMode is not (WasapiCaptureSession.StopModeRunning or WasapiCaptureSession.StopModeStopRequested))
            {
                break;
            }
        }
    }

    private void FeedMeterFrames(
        WasapiCaptureSession session,
        ReadOnlySpan<short> samples,
        Action<WasapiCaptureSession, SpeechFrameOutcome> onOutcome)
    {
        int offset = 0;
        while (offset < samples.Length
            && session.StopMode is WasapiCaptureSession.StopModeRunning or WasapiCaptureSession.StopModeStopRequested)
        {
            int spaceRemaining = WasapiCapture.MeterFrameSamples - session.MeterFrameCount;
            int toCopy = Math.Min(spaceRemaining, samples.Length - offset);
            samples.Slice(offset, toCopy).CopyTo(session.MeterFrameBuffer.AsSpan(session.MeterFrameCount));
            session.MeterFrameCount += toCopy;
            offset += toCopy;

            if (session.MeterFrameCount < WasapiCapture.MeterFrameSamples)
            {
                continue;
            }

            session.MeterFrameCount = 0;
            session.StreamSampleCount += WasapiCapture.MeterFrameSamples;

            double streamElapsed = session.StreamSampleCount / (double)AudioDefaults.TargetSampleRateHz;
            (float avgDbfs, float peakDbfs) = MeterMath.MeasureFrameDbfs(session.MeterFrameBuffer);
            SpeechFrameOutcome outcome = session.SpeechDetector.ProcessFrame(streamElapsed, avgDbfs, peakDbfs);
            EmitCalibrationLogIfEnabled(session, outcome, avgDbfs, peakDbfs);

            onOutcome(session, outcome);
            if (outcome.SilenceTimedOut)
            {
                break;
            }
        }
    }
}
