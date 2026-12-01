namespace Svaram.Audio;

/// <summary>Holds shared macOS-parity audio capture, VAD, metering, and WAV codec constants.</summary>
public static class AudioDefaults
{
    /// <summary>Target mono PCM sample rate in hertz for capture, VAD, and WAV analysis.</summary>
    // macOS: AudioCaptureService.startRecording AVSampleRateKey / AudioCodec.appendTrailingSilence sampleRate
    public const int TargetSampleRateHz = 16_000;

    /// <summary>Target channel count for captured mono PCM audio.</summary>
    // macOS: AudioCaptureService.startRecording AVNumberOfChannelsKey
    public const short TargetChannels = 1;

    /// <summary>Target PCM sample bit depth.</summary>
    // macOS: AudioCaptureService.startRecording AVLinearPCMBitDepthKey
    public const short TargetBitsPerSample = 16;

    /// <summary>Target byte rate in bytes per second for 16 kHz mono 16-bit PCM.</summary>
    // macOS: AudioCodec.pcmDurationSeconds default byteRate
    public const int TargetBytesPerSecond = 32_000;

    /// <summary>Default trailing silence duration in seconds appended to captured WAV buffers.</summary>
    // macOS: AudioCodec.appendTrailingSilence default seconds / AudioCaptureService.stopRecording
    public const double TrailingSilenceSeconds = 0.25;

    /// <summary>Minimum WAV byte length required by stop capture checks to discard empty files.</summary>
    // macOS: AudioCaptureService.stopRecording rawData.count > 1024
    public const int MinimumCaptureBytes = 1024;

    /// <summary>Capture duration threshold in seconds below which a recording is treated as a short tap.</summary>
    // macOS: AppState.completeVoiceSessionStop capture.duration < 0.8
    public const double ShortTapAbortSeconds = 0.8;

    /// <summary>Meter sampling interval in seconds (~33.3 ms at 30 Hz).</summary>
    // macOS: AudioCaptureService.startRecording meterTimer interval (1.0 / 30.0)
    public const double MeterIntervalSeconds = 1.0 / 30.0;

    /// <summary>Number of rolling waveform bars exposed to the floating pill and Studio meter.</summary>
    // macOS: AudioCaptureService.waveformLevels count (14)
    public const int WaveformBarCount = 14;

    /// <summary>Initial and reset normalized level filled into each waveform bar.</summary>
    // macOS: AudioCaptureService.waveformLevels initial/reset fill (0.12)
    public const double InitialWaveformLevel = 0.12;

    /// <summary>Digital silence floor in dBFS matching AVAudioRecorder metering floor.</summary>
    // macOS: AudioCaptureService.maxPeakPower / maxAveragePower initial (-160.0)
    public const float MinPowerDbfs = -160.0f;

    /// <summary>Minimum input dBFS clamped before normalizing meter levels.</summary>
    // macOS: AudioCaptureService.sampleWaveform clamped lower bound (-52.0)
    public const double MeterCurveMinDbfs = -52.0;

    /// <summary>Maximum input dBFS clamped before normalizing meter levels.</summary>
    // macOS: AudioCaptureService.sampleWaveform clamped upper bound (-2.0)
    public const double MeterCurveMaxDbfs = -2.0;

    /// <summary>Power curve exponent applied to normalized dBFS meter levels.</summary>
    // macOS: AudioCaptureService.sampleWaveform pow(normalized, 1.25)
    public const double MeterCurveExponent = 1.25;

    /// <summary>Minimum output level emitted by the curved meter mapping.</summary>
    // macOS: AudioCaptureService.sampleWaveform floor (0.10)
    public const double MeterCurveFloor = 0.10;

    /// <summary>Maximum output level emitted by the curved meter mapping.</summary>
    // macOS: AudioCaptureService.sampleWaveform ceiling (1.0)
    public const double MeterCurveCeiling = 1.0;

    /// <summary>Initial recording window in seconds during which the start cue transient is ignored by live VAD.</summary>
    // macOS: AudioCaptureService.sampleWaveform pastChimeTransient (recordingDuration >= 0.22)
    public const double ChimeTransientWindowSeconds = 0.22;

    /// <summary>Average power dBFS threshold above which a post-chime frame is considered voiced.</summary>
    // macOS: AudioCaptureService.sampleWaveform avgPower > -42.0
    public const float VadAveragePowerThresholdDbfs = -42.0f;

    /// <summary>Peak power dBFS threshold above which a post-chime frame is considered voiced.</summary>
    // macOS: AudioCaptureService.sampleWaveform peakPower > -28.0
    public const float VadPeakPowerThresholdDbfs = -28.0f;

    /// <summary>Number of consecutive voiced meter frames required to mark live speech detected.</summary>
    // macOS: AudioCaptureService.sampleWaveform consecutiveSpeechFrames >= 3
    public const int VadRequiredConsecutiveFrames = 3;

    /// <summary>Elapsed recording duration in seconds at which silence timeout triggers if no speech was detected.</summary>
    // macOS: AudioCaptureService.sampleWaveform recordingDuration >= 4.0
    public const double SilenceTimeoutSeconds = 4.0;

    /// <summary>Window size in samples (50 ms at 16 kHz) used by post-capture PCM speech verification.</summary>
    // macOS: AudioCodec.hasAudibleSpeech windowSize (50ms at 16kHz)
    public const int PcmWindowSamples = 800;

    /// <summary>Minimum window RMS amplitude required for a 50 ms PCM window to count as voiced.</summary>
    // macOS: AudioCodec.hasAudibleSpeech rms > 350.0
    public const double PcmRmsThreshold = 350.0;

    /// <summary>Minimum global peak sample magnitude required by post-capture PCM speech verification.</summary>
    // macOS: AudioCodec.hasAudibleSpeech maxPeak > 1200
    public const double PcmPeakThreshold = 1200.0;

    /// <summary>Minimum number of voiced 50 ms windows required by post-capture PCM speech verification.</summary>
    // macOS: AudioCodec.hasAudibleSpeech voicedWindows >= 3
    public const int PcmRequiredVoicedWindows = 3;

    /// <summary>Standard canonical RIFF/WAVE header byte length.</summary>
    // macOS: AudioCodec minimum WAV header size (44)
    public const int WavHeaderBytes = 44;

    /// <summary>Target sample rate in hertz used by the Windows Media Foundation AAC encoder.</summary>
    // Windows: Media Foundation AAC encoder accepts 44.1 or 48 kHz input
    public const int AacUploadSampleRateHz = 48_000;

    /// <summary>Target constant bitrate in bits per second used by the Windows Media Foundation AAC encoder.</summary>
    // Windows: Media Foundation AAC encoder minimum mono bitrate (96 kbps)
    public const int AacUploadBitrateBps = 96_000;
}
