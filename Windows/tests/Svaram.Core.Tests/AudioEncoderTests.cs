// Windows/tests/Svaram.Core.Tests/AudioEncoderTests.cs
// Unit tests for OpusOggEncoder: verifies Ogg Opus encoding, resampling, and granule position duration matching

using System;
using Svaram.Core.Audio;
using Xunit;

namespace Svaram.Core.Tests;

public class AudioEncoderTests
{
    private static long ParseFinalGranulePosition(byte[] oggData)
    {
        for (int i = oggData.Length - 4; i >= 0; i--)
        {
            if (oggData[i] == 0x4F && oggData[i + 1] == 0x67 && oggData[i + 2] == 0x67 && oggData[i + 3] == 0x53)
            {
                if (i + 14 <= oggData.Length)
                {
                    long granule = BitConverter.ToInt64(oggData, i + 6);
                    if (granule > 0)
                    {
                        return granule;
                    }
                }
            }
        }
        return 0;
    }

    [Fact]
    public void TestEncode1SecondAudioGranulePositionMatchesWithin20Ms()
    {
        // 1.0 second of 16 kHz 16-bit mono audio = 16,000 samples
        int sampleRate = 16000;
        double durationSec = 1.0;
        int numSamples = (int)(sampleRate * durationSec);
        var samples = new short[numSamples];

        // Generate 440 Hz sine wave
        for (int i = 0; i < numSamples; i++)
        {
            samples[i] = (short)(Math.Sin(2 * Math.PI * 440 * i / sampleRate) * 16000);
        }

        byte[] oggBytes = OpusOggEncoder.EncodePcmToOggOpus(samples, sampleRate, 1);
        Assert.NotNull(oggBytes);
        Assert.True(oggBytes.Length > 0);

        // Header check: OggS
        Assert.Equal(0x4F, oggBytes[0]);
        Assert.Equal(0x67, oggBytes[1]);
        Assert.Equal(0x67, oggBytes[2]);
        Assert.Equal(0x53, oggBytes[3]);

        long lastGranule = ParseFinalGranulePosition(oggBytes);
        Assert.True(lastGranule > 0, "Final granule position must be greater than 0");

        // Standard Opus clock is 48 kHz (RFC 7845).
        // Granule at 48 kHz for 1.0s is 48,000 samples.
        double calculatedDurationSec = lastGranule / 48000.0;
        double diffMs = Math.Abs(calculatedDurationSec - durationSec) * 1000.0;

        // Acceptance criteria: matches input length within 20 ms (frame quantization tolerance)
        Assert.True(diffMs <= 20.5, $"Granule duration {calculatedDurationSec:F3}s differs from {durationSec:F3}s by {diffMs:F1}ms (> 20ms)");
    }

    [Fact]
    public void TestResampleStereo44100ToMono16000()
    {
        // 0.5s of 44,100 Hz stereo = 44,100 samples total (22,050 per channel)
        int inRate = 44100;
        int inChannels = 2;
        int samplesPerChannel = 22050;
        var stereoSamples = new short[samplesPerChannel * inChannels];

        for (int i = 0; i < samplesPerChannel; i++)
        {
            short val = (short)(Math.Sin(2 * Math.PI * 440 * i / inRate) * 10000);
            stereoSamples[i * 2] = val;     // Left
            stereoSamples[i * 2 + 1] = val; // Right
        }

        var mono16k = OpusOggEncoder.ResampleTo16kMono(stereoSamples, inRate, inChannels);
        int expectedMonoLength = (int)(0.5 * 16000); // 8,000 samples
        Assert.InRange(mono16k.Length, expectedMonoLength - 5, expectedMonoLength + 5);
    }
}
