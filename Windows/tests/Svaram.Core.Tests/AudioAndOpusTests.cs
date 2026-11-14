using System.Buffers.Binary;
using System.Text;
using Svaram.Core.Audio;
using Xunit;

namespace Svaram.Core.Tests;

public sealed class AudioAndOpusTests
{
    private static byte[] MakeSyntheticWavWithExtraChunk(short[] samples, string extraFourCc, byte[] extraPayload)
    {
        int paddedExtra = extraPayload.Length + (extraPayload.Length & 1);
        int dataBytes = samples.Length * 2;
        int riffBody = 4 + (8 + 16) + (8 + paddedExtra) + (8 + dataBytes);
        byte[] wav = new byte[8 + riffBody];
        Span<byte> s = wav;

        "RIFF"u8.CopyTo(s);
        BinaryPrimitives.WriteInt32LittleEndian(s.Slice(4, 4), riffBody);
        "WAVE"u8.CopyTo(s.Slice(8, 4));

        "fmt "u8.CopyTo(s.Slice(12, 4));
        BinaryPrimitives.WriteInt32LittleEndian(s.Slice(16, 4), 16);
        BinaryPrimitives.WriteInt16LittleEndian(s.Slice(20, 2), 1);
        BinaryPrimitives.WriteInt16LittleEndian(s.Slice(22, 2), 1);
        BinaryPrimitives.WriteInt32LittleEndian(s.Slice(24, 4), 16000);
        BinaryPrimitives.WriteInt32LittleEndian(s.Slice(28, 4), 32000);
        BinaryPrimitives.WriteInt16LittleEndian(s.Slice(32, 2), 2);
        BinaryPrimitives.WriteInt16LittleEndian(s.Slice(34, 2), 16);

        Encoding.ASCII.GetBytes(extraFourCc, s.Slice(36, 4));
        BinaryPrimitives.WriteInt32LittleEndian(s.Slice(40, 4), extraPayload.Length);
        extraPayload.CopyTo(s.Slice(44, extraPayload.Length));

        int dataStart = 44 + paddedExtra;
        "data"u8.CopyTo(s.Slice(dataStart, 4));
        BinaryPrimitives.WriteInt32LittleEndian(s.Slice(dataStart + 4, 4), dataBytes);
        for (int i = 0; i < samples.Length; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(s.Slice(dataStart + 8 + i * 2, 2), samples[i]);
        }
        return wav;
    }

    [Fact]
    public void FindDataChunk_WalksEvenPaddedChunksSafely()
    {
        short[] speech = TestFixtures.GenerateSineWave(440, 1.0, 8000);
        byte[] fakeDataTagInJunk = "data_spoof_00"u8.ToArray(); // Odd-sized 13 bytes
        byte[] wav = MakeSyntheticWavWithExtraChunk(speech, "FLLR", fakeDataTagInJunk);

        (int Offset, int Size)? dataChunk = AudioBufferAnalyzer.FindDataChunk(wav);
        Assert.NotNull(dataChunk);
        Assert.Equal(speech.Length * 2, dataChunk.Value.Size);
        Assert.Equal(1.0, AudioBufferAnalyzer.WavDurationSeconds(wav), precision: 2);
    }

    [Fact]
    public void HasAudibleSpeech_DistinguishesSpeechSilenceAndSingleImpulseClick()
    {
        short[] speech = TestFixtures.GenerateSineWave(440, 1.0, 8000);
        byte[] speechWav = AudioBufferAnalyzer.EncodeWavPcm16Mono(speech);
        Assert.True(AudioBufferAnalyzer.HasAudibleSpeech(speechWav));
        Assert.True(AudioBufferAnalyzer.HasAudibleSpeech(speech));

        // Pure silence (even if trailing padding is added) -> false
        short[] silence = new short[16000];
        short[] paddedSilence = AudioBufferAnalyzer.AppendTrailingSilence(silence, 16000, 0.25);
        Assert.Equal(20000, paddedSilence.Length);
        Assert.False(AudioBufferAnalyzer.HasAudibleSpeech(paddedSilence));
        Assert.False(AudioBufferAnalyzer.HasAudibleSpeech(AudioBufferAnalyzer.EncodeWavPcm16Mono(paddedSilence)));

        // Single brief impulse click (1 window < 3 required windows) -> false
        short[] singleClick = new short[16000];
        for (int i = 100; i < 200; i++)
        {
            singleClick[i] = 5000;
        }
        Assert.False(AudioBufferAnalyzer.HasAudibleSpeech(singleClick));
    }

    [Fact]
    public void AppendTrailingSilence_Adds250MsZeros()
    {
        short[] speech = TestFixtures.GenerateSineWave(440, 1.0, 6000);
        short[] padded = AudioBufferAnalyzer.AppendTrailingSilence(speech, 16000);

        Assert.Equal(speech.Length + 4000, padded.Length);
        for (int i = speech.Length; i < padded.Length; i++)
        {
            Assert.Equal(0, padded[i]);
        }
    }

    [Fact]
    public void OpusOggEncoder_EncodesStereo48kAndMono16kIntoCompactOggOpus()
    {
        // 3s mono 16kHz sine -> Ogg Opus must have OggS + OpusHead and >= 6x compression vs raw PCM16
        short[] mono16k3s = TestFixtures.GenerateSineWave(440, 3.0, 8000, 16000);
        byte[] rawWav = AudioBufferAnalyzer.EncodeWavPcm16Mono(mono16k3s);
        byte[] ogg3s = OpusOggEncoder.EncodePcmToOggOpus(mono16k3s, 16000, 1);

        Assert.True(ogg3s.Length > 100);
        Assert.Equal("OggS", Encoding.ASCII.GetString(ogg3s, 0, 4));
        string asciiProbe = Encoding.ASCII.GetString(ogg3s, 0, Math.Min(ogg3s.Length, 128));
        Assert.Contains("OpusHead", asciiProbe, StringComparison.Ordinal);

        double compressionRatio = (double)rawWav.Length / ogg3s.Length;
        Assert.True(compressionRatio >= 6.0, $"Expected >= 6x Ogg Opus compression, got {compressionRatio:0.2}x ({rawWav.Length} -> {ogg3s.Length})");

        // 1s stereo 48kHz -> resamples cleanly to 16kHz mono Ogg Opus
        int frames48k = 48000;
        short[] stereo48k = new short[frames48k * 2];
        for (int i = 0; i < frames48k; i++)
        {
            short v = (short)(7000 * Math.Sin(2.0 * Math.PI * 440.0 * i / 48000.0));
            stereo48k[i * 2] = v;
            stereo48k[i * 2 + 1] = v;
        }
        byte[] oggFromStereo = OpusOggEncoder.EncodePcmToOggOpus(stereo48k, 48000, 2);
        Assert.Equal("OggS", Encoding.ASCII.GetString(oggFromStereo, 0, 4));

        // Empty input returns empty array cleanly
        Assert.Empty(OpusOggEncoder.EncodePcmToOggOpus([], 16000, 1));
    }

    [Fact]
    public void ComputeRollingWaveformLevel_RespondsMonotonicallyWithinBounds()
    {
        double quiet = AudioBufferAnalyzer.ComputeRollingWaveformLevel(new short[320]);
        double loud = AudioBufferAnalyzer.ComputeRollingWaveformLevel(TestFixtures.GenerateSineWave(440, 0.05, 18000));

        Assert.Equal(0.06, quiet, precision: 3);
        Assert.InRange(loud, 0.5, 1.0);
        Assert.True(loud > quiet);
    }
}
