using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace Svaram.Audio;

/// <summary>Provides RIFF/WAVE chunk walking, PCM duration estimation, trailing silence padding, and WAV construction.</summary>
public static class WavCodec
{
    private static ReadOnlySpan<byte> RiffTag => "RIFF"u8;
    private static ReadOnlySpan<byte> WaveTag => "WAVE"u8;
    private static ReadOnlySpan<byte> FmtTag => "fmt "u8;
    private static ReadOnlySpan<byte> DataTag => "data"u8;

    /// <summary>Walks RIFF/WAVE subchunks starting at byte offset 12 to locate a named four-character chunk header.</summary>
    // macOS: AudioCodec.findChunk(fourCC:in:)
    public static WavChunkInfo? FindChunk(string fourCC, ReadOnlySpan<byte> wavData)
    {
        if (string.IsNullOrEmpty(fourCC)
            || fourCC.Length != 4
            || wavData.Length < AudioDefaults.WavHeaderBytes
            || !wavData[..4].SequenceEqual(RiffTag)
            || !wavData.Slice(8, 4).SequenceEqual(WaveTag))
        {
            return null;
        }

        Span<byte> targetTag = stackalloc byte[4];
        if (!Encoding.UTF8.TryGetBytes(fourCC, targetTag, out int written) || written != 4)
        {
            return null;
        }

        int offset = 12;
        while (offset + 8 <= wavData.Length)
        {
            ReadOnlySpan<byte> chunkId = wavData.Slice(offset, 4);
            long chunkSize = BinaryPrimitives.ReadUInt32LittleEndian(wavData.Slice(offset + 4, 4));
            if (chunkId.SequenceEqual(targetTag))
            {
                return new WavChunkInfo(offset + 4, offset + 8, chunkSize);
            }

            long paddedSize = chunkSize + (chunkSize & 1L);
            long nextOffset = offset + 8L + paddedSize;
            if (nextOffset <= offset || nextOffset > wavData.Length)
            {
                break;
            }

            offset = (int)nextOffset;
        }

        return null;
    }

    /// <summary>Locates the RIFF/WAVE "data" chunk header, falling back to scanning from byte offset 12 if chunk walking fails.</summary>
    // macOS: AudioCodec.findDataChunk(in:)
    public static WavChunkInfo? FindDataChunk(ReadOnlySpan<byte> wavData)
    {
        if (FindChunk("data", wavData) is { } found)
        {
            return found;
        }

        if (wavData.Length < AudioDefaults.WavHeaderBytes)
        {
            return null;
        }

        int relativeIndex = wavData[12..].IndexOf(DataTag);
        if (relativeIndex >= 0)
        {
            int sizeOffset = 12 + relativeIndex + 4;
            if (sizeOffset + 4 <= wavData.Length)
            {
                int payloadOffset = sizeOffset + 4;
                return new WavChunkInfo(sizeOffset, payloadOffset, wavData.Length - payloadOffset);
            }
        }

        return null;
    }

    /// <summary>Estimates PCM WAV audio duration in seconds from the "data" chunk length and "fmt " byte rate.</summary>
    // macOS: AudioCodec.pcmDurationSeconds(in:)
    public static double? PcmDurationSeconds(ReadOnlySpan<byte> wavData)
    {
        if (FindDataChunk(wavData) is not { } dataChunk)
        {
            return null;
        }

        long byteRate = AudioDefaults.TargetBytesPerSecond;
        if (FindChunk("fmt ", wavData) is { } fmtChunk
            && fmtChunk.PayloadSize >= 12
            && (long)fmtChunk.PayloadOffset + 12 <= wavData.Length)
        {
            uint parsedRate = BinaryPrimitives.ReadUInt32LittleEndian(wavData.Slice(fmtChunk.PayloadOffset + 8, 4));
            if (parsedRate > 0)
            {
                byteRate = parsedRate;
            }
        }

        long availableBytes = Math.Max(0L, Math.Min(dataChunk.PayloadSize, wavData.Length - dataChunk.PayloadOffset));
        return (double)availableBytes / byteRate;
    }

    /// <summary>Appends trailing zero-filled PCM silence to a 16 kHz mono 16-bit WAV buffer and updates RIFF and data chunk sizes.</summary>
    // macOS: AudioCodec.appendTrailingSilence(to:seconds:)
    public static byte[] AppendTrailingSilence(ReadOnlySpan<byte> wavData, double seconds = AudioDefaults.TrailingSilenceSeconds)
    {
        if (wavData.Length < AudioDefaults.WavHeaderBytes || !(seconds > 0.0) || double.IsInfinity(seconds))
        {
            return wavData.ToArray();
        }

        const double bytesPerSample = AudioDefaults.TargetBitsPerSample / 8.0;
        double rawByteCount = AudioDefaults.TargetSampleRateHz * bytesPerSample * seconds;
        if (!double.IsFinite(rawByteCount) || rawByteCount <= 0.0 || rawByteCount > Array.MaxLength - wavData.Length)
        {
            return wavData.ToArray();
        }

        int silenceBytesCount = (int)rawByteCount;
        if (silenceBytesCount <= 0)
        {
            return wavData.ToArray();
        }

        byte[] extended = new byte[wavData.Length + silenceBytesCount];
        wavData.CopyTo(extended);

        BinaryPrimitives.WriteUInt32LittleEndian(extended.AsSpan(4, 4), (uint)(extended.Length - 8));

        if (FindDataChunk(extended) is { } dataChunk)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(
                extended.AsSpan(dataChunk.SizeOffset, 4),
                (uint)(extended.Length - dataChunk.PayloadOffset));
        }

        return extended;
    }

    /// <summary>Builds a canonical little-endian 16-bit linear PCM RIFF/WAVE buffer from signed 16-bit samples.</summary>
    public static byte[] BuildWav(
        ReadOnlySpan<short> samples,
        int sampleRate = AudioDefaults.TargetSampleRateHz,
        short channels = AudioDefaults.TargetChannels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(channels);

        long pcmByteCountLong = samples.Length * 2L;
        if (pcmByteCountLong > uint.MaxValue - 36L || AudioDefaults.WavHeaderBytes + pcmByteCountLong > Array.MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(samples), "Sample buffer exceeds the maximum RIFF/WAVE payload size.");
        }

        int pcmByteCount = (int)pcmByteCountLong;
        byte[] wav = new byte[AudioDefaults.WavHeaderBytes + pcmByteCount];
        Span<byte> header = wav.AsSpan(0, AudioDefaults.WavHeaderBytes);

        RiffTag.CopyTo(header[..4]);
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(4, 4), (uint)(36 + pcmByteCount));
        WaveTag.CopyTo(header.Slice(8, 4));
        FmtTag.CopyTo(header.Slice(12, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(16, 4), 16u);
        BinaryPrimitives.WriteUInt16LittleEndian(header.Slice(20, 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(header.Slice(22, 2), (ushort)channels);
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(24, 4), (uint)sampleRate);

        short blockAlign = checked((short)(channels * 2));
        uint byteRate = checked((uint)sampleRate * (uint)blockAlign);
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(28, 4), byteRate);
        BinaryPrimitives.WriteUInt16LittleEndian(header.Slice(32, 2), (ushort)blockAlign);
        BinaryPrimitives.WriteUInt16LittleEndian(header.Slice(34, 2), (ushort)AudioDefaults.TargetBitsPerSample);

        DataTag.CopyTo(header.Slice(36, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(40, 4), (uint)pcmByteCount);

        if (!samples.IsEmpty)
        {
            Span<byte> payload = wav.AsSpan(AudioDefaults.WavHeaderBytes);
            if (BitConverter.IsLittleEndian)
            {
                MemoryMarshal.AsBytes(samples).CopyTo(payload);
            }
            else
            {
                for (int i = 0; i < samples.Length; i++)
                {
                    BinaryPrimitives.WriteInt16LittleEndian(payload.Slice(i * 2, 2), samples[i]);
                }
            }
        }

        return wav;
    }
}
