namespace Svaram.Platform;

/// <summary>Represents privacy-safe microphone VAD calibration metrics logged only when calibration logging is enabled.</summary>
public sealed record WasapiCalibrationLogEvent(
    string EventName,
    double ElapsedSeconds,
    float AveragePowerDbfs,
    float PeakPowerDbfs,
    bool IsVoicedFrame,
    bool HasDetectedSpeech,
    int ConsecutiveSpeechFrames,
    int TotalSpeechFrames,
    int InputSampleRateHz,
    int InputChannels);
