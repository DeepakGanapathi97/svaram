// Windows/src/Svaram.Core/Audio/OpusOggEncoder.cs
// Resamples 16-bit PCM audio to 16 kHz mono and encodes to Opus in Ogg container using Concentus

using System;
using System.IO;
using Concentus.Enums;
using Concentus.Oggfile;
using Concentus.Structs;

namespace Svaram.Core.Audio;

public static class OpusOggEncoder
{
    public const int TargetSampleRate = 16000;
    public const int TargetChannels = 1;
    public const int FrameSizeMs = 20; // 20 ms frames (320 samples at 16 kHz)
    public const int FrameSamples = TargetSampleRate * FrameSizeMs / 1000; // 320
    public const int BitrateBps = 24000; // 24 kbps voice mode

    public static byte[] EncodePcmToOggOpus(short[] pcm16Samples, int sourceSampleRate = 16000, int sourceChannels = 1)
    {
        if (pcm16Samples == null || pcm16Samples.Length == 0)
        {
            return Array.Empty<byte>();
        }

        // 1. Resample to 16 kHz mono if needed
        short[] mono16kSamples = ResampleTo16kMono(pcm16Samples, sourceSampleRate, sourceChannels);

        // 2. Initialize Concentus Opus encoder in VOIP mode
        var encoder = new OpusEncoder(TargetSampleRate, TargetChannels, OpusApplication.OPUS_APPLICATION_VOIP)
        {
            Bitrate = BitrateBps
        };

        using var memoryStream = new MemoryStream();
        // 3. Write Ogg Opus stream
        var oggStream = new OpusOggWriteStream(encoder, memoryStream);

        int offset = 0;
        var frameBuffer = new short[FrameSamples];

        while (offset + FrameSamples <= mono16kSamples.Length)
        {
            Array.Copy(mono16kSamples, offset, frameBuffer, 0, FrameSamples);
            oggStream.WriteSamples(frameBuffer, 0, FrameSamples);
            offset += FrameSamples;
        }

        // Handle partial final frame by zero-padding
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
        if (inputRate == TargetSampleRate && inputChannels == TargetChannels)
        {
            return inputSamples;
        }

        // Downmix to mono first if multichannel
        short[] monoSamples;
        if (inputChannels > 1)
        {
            int monoLength = inputSamples.Length / inputChannels;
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

        // Linear interpolation resampling
        double ratio = (double)inputRate / TargetSampleRate;
        int outputLength = (int)Math.Floor(monoSamples.Length / ratio);
        var output = new short[outputLength];

        for (int i = 0; i < outputLength; i++)
        {
            double srcIdx = i * ratio;
            int idxFloor = (int)srcIdx;
            int idxCeil = Math.Min(idxFloor + 1, monoSamples.Length - 1);
            double frac = srcIdx - idxFloor;

            output[i] = (short)((1.0 - frac) * monoSamples[idxFloor] + frac * monoSamples[idxCeil]);
        }

        return output;
    }
}
