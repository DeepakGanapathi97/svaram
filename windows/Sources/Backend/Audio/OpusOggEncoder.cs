using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using Concentus;
using Concentus.Enums;

namespace Svaram.Audio;

/// <summary>Encodes 16 kHz mono PCM16 WAV buffers into 24 kbps RFC 7845 Ogg Opus streams via Concentus.</summary>
public sealed class OpusOggEncoder : IAudioEncoder
{
    private const ushort PcmFormatTag = 1;
    private const int FmtChunkMinBytes = 16;
    private const byte OpusMappingVersion = 1;
    private const byte OpusChannelMappingFamily = 0;
    private const int OpusHeadBytes = 19;
    private const int MaxOpusPacketBytes = 1275;
    private const int PacketsPerAudioPage = 50; // 1 second of 20 ms frames per Ogg page
    private const uint DefaultStreamSerialNumber = 0x5356524Du; // "SVRM" deterministic logical stream serial
    private const string DefaultVendorTag = "Svaram";

    private readonly Func<IOpusEncoder> _encoderFactory;

    /// <summary>Initializes a new Ogg Opus encoder using the default 16 kHz mono 24 kbps VOIP Concentus configuration.</summary>
    public OpusOggEncoder()
        : this(CreateDefaultEncoder)
    {
    }

    internal OpusOggEncoder(Func<IOpusEncoder> encoderFactory)
    {
        _encoderFactory = encoderFactory ?? throw new ArgumentNullException(nameof(encoderFactory));
    }

    /// <inheritdoc />
    public EncodedAudio? Encode(ReadOnlyMemory<byte> wavBytes)
    {
        ReadOnlySpan<byte> wavSpan = wavBytes.Span;
        if (!TryExtractPcm16Mono16kHz(wavSpan, out ReadOnlySpan<byte> pcmBytes, out int sampleCount))
        {
            return null;
        }

        IOpusEncoder? encoder = null;
        try
        {
            encoder = _encoderFactory();

            int lookahead16k = Math.Max(0, encoder.Lookahead);
            int granuleScale = AudioDefaults.OpusGranuleRateHz / AudioDefaults.OpusSampleRateHz;
            long preSkip48kLong = (long)lookahead16k * granuleScale;
            if (preSkip48kLong > ushort.MaxValue)
            {
                return null;
            }

            ushort preSkip48k = (ushort)preSkip48kLong;
            OggPageWriter writer = new(DefaultStreamSerialNumber, estimatedCapacity: Math.Max(512, sampleCount / 8));
            WriteOpusHead(writer, preSkip48k);
            WriteOpusTags(writer, DefaultVendorTag);

            if (!EncodePcmFrames(encoder, writer, pcmBytes, sampleCount, lookahead16k, preSkip48k, granuleScale))
            {
                return null;
            }

            return new EncodedAudio(writer.ToArray(), AudioDefaults.OpusOggMimeType);
        }
        catch (OpusException)
        {
            return null;
        }
        finally
        {
            encoder?.Dispose();
        }
    }

    internal static IOpusEncoder CreateDefaultEncoder()
    {
        IOpusEncoder encoder = OpusCodecFactory.CreateEncoder(
            AudioDefaults.OpusSampleRateHz,
            AudioDefaults.OpusChannels,
            OpusApplication.OPUS_APPLICATION_VOIP);
        encoder.Bitrate = AudioDefaults.OpusBitrateBps;
        encoder.Complexity = AudioDefaults.OpusComplexity;
        return encoder;
    }

    private static bool TryExtractPcm16Mono16kHz(
        ReadOnlySpan<byte> wavSpan,
        out ReadOnlySpan<byte> pcmBytes,
        out int sampleCount)
    {
        pcmBytes = ReadOnlySpan<byte>.Empty;
        sampleCount = 0;

        if (wavSpan.Length < AudioDefaults.WavHeaderBytes)
        {
            return false;
        }

        if (WavCodec.FindChunk("fmt ", wavSpan) is not { } fmtChunk
            || fmtChunk.PayloadSize < FmtChunkMinBytes
            || (long)fmtChunk.PayloadOffset + FmtChunkMinBytes > wavSpan.Length)
        {
            return false;
        }

        ReadOnlySpan<byte> fmt = wavSpan.Slice(fmtChunk.PayloadOffset, FmtChunkMinBytes);
        ushort audioFormat = BinaryPrimitives.ReadUInt16LittleEndian(fmt[..2]);
        ushort channels = BinaryPrimitives.ReadUInt16LittleEndian(fmt.Slice(2, 2));
        uint sampleRate = BinaryPrimitives.ReadUInt32LittleEndian(fmt.Slice(4, 4));
        ushort bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(fmt.Slice(14, 2));

        if (audioFormat != PcmFormatTag
            || channels != AudioDefaults.OpusChannels
            || sampleRate != AudioDefaults.OpusSampleRateHz
            || bitsPerSample != AudioDefaults.TargetBitsPerSample)
        {
            return false;
        }

        if (WavCodec.FindDataChunk(wavSpan) is not { } dataChunk
            || dataChunk.PayloadOffset < AudioDefaults.WavHeaderBytes
            || dataChunk.PayloadOffset >= wavSpan.Length)
        {
            return false;
        }

        long availableBytesLong = Math.Max(0L, Math.Min(dataChunk.PayloadSize, wavSpan.Length - dataChunk.PayloadOffset));
        long alignedBytesLong = availableBytesLong - (availableBytesLong % 2L);
        if (alignedBytesLong < 2L || alignedBytesLong > int.MaxValue)
        {
            return false;
        }

        int alignedBytes = (int)alignedBytesLong;
        pcmBytes = wavSpan.Slice(dataChunk.PayloadOffset, alignedBytes);
        sampleCount = alignedBytes / 2;
        return true;
    }

    private static void WriteOpusHead(OggPageWriter writer, ushort preSkip48k)
    {
        Span<byte> head = stackalloc byte[OpusHeadBytes];
        "OpusHead"u8.CopyTo(head[..8]);
        head[8] = OpusMappingVersion;
        head[9] = (byte)AudioDefaults.OpusChannels;
        BinaryPrimitives.WriteUInt16LittleEndian(head.Slice(10, 2), preSkip48k);
        BinaryPrimitives.WriteUInt32LittleEndian(head.Slice(12, 4), AudioDefaults.OpusSampleRateHz);
        BinaryPrimitives.WriteInt16LittleEndian(head.Slice(16, 2), 0);
        head[18] = OpusChannelMappingFamily;

        writer.WritePacket(head, granulePosition: 0L, flushPageAfter: true, isEndOfStream: false);
    }

    private static void WriteOpusTags(OggPageWriter writer, string vendor)
    {
        byte[] vendorBytes = Encoding.UTF8.GetBytes(vendor);
        Span<byte> tags = stackalloc byte[8 + 4 + vendorBytes.Length + 4];
        "OpusTags"u8.CopyTo(tags[..8]);
        BinaryPrimitives.WriteUInt32LittleEndian(tags.Slice(8, 4), (uint)vendorBytes.Length);
        vendorBytes.CopyTo(tags.Slice(12, vendorBytes.Length));
        BinaryPrimitives.WriteUInt32LittleEndian(tags.Slice(12 + vendorBytes.Length, 4), 0u);

        writer.WritePacket(tags, granulePosition: 0L, flushPageAfter: true, isEndOfStream: false);
    }

    private static bool EncodePcmFrames(
        IOpusEncoder encoder,
        OggPageWriter writer,
        ReadOnlySpan<byte> pcmBytes,
        int sampleCount,
        int lookahead16k,
        ushort preSkip48k,
        int granuleScale)
    {
        const int frameSamples = AudioDefaults.OpusFrameSamples;
        long totalSamplesWithLookahead = (long)sampleCount + lookahead16k;
        long frameCountLong = (totalSamplesWithLookahead + frameSamples - 1L) / frameSamples;
        if (frameCountLong <= 0L || frameCountLong > int.MaxValue)
        {
            return false;
        }

        int frameCount = (int)frameCountLong;
        long finalGranule = preSkip48k + ((long)sampleCount * granuleScale);
        long cumulativeGranule = 0L;
        int packetsOnPage = 0;

        Span<short> framePcm = stackalloc short[frameSamples];
        Span<byte> packetBuffer = stackalloc byte[MaxOpusPacketBytes];

        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            int startSample = frameIndex * frameSamples;
            int availableSamples = Math.Clamp(sampleCount - startSample, 0, frameSamples);
            if (availableSamples > 0)
            {
                ReadOnlySpan<short> srcSamples = MemoryMarshal.Cast<byte, short>(
                    pcmBytes.Slice(startSample * 2, availableSamples * 2));
                srcSamples.CopyTo(framePcm);
                if (!BitConverter.IsLittleEndian)
                {
                    BinaryPrimitives.ReverseEndianness(framePcm[..availableSamples], framePcm[..availableSamples]);
                }
            }

            if (availableSamples < frameSamples)
            {
                framePcm[availableSamples..].Clear();
            }

            int encodedLen = encoder.Encode(framePcm, frameSamples, packetBuffer, packetBuffer.Length);
            if (encodedLen <= 0)
            {
                return false;
            }

            cumulativeGranule += AudioDefaults.OpusGranuleFrameSamples;
            bool isLastFrame = frameIndex == frameCount - 1;
            long packetGranule = isLastFrame ? finalGranule : cumulativeGranule;
            packetsOnPage++;

            bool flushPage = isLastFrame || packetsOnPage >= PacketsPerAudioPage;
            writer.WritePacket(packetBuffer[..encodedLen], packetGranule, flushPage, isEndOfStream: isLastFrame);
            if (flushPage)
            {
                packetsOnPage = 0;
            }
        }

        return true;
    }
}
