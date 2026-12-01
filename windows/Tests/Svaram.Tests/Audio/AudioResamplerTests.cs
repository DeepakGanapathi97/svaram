using Svaram.Audio;
using Xunit;

namespace Svaram.Tests.Audio;

/// <summary>Verifies anti-alias low-pass AudioResampler accuracy, stopband attenuation, multi-channel downmixing, length bounds, and streaming invariance.</summary>
public sealed class AudioResamplerTests
{
    /// <summary>Verifies 48 kHz 1 kHz sine keeps frequency via zero-crossings, preserves amplitude within 0.5 dB, and matches output length within 1 sample.</summary>
    [Fact]
    public void Resamples48kHz1kHzSinePreservingFrequencyAmplitudeAndLength()
    {
        const int inputRate = 48_000;
        const int outputRate = 16_000;
        const double toneHz = 1000.0;
        const double inputAmplitude = 0.5;
        const int inputSamplesCount = inputRate; // 1.0 second

        float[] input = new float[inputSamplesCount];
        for (int i = 0; i < input.Length; i++)
        {
            input[i] = (float)(inputAmplitude * Math.Sin(2.0 * Math.PI * toneHz * i / inputRate));
        }

        short[] output = AudioResampler.Resample(input, inputRate, inputChannels: 1, outputSampleRate: outputRate);

        double expectedLength = inputSamplesCount / (double)inputRate * outputRate;
        Assert.InRange(Math.Abs(output.Length - expectedLength), 0, 1);

        // Trim 100 samples from each edge to ignore boundary zero-padding transient when measuring steady-state RMS and zero-crossings.
        short[] steady = output[100..^100];
        double actualRms = ComputeNormalizedRms(steady);
        double expectedRms = inputAmplitude / Math.Sqrt(2.0);
        double gainErrorDb = 20.0 * Math.Log10(actualRms / expectedRms);
        Assert.InRange(Math.Abs(gainErrorDb), 0.0, 0.5);

        int positiveCrossings = CountPositiveZeroCrossings(steady);
        double measuredFreqHz = positiveCrossings * (double)outputRate / steady.Length;
        Assert.InRange(Math.Abs(measuredFreqHz - toneHz), 0.0, 15.0);
    }

    /// <summary>Verifies 7.9 kHz stopband tone at 44.1/48/96 kHz is attenuated by at least 40 dB when resampled to 16 kHz.</summary>
    [Theory]
    [InlineData(44_100)]
    [InlineData(48_000)]
    [InlineData(96_000)]
    public void Attenuates7900HzToneByAtLeast40dBAcrossRates(int inputRate)
    {
        const int outputRate = 16_000;
        const double toneHz = 7900.0;
        const double inputAmplitude = 0.8;
        int inputCount = inputRate; // 1.0 s

        float[] input = new float[inputCount];
        for (int i = 0; i < input.Length; i++)
        {
            input[i] = (float)(inputAmplitude * Math.Sin(2.0 * Math.PI * toneHz * i / inputRate));
        }

        short[] output = AudioResampler.Resample(input, inputRate, inputChannels: 1, outputSampleRate: outputRate);

        double expectedLength = inputCount / (double)inputRate * outputRate;
        Assert.InRange(Math.Abs(output.Length - expectedLength), 0, 1);

        short[] steady = output[200..^200];
        double outputRms = ComputeNormalizedRms(steady);
        double inputRms = inputAmplitude / Math.Sqrt(2.0);
        double attenuationDb = -20.0 * Math.Log10(Math.Max(1e-12, outputRms) / inputRms);
        Assert.True(attenuationDb >= 40.0, $"Expected >= 40 dB attenuation at {inputRate} Hz -> 16 kHz, got {attenuationDb:F2} dB.");
    }

    /// <summary>Verifies int16 input, multi-channel averaging (mono/stereo/6ch), and 44.1/96 kHz passband accuracy.</summary>
    [Theory]
    [InlineData(44_100, 1)]
    [InlineData(44_100, 2)]
    [InlineData(48_000, 2)]
    [InlineData(96_000, 6)]
    public void SupportsShortInputAndMultiChannelDownmixAcrossRates(int inputRate, int channels)
    {
        const double toneHz = 1000.0;
        const short peak = 16_000;
        int frames = inputRate / 2; // 0.5 s

        short[] interleaved = new short[frames * channels];
        for (int f = 0; f < frames; f++)
        {
            short val = (short)(peak * Math.Sin(2.0 * Math.PI * toneHz * f / inputRate));
            for (int c = 0; c < channels; c++)
            {
                interleaved[f * channels + c] = val;
            }
        }

        short[] output = AudioResampler.Resample(interleaved, inputRate, channels);
        double expectedLength = frames / (double)inputRate * 16_000.0;
        Assert.InRange(Math.Abs(output.Length - expectedLength), 0, 1);

        short[] steady = output[100..^100];
        double actualRms = ComputeNormalizedRms(steady);
        double expectedRms = (peak / 32768.0) / Math.Sqrt(2.0);
        double gainErrorDb = 20.0 * Math.Log10(actualRms / expectedRms);
        Assert.InRange(Math.Abs(gainErrorDb), 0.0, 0.5);
    }

    /// <summary>Verifies stereo out-of-phase channels cancel on downmix and 16 kHz pass-through preserves samples exactly.</summary>
    [Fact]
    public void StereoCancellationAndPassthroughWorkCorrectly()
    {
        float[] oppositeStereo = new float[9600 * 2];
        for (int i = 0; i < 9600; i++)
        {
            float s = (float)(0.5 * Math.Sin(2.0 * Math.PI * 500.0 * i / 48_000.0));
            oppositeStereo[i * 2] = s;
            oppositeStereo[i * 2 + 1] = -s;
        }

        short[] cancelled = AudioResampler.Resample(oppositeStereo, 48_000, inputChannels: 2);
        Assert.All(cancelled, s => Assert.Equal(0, s));

        short[] passthroughInput = [0, 1234, -1234, short.MaxValue, short.MinValue];
        short[] passthroughOutput = AudioResampler.Resample(passthroughInput, 16_000, inputChannels: 1);
        Assert.Equal(passthroughInput, passthroughOutput);
    }

    /// <summary>Verifies streaming in random block sizes followed by Flush matches one-shot output sample-for-sample.</summary>
    [Theory]
    [InlineData(44_100, 2, 101)]
    [InlineData(48_000, 1, 202)]
    [InlineData(96_000, 4, 303)]
    public void StreamingInRandomBlockSizesEqualsOneShotExactly(int inputRate, int channels, int seed)
    {
        int totalFrames = inputRate / 3 + 73; // non-aligned duration
        float[] input = new float[totalFrames * channels];
        for (int f = 0; f < totalFrames; f++)
        {
            double mono = 0.4 * Math.Sin(2.0 * Math.PI * 440.0 * f / inputRate)
                        + 0.25 * Math.Sin(2.0 * Math.PI * 1900.0 * f / inputRate);
            for (int c = 0; c < channels; c++)
            {
                input[f * channels + c] = (float)(mono * (1.0 - 0.05 * c));
            }
        }

        short[] expected = AudioResampler.Resample(input, inputRate, channels);

        AudioResampler streaming = new(inputRate, channels);
        List<short> streamedOutput = [];
        Random rng = new(seed);
        int offset = 0;
        while (offset < input.Length)
        {
            // Include 0-length blocks, tiny 1-sample blocks (partial frames!), and medium blocks.
            int blockSamples = rng.Next(0, 600);
            int take = Math.Min(blockSamples, input.Length - offset);
            streaming.Push(input.AsSpan(offset, take));
            offset += take;

            if (streaming.AvailableSamples > 0 && rng.Next(0, 3) != 0)
            {
                short[] chunk = new short[rng.Next(1, streaming.AvailableSamples + 5)];
                int read = streaming.Read(chunk);
                streamedOutput.AddRange(chunk.AsSpan(0, read));
            }
        }

        short[] flushedTail = streaming.FlushAndDrain();
        streamedOutput.AddRange(flushedTail);

        Assert.Equal(expected, streamedOutput.ToArray());
    }

    /// <summary>Verifies empty inputs, Reset, Flush idempotency, and invalid parameter guards.</summary>
    [Fact]
    public void EmptyInputsResetFlushIdempotencyAndArgumentGuards()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioResampler(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioResampler(48_000, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioResampler(48_000, 1, 0));

        Assert.Empty(AudioResampler.Resample(ReadOnlySpan<float>.Empty, 48_000, 2));
        Assert.Empty(AudioResampler.Resample(ReadOnlySpan<short>.Empty, 44_100, 1));

        AudioResampler resampler = new(48_000, 1);
        Assert.Equal(0, resampler.Read(Span<short>.Empty));
        Assert.Equal(0, resampler.Read(new short[8]));
        Assert.Empty(resampler.FlushAndDrain());
        Assert.Empty(resampler.FlushAndDrain());
        Assert.Throws<InvalidOperationException>(() => resampler.Push([0.1f]));
        Assert.Throws<InvalidOperationException>(() => resampler.Push([(short)100]));

        resampler.Reset();
        resampler.Push([float.NaN, float.PositiveInfinity, 0.0f]);
        resampler.Push(new float[4800]);
        Assert.True(resampler.FlushAndDrain().Length > 0);

        // Non-precomputed rational phase ratio (stepDen > 512) and upsampling (16 kHz -> 48 kHz) also preserve length and stability.
        short[] primeRate = AudioResampler.Resample(new float[4410], 44_101, 1, 16_000);
        Assert.InRange(Math.Abs(primeRate.Length - 1600), 0, 2);

        float[] sine16k = new float[1600];
        for (int i = 0; i < sine16k.Length; i++)
        {
            sine16k[i] = (float)(0.5 * Math.Sin(2.0 * Math.PI * 1000.0 * i / 16_000.0));
        }

        short[] upsampled48k = AudioResampler.Resample(sine16k, 16_000, 1, 48_000);
        Assert.Equal(4800, upsampled48k.Length);
    }

    private static double ComputeNormalizedRms(ReadOnlySpan<short> samples)
    {
        double sum = 0;
        foreach (short s in samples)
        {
            double x = s / 32768.0;
            sum += x * x;
        }

        return Math.Sqrt(sum / samples.Length);
    }

    private static int CountPositiveZeroCrossings(ReadOnlySpan<short> samples)
    {
        int crossings = 0;
        for (int i = 1; i < samples.Length; i++)
        {
            if (samples[i - 1] < 0 && samples[i] >= 0)
            {
                crossings++;
            }
        }

        return crossings;
    }
}
