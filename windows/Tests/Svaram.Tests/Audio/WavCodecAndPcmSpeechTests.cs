using System.Buffers.Binary;
using System.Text;
using Svaram.Audio;
using Xunit;

namespace Svaram.Tests.Audio;

/// <summary>Verifies WavCodec chunk walking, duration estimation, trailing silence padding, WAV construction, and PcmSpeechCheck.</summary>
public sealed class WavCodecAndPcmSpeechTests
{
    /// <summary>Ports Swift wavChunkWalkingAndVad: ignores spoofed 'data' bytes in metadata chunks, pads 0.25s silence, and gates on RMS/peak/length.</summary>
    [Fact]
    [Trait("Parity", "AudioCaptureAndCodecTests.wavChunkWalkingAndVad")]
    public void WavChunkWalkingIgnoresSpoofedDataAndPadsTrailingSilence()
    {
        short[] zeroSamples = new short[16_000];
        byte[] oddMetadataPayload = Encoding.UTF8.GetBytes("artist data track 1!");
        byte[] oddFllrPayload = [0x7F, 0x7F, 0x7F];

        byte[] spoofListPayload = [.. Enumerable.Repeat((byte)0x7F, 64), .. oddMetadataPayload];
        byte[] silentWavWithFakeDataTag = BuildSyntheticWav(
            zeroSamples,
            [
                ("FLLR", oddFllrPayload),
                ("LIST", spoofListPayload),
            ]);

        Assert.False(PcmSpeechCheck.HasAudibleSpeech(silentWavWithFakeDataTag));

        byte[] paddedSpoofWav = WavCodec.AppendTrailingSilence(silentWavWithFakeDataTag, seconds: 0.25);
        Assert.Equal(silentWavWithFakeDataTag.Length + 8000, paddedSpoofWav.Length);
        Assert.False(PcmSpeechCheck.HasAudibleSpeech(paddedSpoofWav));

        short[] voicedSamples = new short[16_000];
        for (int i = 0; i < voicedSamples.Length; i++)
        {
            voicedSamples[i] = (short)(8000.0 * Math.Sin(2.0 * Math.PI * 400.0 * i / 16_000.0));
        }

        byte[] voicedWavWithOddChunks = BuildSyntheticWav(
            voicedSamples,
            [
                ("FLLR", oddFllrPayload),
                ("INFO", oddMetadataPayload),
            ]);
        Assert.True(PcmSpeechCheck.HasAudibleSpeech(voicedWavWithOddChunks));

        byte[] paddedVoicedWav = WavCodec.AppendTrailingSilence(voicedWavWithOddChunks);
        Assert.Equal(voicedWavWithOddChunks.Length + 8000, paddedVoicedWav.Length);
        uint riffAfterPad = BinaryPrimitives.ReadUInt32LittleEndian(paddedVoicedWav.AsSpan(4, 4));
        Assert.Equal(paddedVoicedWav.Length - 8, (int)riffAfterPad);
        Assert.True(PcmSpeechCheck.HasAudibleSpeech(paddedVoicedWav));

        short[] noiseSamples = new short[32_000];
        for (int i = 0; i < noiseSamples.Length; i++)
        {
            noiseSamples[i] = (short)((i % 300) - 150);
        }

        Assert.False(PcmSpeechCheck.HasAudibleSpeech(WavCodec.BuildWav(noiseSamples)));

        short[] shortSamples = [.. Enumerable.Repeat((short)15_000, 400)];
        Assert.False(PcmSpeechCheck.HasAudibleSpeech(WavCodec.BuildWav(shortSamples)));
    }

    /// <summary>Ports Swift pcmDurationCalculation: calculates duration for plain and odd-padded WAV chunks and returns null for non-WAV input.</summary>
    [Fact]
    [Trait("Parity", "AudioCaptureAndCodecTests.pcmDurationCalculation")]
    public void PcmDurationCalculationHandlesPlainAndPaddedChunks()
    {
        short[] oneSecondSamples = new short[16_000];
        for (int i = 0; i < oneSecondSamples.Length; i++)
        {
            oneSecondSamples[i] = (short)(4000.0 * Math.Sin(2.0 * Math.PI * 440.0 * i / 16_000.0));
        }

        byte[] plainWav = WavCodec.BuildWav(oneSecondSamples);
        byte[] oddChunkWav = BuildSyntheticWav(
            oneSecondSamples,
            [("FLLR", [1, 2, 3, 4, 5])]);

        double? d1 = WavCodec.PcmDurationSeconds(plainWav);
        Assert.NotNull(d1);
        Assert.True(Math.Abs(d1.Value - 1.0) < 0.01);

        double? d2 = WavCodec.PcmDurationSeconds(oddChunkWav);
        Assert.NotNull(d2);
        Assert.True(Math.Abs(d2.Value - 1.0) < 0.01);

        Assert.Null(WavCodec.PcmDurationSeconds("not_a_wav"u8));
    }

    /// <summary>Verifies edge cases missed by Swift tests: empty buffers, truncated headers, uint.MaxValue chunk sizes, Int16.MinValue, and zero/non-finite silence durations.</summary>
    [Fact]
    public void WavCodecAndPcmSpeechHandleBoundaryAndCorruptInputsSafely()
    {
        Assert.Null(WavCodec.FindChunk("data", []));
        Assert.Null(WavCodec.FindDataChunk([]));
        Assert.Null(WavCodec.PcmDurationSeconds([]));
        Assert.False(PcmSpeechCheck.HasAudibleSpeech([]));
        Assert.Empty(WavCodec.AppendTrailingSilence([]));

        byte[] header44 = WavCodec.BuildWav([]);
        Assert.Equal(44, header44.Length);
        Assert.Equal(0.0, WavCodec.PcmDurationSeconds(header44));
        Assert.False(PcmSpeechCheck.HasAudibleSpeech(header44));
        Assert.Equal(8044, WavCodec.AppendTrailingSilence(header44).Length);

        byte[] truncated43 = header44[..43];
        Assert.Null(WavCodec.FindChunk("fmt ", truncated43));
        Assert.Null(WavCodec.FindDataChunk(truncated43));
        Assert.Null(WavCodec.PcmDurationSeconds(truncated43));
        Assert.Equal(43, WavCodec.AppendTrailingSilence(truncated43).Length);

        // Non-4-char and non-4-byte UTF-8 FourCC returns null without throwing.
        Assert.Null(WavCodec.FindChunk("", header44));
        Assert.Null(WavCodec.FindChunk("fmt", header44));
        Assert.Null(WavCodec.FindChunk("fmt  ", header44));
        Assert.Null(WavCodec.FindChunk("नमस्", header44));

        // Zero, negative, sub-byte tiny, NaN, and Infinity trailing silence return original bytes unchanged.
        Assert.Equal(header44.Length, WavCodec.AppendTrailingSilence(header44, 0.0).Length);
        Assert.Equal(header44.Length, WavCodec.AppendTrailingSilence(header44, 1e-6).Length);
        Assert.Equal(header44.Length, WavCodec.AppendTrailingSilence(header44, -0.5).Length);
        Assert.Equal(header44.Length, WavCodec.AppendTrailingSilence(header44, double.NaN).Length);
        Assert.Equal(header44.Length, WavCodec.AppendTrailingSilence(header44, double.PositiveInfinity).Length);

        // Non-RIFF 44-byte buffer with data chunk offset > length guard: 48-byte non-RIFF with "data" at the very end (sizeOffset+4 == 48)
        byte[] trailingDataTag = new byte[48];
        "data"u8.CopyTo(trailingDataTag.AsSpan(40));
        WavChunkInfo? endDataChunk = WavCodec.FindDataChunk(trailingDataTag);
        Assert.NotNull(endDataChunk);
        Assert.Equal(48, endDataChunk.Value.PayloadOffset);
        Assert.False(PcmSpeechCheck.HasAudibleSpeech(trailingDataTag));

        // 48-byte non-RIFF without "data" -> FindDataChunk returns null, PcmSpeechCheck falls back to offset 44 (< 800 samples -> false).
        byte[] nonRiff48 = new byte[48];
        Assert.Null(WavCodec.FindDataChunk(nonRiff48));
        Assert.False(PcmSpeechCheck.HasAudibleSpeech(nonRiff48));

        // Chunk with uint.MaxValue size must break cleanly without 32-bit signed overflow.
        byte[] corruptChunkSize = (byte[])header44.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(corruptChunkSize.AsSpan(16, 4), uint.MaxValue);
        Assert.Null(WavCodec.FindChunk("data", corruptChunkSize));

        // Int16.MinValue (-32768) samples must not trigger OverflowException in Math.Abs.
        short[] minValueSamples = [.. Enumerable.Repeat(short.MinValue, 2400)];
        byte[] minValueWav = WavCodec.BuildWav(minValueSamples);
        Assert.True(PcmSpeechCheck.HasAudibleSpeech(minValueWav));

        // Custom sample rate / channels duration math and invalid BuildWav arguments.
        short[] stereo48kSamples = new short[96_000];
        byte[] stereo48kWav = WavCodec.BuildWav(stereo48kSamples, sampleRate: 48_000, channels: 2);
        double? stereoDuration = WavCodec.PcmDurationSeconds(stereo48kWav);
        Assert.NotNull(stereoDuration);
        Assert.Equal(1.0, stereoDuration.Value, precision: 9);

        Assert.Throws<ArgumentOutOfRangeException>(() => WavCodec.BuildWav([], sampleRate: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => WavCodec.BuildWav([], channels: 0));
    }

    private static byte[] BuildSyntheticWav(
        short[] samples,
        (string FourCC, byte[] Payload)[] extraChunksBeforeData)
    {
        using MemoryStream body = new();
        using BinaryWriter writer = new(body, Encoding.ASCII, leaveOpen: true);

        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16u);
        writer.Write((ushort)1);
        writer.Write((ushort)1);
        writer.Write(16_000u);
        writer.Write(32_000u);
        writer.Write((ushort)2);
        writer.Write((ushort)16);

        foreach ((string fourCC, byte[] payload) in extraChunksBeforeData)
        {
            writer.Write(Encoding.ASCII.GetBytes(fourCC));
            writer.Write((uint)payload.Length);
            writer.Write(payload);
            if ((payload.Length & 1) != 0)
            {
                writer.Write((byte)0);
            }
        }

        writer.Write("data"u8);
        writer.Write((uint)(samples.Length * 2));
        foreach (short sample in samples)
        {
            writer.Write(sample);
        }

        writer.Flush();
        byte[] bodyBytes = body.ToArray();
        byte[] wav = new byte[8 + bodyBytes.Length];
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(4, 4), (uint)bodyBytes.Length);
        bodyBytes.CopyTo(wav, 8);
        return wav;
    }
}
