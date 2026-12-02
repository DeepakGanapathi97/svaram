using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Svaram.Audio;

namespace Svaram.Platform;

internal static class WasapiPacketPcmConverter
{
    private const int SilenceBatchSamples = 4096;

    public static void PushPacketToResampler(
        AudioResampler resampler,
        AudioMixFormat format,
        ReadOnlySpan<byte> payload,
        int frameCount,
        bool isSilent)
    {
        if (frameCount <= 0)
        {
            return;
        }

        if (isSilent)
        {
            PushSilentSamples(resampler, checked(frameCount * format.Channels));
            return;
        }

        if (format.SampleFormat == AudioSampleFormat.IeeeFloat32)
        {
            PushFloat32Frames(resampler, payload, frameCount, format.Channels, format.BlockAlign);
            return;
        }

        if (format.SampleFormat == AudioSampleFormat.PcmInt16)
        {
            PushInt16Frames(resampler, payload, frameCount, format.Channels, format.BlockAlign);
        }
    }

    public static void AppendShortsToPcmStream(MemoryStream pcmStream, ReadOnlySpan<short> samples)
    {
        if (samples.IsEmpty)
        {
            return;
        }

        if (BitConverter.IsLittleEndian)
        {
            pcmStream.Write(MemoryMarshal.AsBytes(samples));
            return;
        }

        int byteCount = checked(samples.Length * 2);
        byte[] bytes = ArrayPool<byte>.Shared.Rent(byteCount);
        try
        {
            for (int i = 0; i < samples.Length; i++)
            {
                BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i * 2, 2), samples[i]);
            }

            pcmStream.Write(bytes, 0, byteCount);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(bytes);
        }
    }

    private static void PushSilentSamples(AudioResampler resampler, int totalSamples)
    {
        int chunkLength = Math.Min(totalSamples, SilenceBatchSamples);
        short[] zeros = ArrayPool<short>.Shared.Rent(chunkLength);
        try
        {
            Array.Clear(zeros, 0, chunkLength);
            int remaining = totalSamples;
            while (remaining > 0)
            {
                int batch = Math.Min(remaining, chunkLength);
                resampler.Push(zeros.AsSpan(0, batch));
                remaining -= batch;
            }
        }
        finally
        {
            ArrayPool<short>.Shared.Return(zeros);
        }
    }

    private static void PushFloat32Frames(
        AudioResampler resampler,
        ReadOnlySpan<byte> payload,
        int frameCount,
        int channels,
        int blockAlign)
    {
        int expectedMinBytes = checked(frameCount * blockAlign);
        if (payload.Length < expectedMinBytes)
        {
            return;
        }

        if (BitConverter.IsLittleEndian && blockAlign == channels * 4)
        {
            int byteLength = checked(frameCount * channels * 4);
            resampler.Push(MemoryMarshal.Cast<byte, float>(payload[..byteLength]));
            return;
        }

        int totalSamples = checked(frameCount * channels);
        float[] scratch = ArrayPool<float>.Shared.Rent(totalSamples);
        try
        {
            int idx = 0;
            for (int f = 0; f < frameCount; f++)
            {
                int frameOffset = f * blockAlign;
                for (int c = 0; c < channels; c++)
                {
                    int sampleOffset = frameOffset + (c * 4);
                    int bits = BinaryPrimitives.ReadInt32LittleEndian(payload.Slice(sampleOffset, 4));
                    scratch[idx++] = BitConverter.Int32BitsToSingle(bits);
                }
            }

            resampler.Push(scratch.AsSpan(0, totalSamples));
        }
        finally
        {
            ArrayPool<float>.Shared.Return(scratch);
        }
    }

    private static void PushInt16Frames(
        AudioResampler resampler,
        ReadOnlySpan<byte> payload,
        int frameCount,
        int channels,
        int blockAlign)
    {
        int expectedMinBytes = checked(frameCount * blockAlign);
        if (payload.Length < expectedMinBytes)
        {
            return;
        }

        if (BitConverter.IsLittleEndian && blockAlign == channels * 2)
        {
            int byteLength = checked(frameCount * channels * 2);
            resampler.Push(MemoryMarshal.Cast<byte, short>(payload[..byteLength]));
            return;
        }

        int totalSamples = checked(frameCount * channels);
        short[] scratch = ArrayPool<short>.Shared.Rent(totalSamples);
        try
        {
            int idx = 0;
            for (int f = 0; f < frameCount; f++)
            {
                int frameOffset = f * blockAlign;
                for (int c = 0; c < channels; c++)
                {
                    int sampleOffset = frameOffset + (c * 2);
                    scratch[idx++] = BinaryPrimitives.ReadInt16LittleEndian(payload.Slice(sampleOffset, 2));
                }
            }

            resampler.Push(scratch.AsSpan(0, totalSamples));
        }
        finally
        {
            ArrayPool<short>.Shared.Return(scratch);
        }
    }
}
