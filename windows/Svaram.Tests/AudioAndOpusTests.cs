using System;
using System.Buffers.Binary;
using System.Text;
using Svaram.Core.Services;
using Xunit;

namespace Svaram.Tests;

public class AudioAndOpusTests
{
    private static byte[] SynthesizeSpeechLikeWav(double seconds, short amplitude = 3200)
    {
        int sampleRate = 16000;
        int totalSamples = (int)(sampleRate * seconds);
        byte[] pcm = new byte[totalSamples * 2];
        for (int i = 0; i < totalSamples; i++)
        {
            double t = (double)i / sampleRate;
            short sample = (short)(Math.Sin(2.0 * Math.PI * 240.0 * t) * amplitude);
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i * 2, 2), sample);
        }
        return AudioWavProcessor.WrapPcmInWavContainer(pcm, sampleRate, 1);
    }

    [Fact]
    public void HasAudibleSpeech_RejectsSilenceAndAcceptsVoicedSpeech()
    {
        byte[] silence = SynthesizeSpeechLikeWav(1.5, amplitude: 0);
        byte[] quietHum = SynthesizeSpeechLikeWav(1.5, amplitude: 80);
        byte[] voiced = SynthesizeSpeechLikeWav(1.5, amplitude: 3000);

        Assert.False(AudioWavProcessor.HasAudibleSpeech(silence));
        Assert.False(AudioWavProcessor.HasAudibleSpeech(quietHum));
        Assert.True(AudioWavProcessor.HasAudibleSpeech(voiced));
    }

    [Fact]
    public void AppendTrailingSilence_ExtendsBufferAndUpdatesRiffAndDataHeaders()
    {
        byte[] wav = SynthesizeSpeechLikeWav(1.0);
        byte[] padded = AudioWavProcessor.AppendTrailingSilence(wav, 0.25);

        Assert.Equal(wav.Length + 8000, padded.Length);
        uint riffSize = BinaryPrimitives.ReadUInt32LittleEndian(padded.AsSpan(4, 4));
        Assert.Equal((uint)(padded.Length - 8), riffSize);

        AudioWavProcessor.DataChunkLocation? chunk = AudioWavProcessor.FindDataChunk(padded);
        Assert.True(chunk.HasValue);
        Assert.Equal(wav.Length - 44 + 8000, chunk!.Value.PayloadSize);
    }

    [Fact]
    public void FindDataChunk_HandlesExtraMetadataSubchunkBeforeData()
    {
        byte[] junkHeader = [(byte)'J', (byte)'U', (byte)'N', (byte)'K', 4, 0, 0, 0, (byte)'A', (byte)'B', (byte)'C', (byte)'D'];
        byte[] baseWav = SynthesizeSpeechLikeWav(0.5);
        byte[] spliced = new byte[baseWav.Length + junkHeader.Length];
        Buffer.BlockCopy(baseWav, 0, spliced, 0, 36);
        Buffer.BlockCopy(junkHeader, 0, spliced, 36, junkHeader.Length);
        Buffer.BlockCopy(baseWav, 36, spliced, 36 + junkHeader.Length, baseWav.Length - 36);
        BinaryPrimitives.WriteUInt32LittleEndian(spliced.AsSpan(4, 4), (uint)(spliced.Length - 8));

        AudioWavProcessor.DataChunkLocation? found = AudioWavProcessor.FindDataChunk(spliced);
        Assert.True(found.HasValue);
        Assert.Equal(36 + junkHeader.Length + 8, found!.Value.PayloadOffset);
        Assert.True(AudioWavProcessor.HasAudibleSpeech(spliced));
    }

    [Fact]
    public void EncodeWavToOggOpus_AchievesMajorCompressionWithValidOggMagic()
    {
        byte[] wav5Sec = SynthesizeSpeechLikeWav(5.0, amplitude: 3500);
        Assert.True(wav5Sec.Length > 155_000);

        (byte[] encoded, string mime) = AudioWavProcessor.EncodeWavToOggOpusOrFallback(wav5Sec);

        Assert.Equal("audio/ogg", mime);
        Assert.Equal("OggS", Encoding.ASCII.GetString(encoded, 0, 4));
        Assert.True(encoded.Length < wav5Sec.Length / 6, $"Expected >=6x smaller payload, got {encoded.Length} vs {wav5Sec.Length}");
    }

    [Fact]
    public void AnalyzePcmFrame_BoundsSilentAndPeakFrames()
    {
        byte[] silent = new byte[640];
        (double lvl0, double avg0, _) = AudioWavProcessor.AnalyzePcmFrame(silent);
        Assert.Equal(0.10, lvl0, 2);
        Assert.True(avg0 < -100);

        byte[] loud = new byte[640];
        for (int i = 0; i < 320; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(loud.AsSpan(i * 2, 2), (short)(i % 2 == 0 ? 30000 : -30000));
        }
        (double lvlMax, double avgMax, _) = AudioWavProcessor.AnalyzePcmFrame(loud);
        Assert.True(lvlMax > 0.90);
        Assert.True(avgMax > -3.0);
    }
}
