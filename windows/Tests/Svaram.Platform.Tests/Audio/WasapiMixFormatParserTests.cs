using System.Buffers.Binary;
using Xunit;

namespace Svaram.Platform.Tests.Audio;

/// <summary>Verifies WAVEFORMATEX and WAVEFORMATEXTENSIBLE binary parsing for WASAPI mix formats.</summary>
public sealed class WasapiMixFormatParserTests
{
    private static readonly Guid SubtypeIeeeFloat = new("00000003-0000-0010-8000-00aa00389b71");
    private static readonly Guid SubtypePcm = new("00000001-0000-0010-8000-00aa00389b71");
    private static readonly Guid SubtypeUnknown = new("12345678-0000-0010-8000-00aa00389b71");

    /// <summary>Verifies standard WAVE_FORMAT_PCM and WAVE_FORMAT_IEEE_FLOAT descriptors parse cleanly.</summary>
    [Theory]
    [InlineData((ushort)1, (ushort)1, 16_000u, (ushort)16, false)]
    [InlineData((ushort)1, (ushort)2, 44_100u, (ushort)16, false)]
    [InlineData((ushort)3, (ushort)2, 48_000u, (ushort)32, true)]
    [InlineData((ushort)3, (ushort)8, 96_000u, (ushort)32, true)]
    public void ParsesStandardWaveFormatExDescriptors(
        ushort formatTag,
        ushort channels,
        uint sampleRate,
        ushort bitsPerSample,
        bool expectedFloat32)
    {
        AudioSampleFormat expectedFormat = expectedFloat32 ? AudioSampleFormat.IeeeFloat32 : AudioSampleFormat.PcmInt16;
        ushort blockAlign = (ushort)(channels * (bitsPerSample / 8));
        byte[] bytes = BuildWaveFormatEx(formatTag, channels, sampleRate, blockAlign, bitsPerSample, cbSize: 0);

        AudioMixFormat parsed = WasapiMixFormatParser.Parse(bytes);

        Assert.Equal(expectedFormat, parsed.SampleFormat);
        Assert.Equal((int)sampleRate, parsed.SampleRateHz);
        Assert.Equal(channels, parsed.Channels);
        Assert.Equal(bitsPerSample, parsed.BitsPerSample);
        Assert.Equal(blockAlign, parsed.BlockAlign);
    }

    /// <summary>Verifies WAVE_FORMAT_EXTENSIBLE resolves IEEE float and PCM SubFormat GUIDs across channel counts.</summary>
    [Fact]
    public void ParsesWaveFormatExtensibleSubFormats()
    {
        byte[] floatExt = BuildWaveFormatExtensible(
            channels: 6,
            sampleRate: 48_000,
            bitsPerSample: 32,
            subFormat: SubtypeIeeeFloat);
        AudioMixFormat parsedFloat = WasapiMixFormatParser.Parse(floatExt);
        Assert.Equal(AudioSampleFormat.IeeeFloat32, parsedFloat.SampleFormat);
        Assert.Equal(48_000, parsedFloat.SampleRateHz);
        Assert.Equal(6, parsedFloat.Channels);
        Assert.Equal(24, parsedFloat.BlockAlign);

        byte[] pcmExt = BuildWaveFormatExtensible(
            channels: 2,
            sampleRate: 96_000,
            bitsPerSample: 16,
            subFormat: SubtypePcm);
        AudioMixFormat parsedPcm = WasapiMixFormatParser.Parse(pcmExt);
        Assert.Equal(AudioSampleFormat.PcmInt16, parsedPcm.SampleFormat);
        Assert.Equal(96_000, parsedPcm.SampleRateHz);
        Assert.Equal(2, parsedPcm.Channels);
        Assert.Equal(4, parsedPcm.BlockAlign);
    }

    /// <summary>Verifies empty, truncated, invalid, and unsupported formats return Unknown cleanly without throwing.</summary>
    [Fact]
    public void RejectsEmptyTruncatedAndUnsupportedMixFormats()
    {
        Assert.Equal(AudioSampleFormat.Unknown, WasapiMixFormatParser.Parse([]).SampleFormat);
        Assert.Equal(AudioSampleFormat.Unknown, WasapiMixFormatParser.Parse(new byte[17]).SampleFormat);

        // 24-bit PCM is unsupported -> Unknown.
        byte[] pcm24 = BuildWaveFormatEx(1, 2, 48_000, 6, 24, 0);
        Assert.Equal(AudioSampleFormat.Unknown, WasapiMixFormatParser.Parse(pcm24).SampleFormat);

        // Zero channels or zero sample rate -> Unknown.
        byte[] zeroChannels = BuildWaveFormatEx(3, 0, 48_000, 0, 32, 0);
        Assert.Equal(AudioSampleFormat.Unknown, WasapiMixFormatParser.Parse(zeroChannels).SampleFormat);

        byte[] zeroRate = BuildWaveFormatEx(3, 2, 0, 8, 32, 0);
        Assert.Equal(AudioSampleFormat.Unknown, WasapiMixFormatParser.Parse(zeroRate).SampleFormat);

        // Extensible with truncated cbSize or unknown SubFormat -> Unknown.
        byte[] truncatedExt = BuildWaveFormatEx(0xFFFE, 2, 48_000, 8, 32, 22);
        Assert.Equal(AudioSampleFormat.Unknown, WasapiMixFormatParser.Parse(truncatedExt).SampleFormat);

        byte[] unknownSubformatExt = BuildWaveFormatExtensible(2, 48_000, 32, SubtypeUnknown);
        Assert.Equal(AudioSampleFormat.Unknown, WasapiMixFormatParser.Parse(unknownSubformatExt).SampleFormat);

        // Oversized buffer > 40 bytes and maximum valid int32 sample rate parse cleanly.
        byte[] oversizedMaxRate = new byte[128];
        BuildWaveFormatExtensible(ushort.MaxValue, int.MaxValue, 32, SubtypeIeeeFloat).CopyTo(oversizedMaxRate, 0);
        // Set valid blockAlign >= channels * 4? ushort.MaxValue * 4 overflows ushort, so invalid blockAlign returns Unknown cleanly.
        Assert.Equal(AudioSampleFormat.Unknown, WasapiMixFormatParser.Parse(oversizedMaxRate).SampleFormat);

        // Extensible with cbSize < 22 -> Unknown even in >= 40 byte buffer.
        byte[] smallCbExt = BuildWaveFormatExtensible(2, 48_000, 32, SubtypeIeeeFloat);
        BinaryPrimitives.WriteUInt16LittleEndian(smallCbExt.AsSpan(16, 2), 16);
        Assert.Equal(AudioSampleFormat.Unknown, WasapiMixFormatParser.Parse(smallCbExt).SampleFormat);

        // blockAlign smaller than channels * bytesPerSample -> Unknown.
        byte[] badBlockAlign = BuildWaveFormatEx(1, 2, 48_000, 2, 16, 0);
        Assert.Equal(AudioSampleFormat.Unknown, WasapiMixFormatParser.Parse(badBlockAlign).SampleFormat);

        byte[] maxSupportedChannels = new byte[128];
        BuildWaveFormatExtensible(16_383, int.MaxValue, 32, SubtypeIeeeFloat).CopyTo(maxSupportedChannels, 0);
        AudioMixFormat parsedMax = WasapiMixFormatParser.Parse(maxSupportedChannels);
        Assert.Equal(AudioSampleFormat.IeeeFloat32, parsedMax.SampleFormat);
        Assert.Equal(int.MaxValue, parsedMax.SampleRateHz);
        Assert.Equal(16_383, parsedMax.Channels);
    }

    private static byte[] BuildWaveFormatEx(
        ushort formatTag,
        ushort channels,
        uint sampleRate,
        ushort blockAlign,
        ushort bitsPerSample,
        ushort cbSize)
    {
        byte[] buffer = new byte[18];
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(0, 2), formatTag);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(2, 2), channels);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(4, 4), sampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(8, 4), sampleRate * blockAlign);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(12, 2), blockAlign);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(14, 2), bitsPerSample);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(16, 2), cbSize);
        return buffer;
    }

    private static byte[] BuildWaveFormatExtensible(
        ushort channels,
        uint sampleRate,
        ushort bitsPerSample,
        Guid subFormat)
    {
        ushort blockAlign = (ushort)(channels * (bitsPerSample / 8));
        byte[] buffer = new byte[40];
        BuildWaveFormatEx(0xFFFE, channels, sampleRate, blockAlign, bitsPerSample, 22).CopyTo(buffer, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(18, 2), bitsPerSample);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(20, 4), 0x3u);
        subFormat.TryWriteBytes(buffer.AsSpan(24, 16));
        return buffer;
    }
}
