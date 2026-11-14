using System.Buffers.Binary;

namespace Svaram.Core.Audio;

public static class AudioBufferAnalyzer
{
    public const int TargetSampleRate = 16000;
    public const int BytesPerSample16Bit = 2;
    public const int BytesPerSecond16kMono = TargetSampleRate * BytesPerSample16Bit; // 32,000 bytes/sec
    public const double DefaultTrailingSilenceSeconds = 0.25;
    public const double MicroTapThresholdSeconds = 0.8;
    public const double NoSpeechTimeoutSeconds = 4.0;

    /// <summary>
    /// Walks RIFF/WAV chunks safely to locate the byte range [Offset, Offset + Size) for a 4-byte ASCII chunk ID (e.g. "data").
    /// Mirrors macOS AudioBufferAnalyzer.findChunk / findDataChunk (handles LIST/INFO/JUNK/PAD chunks before "data").
    /// </summary>
    public static (int Offset, int Size)? FindChunk(ReadOnlySpan<byte> wavBytes, string chunkId)
    {
        if (wavBytes.Length < 12 || chunkId.Length != 4)
        {
            return null;
        }

        if (wavBytes[0] != (byte)'R' || wavBytes[1] != (byte)'I' || wavBytes[2] != (byte)'F' || wavBytes[3] != (byte)'F')
        {
            return null;
        }

        if (wavBytes[8] != (byte)'W' || wavBytes[9] != (byte)'A' || wavBytes[10] != (byte)'V' || wavBytes[11] != (byte)'E')
        {
            return null;
        }

        byte c0 = (byte)chunkId[0];
        byte c1 = (byte)chunkId[1];
        byte c2 = (byte)chunkId[2];
        byte c3 = (byte)chunkId[3];

        int offset = 12;
        while (offset + 8 <= wavBytes.Length)
        {
            uint chunkSizeU32 = BinaryPrimitives.ReadUInt32LittleEndian(wavBytes.Slice(offset + 4, 4));
            int payloadOffset = offset + 8;
            int remaining = wavBytes.Length - payloadOffset;
            if (remaining < 0)
            {
                break;
            }

            int clampedSize = (int)Math.Min((long)chunkSizeU32, remaining);
            if (wavBytes[offset] == c0 &&
                wavBytes[offset + 1] == c1 &&
                wavBytes[offset + 2] == c2 &&
                wavBytes[offset + 3] == c3)
            {
                return (payloadOffset, clampedSize);
            }

            // RIFF chunks are word-aligned (even byte padded)
            long advance = 8L + chunkSizeU32 + (chunkSizeU32 & 1L);
            if (advance <= 0 || offset + advance > wavBytes.Length)
            {
                break;
            }
            offset += (int)advance;
        }

        return null;
    }

    public static (int Offset, int Size)? FindDataChunk(ReadOnlySpan<byte> wavBytes) => FindChunk(wavBytes, "data");

    public static double PcmDurationSeconds(int sampleCount, int sampleRate = TargetSampleRate, int channels = 1)
    {
        if (sampleCount <= 0 || sampleRate <= 0 || channels <= 0)
        {
            return 0.0;
        }
        return (double)sampleCount / (sampleRate * channels);
    }

    public static double WavDurationSeconds(ReadOnlySpan<byte> wavBytes, int sampleRate = TargetSampleRate)
    {
        (int Offset, int Size)? data = FindDataChunk(wavBytes);
        if (data.HasValue)
        {
            return PcmDurationSeconds(data.Value.Size / BytesPerSample16Bit, sampleRate, 1);
        }
        if (wavBytes.Length <= 44)
        {
            return 0.0;
        }
        return PcmDurationSeconds((wavBytes.Length - 44) / BytesPerSample16Bit, sampleRate, 1);
    }

    /// <summary>
    /// Detects genuine audible speech from WAV bytes by requiring >= 3 fifty-millisecond windows
    /// with RMS > 350.0 and peak amplitude >= 1200 (matches macOS AudioBufferAnalyzer 1:1).
    /// </summary>
    public static bool HasAudibleSpeech(ReadOnlySpan<byte> wavBytes, int sampleRate = TargetSampleRate)
    {
        ReadOnlySpan<byte> pcmBytes;
        (int Offset, int Size)? dataChunk = FindDataChunk(wavBytes);
        if (dataChunk.HasValue)
        {
            pcmBytes = wavBytes.Slice(dataChunk.Value.Offset, dataChunk.Value.Size);
        }
        else if (wavBytes.Length > 44 &&
                 wavBytes[0] == (byte)'R' && wavBytes[1] == (byte)'I' &&
                 wavBytes[2] == (byte)'F' && wavBytes[3] == (byte)'F')
        {
            pcmBytes = wavBytes[44..];
        }
        else
        {
            pcmBytes = wavBytes;
        }

        int totalSamples = pcmBytes.Length / BytesPerSample16Bit;
        if (totalSamples == 0)
        {
            return false;
        }

        int windowSamples = Math.Max(1, sampleRate / 20); // 50 ms
        int activeWindows = 0;

        for (int start = 0; start < totalSamples; start += windowSamples)
        {
            int count = Math.Min(windowSamples, totalSamples - start);
            double sumSquares = 0.0;
            int peak = 0;

            for (int i = 0; i < count; i++)
            {
                int byteIdx = (start + i) * 2;
                short sample = BinaryPrimitives.ReadInt16LittleEndian(pcmBytes.Slice(byteIdx, 2));
                int abs = sample == short.MinValue ? short.MaxValue : Math.Abs((int)sample);
                if (abs > peak)
                {
                    peak = abs;
                }
                sumSquares += (double)sample * sample;
            }

            double rms = Math.Sqrt(sumSquares / count);
            if (rms > 350.0 && peak >= 1200)
            {
                activeWindows++;
                if (activeWindows >= 3)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static bool HasAudibleSpeech(ReadOnlySpan<short> pcm16Samples, int sampleRate = TargetSampleRate)
    {
        if (pcm16Samples.IsEmpty)
        {
            return false;
        }

        int windowSamples = Math.Max(1, sampleRate / 20);
        int activeWindows = 0;

        for (int start = 0; start < pcm16Samples.Length; start += windowSamples)
        {
            int count = Math.Min(windowSamples, pcm16Samples.Length - start);
            double sumSquares = 0.0;
            int peak = 0;

            for (int i = 0; i < count; i++)
            {
                short sample = pcm16Samples[start + i];
                int abs = sample == short.MinValue ? short.MaxValue : Math.Abs((int)sample);
                if (abs > peak)
                {
                    peak = abs;
                }
                sumSquares += (double)sample * sample;
            }

            double rms = Math.Sqrt(sumSquares / count);
            if (rms > 350.0 && peak >= 1200)
            {
                activeWindows++;
                if (activeWindows >= 3)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static double ComputeRollingWaveformLevel(ReadOnlySpan<short> samples)
    {
        if (samples.IsEmpty)
        {
            return 0.06;
        }

        double sumSquares = 0.0;
        for (int i = 0; i < samples.Length; i++)
        {
            double norm = samples[i] / 32768.0;
            sumSquares += norm * norm;
        }

        double rms = Math.Sqrt(sumSquares / samples.Length);
        return Math.Clamp(Math.Sqrt(rms * 5.2), 0.06, 1.0);
    }

    public static short[] AppendTrailingSilence(
        short[] pcm16Samples,
        int sampleRate = TargetSampleRate,
        double silenceSeconds = DefaultTrailingSilenceSeconds)
    {
        ArgumentNullException.ThrowIfNull(pcm16Samples);
        if (silenceSeconds <= 0 || sampleRate <= 0)
        {
            return pcm16Samples;
        }

        int padCount = (int)Math.Round(sampleRate * silenceSeconds);
        short[] padded = new short[pcm16Samples.Length + padCount];
        Array.Copy(pcm16Samples, padded, pcm16Samples.Length);
        return padded;
    }

    public static byte[] EncodeWavPcm16Mono(ReadOnlySpan<short> pcm16Samples, int sampleRate = TargetSampleRate)
    {
        int dataBytes = pcm16Samples.Length * BytesPerSample16Bit;
        byte[] wav = new byte[44 + dataBytes];
        Span<byte> span = wav.AsSpan();

        span[0] = (byte)'R'; span[1] = (byte)'I'; span[2] = (byte)'F'; span[3] = (byte)'F';
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(4, 4), 36 + dataBytes);
        span[8] = (byte)'W'; span[9] = (byte)'A'; span[10] = (byte)'V'; span[11] = (byte)'E';
        span[12] = (byte)'f'; span[13] = (byte)'m'; span[14] = (byte)'t'; span[15] = (byte)' ';
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(16, 4), 16);
        BinaryPrimitives.WriteInt16LittleEndian(span.Slice(20, 2), 1); // PCM
        BinaryPrimitives.WriteInt16LittleEndian(span.Slice(22, 2), 1); // Mono
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(24, 4), sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(28, 4), sampleRate * 2);
        BinaryPrimitives.WriteInt16LittleEndian(span.Slice(32, 2), 2);
        BinaryPrimitives.WriteInt16LittleEndian(span.Slice(34, 2), 16);
        span[36] = (byte)'d'; span[37] = (byte)'a'; span[38] = (byte)'t'; span[39] = (byte)'a';
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(40, 4), dataBytes);

        for (int i = 0; i < pcm16Samples.Length; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(span.Slice(44 + i * 2, 2), pcm16Samples[i]);
        }

        return wav;
    }
}
