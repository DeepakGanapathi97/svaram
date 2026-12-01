namespace Svaram.Audio;

/// <summary>Represents the captured audio buffer, duration, and speech/power metadata from a recording session.</summary>
// macOS: AudioCaptureResult
public sealed record AudioCaptureResult(
    ReadOnlyMemory<byte> WavData,
    double Duration,
    bool HasDetectedSpeech,
    float PeakPower,
    float AveragePower)
{
    /// <summary>Determines whether another capture result has identical audio bytes and metadata.</summary>
    public bool Equals(AudioCaptureResult? other) =>
        other is not null
        && WavData.Span.SequenceEqual(other.WavData.Span)
        && Duration.Equals(other.Duration)
        && HasDetectedSpeech == other.HasDetectedSpeech
        && PeakPower.Equals(other.PeakPower)
        && AveragePower.Equals(other.AveragePower);

    /// <summary>Returns a hash code derived from the WAV bytes and capture metadata.</summary>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.AddBytes(WavData.Span);
        hash.Add(Duration);
        hash.Add(HasDetectedSpeech);
        hash.Add(PeakPower);
        hash.Add(AveragePower);
        return hash.ToHashCode();
    }
}
