namespace Svaram.Audio;

/// <summary>Represents the updated voice-activity and meter state produced by processing one audio frame.</summary>
public readonly record struct SpeechFrameOutcome(
    bool IsVoicedFrame,
    bool HasDetectedSpeech,
    bool SilenceTimedOut,
    bool ShouldUpdateLevels,
    double MeterLevel,
    double DurationSeconds,
    int ConsecutiveSpeechFrames,
    int TotalSpeechFrames,
    float MaxAveragePower,
    float MaxPeakPower);
