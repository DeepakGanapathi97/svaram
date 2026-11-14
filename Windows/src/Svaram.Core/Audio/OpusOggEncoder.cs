using Concentus.Enums;
using Concentus.Oggfile;
using Concentus.Structs;

namespace Svaram.Core.Audio;

public static class OpusOggEncoder
{
    public const int TargetSampleRate = 16000;
    public const int TargetChannels = 1;
    public const int FrameSizeMs = 20;
    public const int FrameSamples = TargetSampleRate * FrameSizeMs / 1000; // 320
    public const int BitrateBps = 24000;

    public static byte[] EncodePcmToOggOpus(short[] pcm16Samples, int sourceSampleRate = TargetSampleRate, int sourceChannels = TargetChannels)
    {
        if (pcm16Samples == null || pcm16Samples.Length == 0 || sourceSampleRate <= 0 || sourceChannels <= 0)
        {
            return [];
        }

        short[] mono16kSamples = ResampleTo16kMono(pcm16Samples, sourceSampleRate, sourceChannels);
        if (mono16kSamples.Length == 0)
        {
            return [];
        }

#pragma warning disable CS0618 // Concentus 1.1.7 uses OpusEncoder constructor cleanly on net10
        var encoder = new OpusEncoder(TargetSampleRate, TargetChannels, OpusApplication.OPUS_APPLICATION_VOIP)
        {
            Bitrate = BitrateBps
        };
#pragma warning restore CS0618

        using var memoryStream = new MemoryStream();
        var oggStream = new OpusOggWriteStream(encoder, memoryStream);

        int offset = 0;
        short[] frameBuffer = new short[FrameSamples];

        while (offset + FrameSamples <= mono16kSamples.Length)
        {
            Array.Copy(mono16kSamples, offset, frameBuffer, 0, FrameSamples);
            oggStream.WriteSamples(frameBuffer, 0, FrameSamples);
            offset += FrameSamples;
        }

        if (offset < mono16kSamples.Length)
        {
            Array.Clear(frameBuffer, 0, FrameSamples);
            int remaining = mono16kSamples.Length - offset;
            Array.Copy(mono16kSamples, offset, frameBuffer, 0, remaining);
            oggStream.WriteSamples(frameBuffer, 0, FrameSamples);
        }

        oggStream.Finish();
        return memoryStream.ToArray();
    }

    public static short[] ResampleTo16kMono(short[] inputSamples, int inputRate, int inputChannels)
    {
        if (inputSamples.Length == 0 || inputRate <= 0 || inputChannels <= 0)
        {
            return [];
        }

        if (inputRate == TargetSampleRate && inputChannels == TargetChannels)
        {
            return inputSamples;
        }

        short[] monoSamples;
        if (inputChannels > 1)
        {
            int monoLength = inputSamples.Length / inputChannels;
            if (monoLength == 0)
            {
                return [];
            }

            monoSamples = new short[monoLength];
            for (int i = 0; i < monoLength; i++)
            {
                int sum = 0;
                for (int ch = 0; ch < inputChannels; ch++)
                {
                    sum += inputSamples[i * inputChannels + ch];
                }
                monoSamples[i] = (short)(sum / inputChannels);
            }
        }
        else
        {
            monoSamples = inputSamples;
        }

        if (inputRate == TargetSampleRate)
        {
            return monoSamples;
        }

        double ratio = (double)inputRate / TargetSampleRate;
        int outputLength = (int)Math.Floor(monoSamples.Length / ratio);
        if (outputLength <= 0)
        {
            return [];
        }

        short[] output = new short[outputLength];
        for (int i = 0; i < outputLength; i++)
        {
            double srcIdx = i * ratio;
            int idxFloor = Math.Clamp((int)srcIdx, 0, monoSamples.Length - 1);
            int idxCeil = Math.Min(idxFloor + 1, monoSamples.Length - 1);
            double frac = srcIdx - idxFloor;
            double interpolated = (1.0 - frac) * monoSamples[idxFloor] + frac * monoSamples[idxCeil];
            output[i] = (short)Math.Clamp((int)Math.Round(interpolated), short.MinValue, short.MaxValue);
        }

        return output;
    }
}
