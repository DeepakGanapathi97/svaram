namespace Svaram.Audio;

/// <summary>Encodes PCM16 mono 16 kHz WAV bytes into a compressed upload format, returning null on failure.</summary>
public interface IAudioEncoder
{
    /// <summary>Encodes PCM16 mono 16 kHz WAV bytes into encoded audio with MIME type, or returns null when encoding fails.</summary>
    EncodedAudio? Encode(ReadOnlyMemory<byte> wavBytes);
}
