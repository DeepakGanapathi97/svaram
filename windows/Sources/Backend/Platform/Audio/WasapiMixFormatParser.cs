using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Media.Audio;

namespace Svaram.Platform;

internal static class WasapiMixFormatParser
{
    private const int WaveFormatExSize = 18;
    private const int WaveFormatExtensibleSize = 40;
    private const ushort MinExtensibleCbSize = 22;

    private static readonly Guid KsDataFormatSubtypePcm = new("00000001-0000-0010-8000-00aa00389b71");
    private static readonly Guid KsDataFormatSubtypeIeeeFloat = new("00000003-0000-0010-8000-00aa00389b71");

    public static unsafe AudioMixFormat Parse(WAVEFORMATEX* format)
    {
        if (format is null)
        {
            return default;
        }

        int totalSize = format->wFormatTag == (ushort)PInvoke.WAVE_FORMAT_EXTENSIBLE && format->cbSize >= MinExtensibleCbSize
            ? WaveFormatExtensibleSize
            : WaveFormatExSize;

        ReadOnlySpan<byte> bytes = new(format, totalSize);
        return Parse(bytes);
    }

    public static AudioMixFormat Parse(ReadOnlySpan<byte> waveFormatBytes)
    {
        if (waveFormatBytes.Length < WaveFormatExSize)
        {
            return default;
        }

        ushort formatTag = BinaryPrimitives.ReadUInt16LittleEndian(waveFormatBytes.Slice(0, 2));
        ushort channels = BinaryPrimitives.ReadUInt16LittleEndian(waveFormatBytes.Slice(2, 2));
        uint sampleRate = BinaryPrimitives.ReadUInt32LittleEndian(waveFormatBytes.Slice(4, 4));
        ushort blockAlign = BinaryPrimitives.ReadUInt16LittleEndian(waveFormatBytes.Slice(12, 2));
        ushort bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(waveFormatBytes.Slice(14, 2));
        ushort cbSize = BinaryPrimitives.ReadUInt16LittleEndian(waveFormatBytes.Slice(16, 2));

        if (channels == 0 || sampleRate == 0 || sampleRate > int.MaxValue)
        {
            return default;
        }

        AudioSampleFormat sampleFormat = AudioSampleFormat.Unknown;
        if (formatTag == (ushort)PInvoke.WAVE_FORMAT_PCM)
        {
            if (bitsPerSample == 16)
            {
                sampleFormat = AudioSampleFormat.PcmInt16;
            }
        }
        else if (formatTag == (ushort)PInvoke.WAVE_FORMAT_IEEE_FLOAT)
        {
            if (bitsPerSample == 32)
            {
                sampleFormat = AudioSampleFormat.IeeeFloat32;
            }
        }
        else if (formatTag == (ushort)PInvoke.WAVE_FORMAT_EXTENSIBLE)
        {
            if (cbSize < MinExtensibleCbSize || waveFormatBytes.Length < WaveFormatExtensibleSize)
            {
                return default;
            }

            Guid subFormat = ReadLittleEndianGuid(waveFormatBytes.Slice(24, 16));
            if (subFormat == KsDataFormatSubtypeIeeeFloat && bitsPerSample == 32)
            {
                sampleFormat = AudioSampleFormat.IeeeFloat32;
            }
            else if (subFormat == KsDataFormatSubtypePcm && bitsPerSample == 16)
            {
                sampleFormat = AudioSampleFormat.PcmInt16;
            }
        }

        if (sampleFormat == AudioSampleFormat.Unknown)
        {
            return default;
        }

        int expectedMinBlockAlign = channels * (bitsPerSample / 8);
        if (blockAlign < expectedMinBlockAlign)
        {
            return default;
        }

        return new AudioMixFormat(
            SampleFormat: sampleFormat,
            SampleRateHz: (int)sampleRate,
            Channels: channels,
            BitsPerSample: bitsPerSample,
            BlockAlign: blockAlign);
    }

    private static Guid ReadLittleEndianGuid(ReadOnlySpan<byte> bytes) =>
        MemoryMarshal.Read<Guid>(bytes);
}
