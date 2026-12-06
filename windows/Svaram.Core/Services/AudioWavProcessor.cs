using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;
using Concentus.Enums;
using Concentus.Oggfile;
using Concentus.Structs;

namespace Svaram.Core.Services;

/// <summary>
/// PCM WAV processing, speech energy VAD verification, waveform level mapping, and Ogg/Opus compression.
/// </summary>
public static class AudioWavProcessor
{
    public const int TargetSampleRate = 16000;
    public const int TargetChannels = 1;
    public const int BitsPerSample = 16;
    public const int OpusBitrate = 24000;

    public readonly record struct DataChunkLocation(int SizeOffset, int PayloadOffset, int PayloadSize);

    public static byte[] WrapPcmInWavContainer(ReadOnlySpan<byte> pcmBytes, int sampleRate = TargetSampleRate, int channels = TargetChannels)
    {
        int totalLen = 44 + pcmBytes.Length;
        byte[] output = new byte[totalLen];

        Encoding.ASCII.GetBytes("RIFF", output.AsSpan(0, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(4, 4), (uint)(totalLen - 8));
        Encoding.ASCII.GetBytes("WAVE", output.AsSpan(8, 4));
        Encoding.ASCII.GetBytes("fmt ", output.AsSpan(12, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(16, 4), 16);
        BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(20, 2), 1); // PCM
        BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(22, 2), (ushort)channels);
        BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(24, 4), (uint)sampleRate);
        int byteRate = sampleRate * channels * (BitsPerSample / 8);
        BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(28, 4), (uint)byteRate);
        BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(32, 2), (ushort)(channels * (BitsPerSample / 8)));
        BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(34, 2), BitsPerSample);
        Encoding.ASCII.GetBytes("data", output.AsSpan(36, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(40, 4), (uint)pcmBytes.Length);

        pcmBytes.CopyTo(output.AsSpan(44));
        return output;
    }

    public static DataChunkLocation? FindDataChunk(ReadOnlySpan<byte> wavData)
    {
        if (wavData.Length < 44) return null;
        if (!wavData.Slice(0, 4).SequenceEqual("RIFF"u8) || !wavData.Slice(8, 4).SequenceEqual("WAVE"u8))
        {
            return null;
        }

        int offset = 12;
        while (offset + 8 <= wavData.Length)
        {
            ReadOnlySpan<byte> chunkId = wavData.Slice(offset, 4);
            int chunkSize = BinaryPrimitives.ReadInt32LittleEndian(wavData.Slice(offset + 4, 4));
            if (chunkId.SequenceEqual("data"u8))
            {
                return new DataChunkLocation(offset + 4, offset + 8, Math.Max(0, chunkSize));
            }

            if (chunkSize < 0) break;
            int padded = chunkSize + (chunkSize & 1);
            int nextOffset = offset + 8 + padded;
            if (nextOffset <= offset || nextOffset > wavData.Length) break;
            offset = nextOffset;
        }

        return null;
    }

    public static byte[] AppendTrailingSilence(byte[] wavData, double seconds = 0.25)
    {
        if (wavData.Length < 44 || seconds <= 0) return wavData;
        int silenceBytes = (int)(TargetSampleRate * (BitsPerSample / 8) * seconds);
        if (silenceBytes <= 0) return wavData;

        byte[] extended = new byte[wavData.Length + silenceBytes];
        Buffer.BlockCopy(wavData, 0, extended, 0, wavData.Length);

        BinaryPrimitives.WriteUInt32LittleEndian(extended.AsSpan(4, 4), (uint)(extended.Length - 8));
        DataChunkLocation? chunk = FindDataChunk(extended);
        if (chunk.HasValue)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(
                extended.AsSpan(chunk.Value.SizeOffset, 4),
                (uint)(extended.Length - chunk.Value.PayloadOffset));
        }
        return extended;
    }

    /// <summary>
    /// Validates 16 kHz mono 16-bit PCM energy to verify real human speech rather than background silence or clicks.
    /// </summary>
    public static bool HasAudibleSpeech(ReadOnlySpan<byte> wavData)
    {
        if (wavData.Length <= 44) return false;

        int dataStart;
        int dataEnd;
        DataChunkLocation? chunk = FindDataChunk(wavData);
        if (chunk.HasValue)
        {
            dataStart = chunk.Value.PayloadOffset;
            int expectedEnd = dataStart + chunk.Value.PayloadSize;
            dataEnd = expectedEnd > dataStart && expectedEnd <= wavData.Length ? expectedEnd : wavData.Length;
        }
        else
        {
            dataStart = 44;
            dataEnd = wavData.Length;
        }

        if (dataStart >= dataEnd) return false;
        int sampleCount = (dataEnd - dataStart) / 2;
        const int windowSize = 800; // 50ms at 16 kHz
        if (sampleCount < windowSize) return false;

        int voicedWindows = 0;
        double maxPeak = 0;
        int totalWindows = sampleCount / windowSize;

        for (int w = 0; w < totalWindows; w++)
        {
            double sumSquare = 0;
            int sampleOffset = w * windowSize;
            for (int i = 0; i < windowSize; i++)
            {
                int byteIdx = dataStart + ((sampleOffset + i) * 2);
                short sample = BinaryPrimitives.ReadInt16LittleEndian(wavData.Slice(byteIdx, 2));
                double absVal = Math.Abs((double)sample);
                if (absVal > maxPeak) maxPeak = absVal;
                sumSquare += sample * (double)sample;
            }

            double rms = Math.Sqrt(sumSquare / windowSize);
            if (rms > 350.0)
            {
                voicedWindows++;
            }
        }

        return voicedWindows >= 3 && maxPeak > 1200.0;
    }

    /// <summary>
    /// Computes normalized (0.10 to 1.0) waveform bar amplitude plus average/peak dBFS from 16-bit PCM samples.
    /// </summary>
    public static (double Level, double AverageDb, double PeakDb) AnalyzePcmFrame(ReadOnlySpan<byte> pcm16Bytes)
    {
        int sampleCount = pcm16Bytes.Length / 2;
        if (sampleCount <= 0)
        {
            return (0.10, -160.0, -160.0);
        }

        double sumSq = 0;
        double peak = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            short s = BinaryPrimitives.ReadInt16LittleEndian(pcm16Bytes.Slice(i * 2, 2));
            double normSample = Math.Abs(s / 32768.0);
            if (normSample > peak) peak = normSample;
            sumSq += normSample * normSample;
        }

        double rms = Math.Sqrt(sumSq / sampleCount);
        double avgDb = rms > 1e-8 ? 20.0 * Math.Log10(rms) : -160.0;
        double peakDb = peak > 1e-8 ? 20.0 * Math.Log10(peak) : -160.0;

        double clamped = Math.Clamp(avgDb, -52.0, -2.0);
        double normalized = (clamped + 52.0) / 50.0;
        double curved = Math.Clamp(Math.Pow(normalized, 1.25), 0.10, 1.0);
        return (curved, avgDb, peakDb);
    }

    /// <summary>
    /// Encodes a 16 kHz mono 16-bit WAV buffer into an Ogg/Opus payload at 24 kbps using pure C# Concentus.
    /// </summary>
    public static (byte[] Bytes, string MimeType) EncodeWavToOggOpusOrFallback(byte[] wavData, int bitrate = OpusBitrate)
    {
        try
        {
            if (wavData.Length <= 44) return (wavData, "audio/wav");
            DataChunkLocation? chunk = FindDataChunk(wavData);
            int offset = chunk?.PayloadOffset ?? 44;
            int payloadLen = chunk.HasValue
                ? Math.Min(chunk.Value.PayloadSize, wavData.Length - offset)
                : wavData.Length - offset;

            int sampleCount = payloadLen / 2;
            if (sampleCount < 320) return (wavData, "audio/wav");

            short[] samples = new short[sampleCount];
            ReadOnlySpan<byte> pcmSpan = wavData.AsSpan(offset, sampleCount * 2);
            for (int i = 0; i < sampleCount; i++)
            {
                samples[i] = BinaryPrimitives.ReadInt16LittleEndian(pcmSpan.Slice(i * 2, 2));
            }

            using var outStream = new MemoryStream();
#pragma warning disable CS0618
            var encoder = new OpusEncoder(TargetSampleRate, TargetChannels, OpusApplication.OPUS_APPLICATION_VOIP)
            {
                Bitrate = bitrate,
                Complexity = 5,
                SignalType = OpusSignal.OPUS_SIGNAL_VOICE
            };
#pragma warning restore CS0618
            var tags = new OpusTags();
            tags.Fields[OpusTagName.Title] = "Svaram Dictation";

            var oggStream = new OpusOggWriteStream(encoder, outStream, tags, TargetSampleRate);
            oggStream.WriteSamples(samples, 0, samples.Length);
            oggStream.Finish();

            byte[] encoded = outStream.ToArray();
            if (encoded.Length > 64)
            {
                return (encoded, "audio/ogg");
            }
        }
        catch
        {
            // Fall back safely to WAV container if Opus encoding fails
        }

        return (wavData, "audio/wav");
    }
}
