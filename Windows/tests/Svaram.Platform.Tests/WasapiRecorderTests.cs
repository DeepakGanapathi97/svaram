// Windows/tests/Svaram.Platform.Tests/WasapiRecorderTests.cs
// Unit tests for WasapiRecorder RMS metering, minimum duration enforcement, and Ogg Opus output

using System;
using System.Threading.Tasks;
using Svaram.Platform.Audio;
using Xunit;

namespace Svaram.Platform.Tests;

public class WasapiRecorderTests
{
    [Fact]
    public void TestRmsCalculationSilenceReturnsZero()
    {
        var silence = new short[320];
        float level = WasapiRecorder.ComputeRms(silence);
        Assert.Equal(0.0f, level);
    }

    [Fact]
    public void TestRmsCalculationSignalReturnsNormalizedLevel()
    {
        var signal = new short[320];
        for (int i = 0; i < signal.Length; i++)
        {
            signal[i] = (short)(Math.Sin(2 * Math.PI * 440 * i / 16000) * 16000);
        }

        float level = WasapiRecorder.ComputeRms(signal);
        Assert.InRange(level, 0.2f, 1.0f);
    }

    [Fact]
    public async Task TestRecordingUnderMinimumDurationThrowsAudioTooShort()
    {
        using var recorder = new WasapiRecorder();
        recorder.Start();
        // Immediately stop (< 0.6s minimum)
        await Assert.ThrowsAsync<InvalidOperationException>(() => recorder.StopAsync());
    }

    [Fact]
    public async Task TestRecordingValidDurationReturnsOggOpusBytes()
    {
        using var recorder = new WasapiRecorder();
        recorder.Start();
        Assert.True(recorder.IsRecording);

        // Record for 700 ms (> 0.6s minimum)
        await Task.Delay(700);

        byte[] oggBytes = await recorder.StopAsync();
        Assert.False(recorder.IsRecording);
        Assert.NotNull(oggBytes);
        Assert.True(oggBytes.Length > 0);

        // OggS magic header
        Assert.Equal(0x4F, oggBytes[0]);
        Assert.Equal(0x67, oggBytes[1]);
        Assert.Equal(0x67, oggBytes[2]);
        Assert.Equal(0x53, oggBytes[3]);
    }
}
