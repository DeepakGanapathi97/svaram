namespace Svaram.Audio;

/// <summary>Encodes PCM16 mono 16 kHz WAV bytes into ADTS AAC bytes for upload, returning null on failure.</summary>
public interface IAacEncoder
{
    /// <summary>Encodes PCM16 mono 16 kHz WAV bytes into ADTS AAC bytes, or returns null when encoding fails.</summary>
    byte[]? Encode(ReadOnlyMemory<byte> wavBytes);
}
