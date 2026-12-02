using System.Buffers.Binary;
using System.Diagnostics;
using Concentus;
using Concentus.Enums;
using Concentus.Oggfile;
using Svaram.Audio;

namespace CodecSpike;

/// <summary>Encodes 16 kHz mono PCM16 WAV buffers to 24 kbps Ogg Opus via Concentus and validates round-trip decoding.</summary>
internal static class OpusOggEncoder
{
    public const int TargetBitrateBps = 24_000;

    private static readonly uint[] OggCrcTable = BuildOggCrcTable();

    /// <summary>Encodes a 16 kHz mono PCM16 WAV payload into an RFC 7845 compliant Ogg Opus byte array.</summary>
    public static (byte[] OggBytes, double EncodeMs, int InputSamples) EncodeWavToOggOpus(ReadOnlySpan<byte> wavBytes)
    {
        WavChunkInfo dataChunk = WavCodec.FindDataChunk(wavBytes)
            ?? throw new InvalidDataException("Input WAV does not contain a data chunk.");

        int pcmOffset = dataChunk.PayloadOffset;
        int availableBytes = Math.Max(0, (int)Math.Min(dataChunk.PayloadSize, wavBytes.Length - pcmOffset));
        int alignedBytes = availableBytes - (availableBytes % 2);
        if (alignedBytes <= 0)
        {
            throw new InvalidDataException("Input WAV contains zero PCM samples.");
        }

        ReadOnlySpan<byte> pcmSpan = wavBytes.Slice(pcmOffset, alignedBytes);
        int sampleCount = alignedBytes / 2;
        short[] samples = new short[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            samples[i] = BinaryPrimitives.ReadInt16LittleEndian(pcmSpan.Slice(i * 2, 2));
        }

        long startTs = Stopwatch.GetTimestamp();

        IOpusEncoder encoder = OpusCodecFactory.CreateEncoder(
            AudioDefaults.TargetSampleRateHz,
            AudioDefaults.TargetChannels,
            OpusApplication.OPUS_APPLICATION_VOIP);
        encoder.Bitrate = TargetBitrateBps;

        using MemoryStream output = new(capacity: Math.Max(4096, sampleCount / 8));
        OpusOggWriteStream oggOut = new(
            encoder,
            output,
            fileTags: null,
            inputSampleRate: AudioDefaults.TargetSampleRateHz,
            leaveOpen: true);
        oggOut.WriteSamples(samples, 0, samples.Length);
        oggOut.Finish();

        byte[] oggBytes = FixConcentusEmptyEosPage(output.ToArray());
        double encodeMs = Stopwatch.GetElapsedTime(startTs).TotalMilliseconds;

        if (oggBytes.Length < 28 || oggBytes[0] != (byte)'O' || oggBytes[1] != (byte)'g' || oggBytes[2] != (byte)'g' || oggBytes[3] != (byte)'S')
        {
            throw new InvalidDataException("Encoded Ogg Opus buffer is missing the OggS magic header.");
        }

        return (oggBytes, encodeMs, sampleCount);
    }

    /// <summary>Decodes an Ogg Opus payload back to 16 kHz mono PCM16 and returns the decoded sample count.</summary>
    public static int VerifyRoundTripDecode(byte[] oggBytes)
    {
        using MemoryStream input = new(oggBytes, writable: false);
        IOpusDecoder decoder = OpusCodecFactory.CreateDecoder(
            AudioDefaults.TargetSampleRateHz,
            AudioDefaults.TargetChannels);
        OpusOggReadStream oggIn = new(decoder, input);

        int decodedSamples = 0;
        while (oggIn.HasNextPacket)
        {
            short[]? packet = oggIn.DecodeNextPacket();
            if (packet is not null)
            {
                decodedSamples += packet.Length;
            }
        }

        return decodedSamples;
    }

    /// <summary>
    /// Removes the trailing zero-byte EOS page emitted by Concentus.Oggfile 1.0.7 (<c>WriteStreamFinishedPage</c>)
    /// and sets the EOS flag (<c>0x04</c>) on the final real audio page with a recomputed Ogg CRC-32.
    /// Strict Opus demuxers (including Gemini) reject zero-length Opus packets with HTTP 400.
    /// </summary>
    private static byte[] FixConcentusEmptyEosPage(byte[] rawOgg)
    {
        List<(int Start, int Length)> pages = [];
        int pos = 0;
        while (pos + 27 <= rawOgg.Length)
        {
            if (rawOgg[pos] != (byte)'O' || rawOgg[pos + 1] != (byte)'g' || rawOgg[pos + 2] != (byte)'g' || rawOgg[pos + 3] != (byte)'S')
            {
                return rawOgg;
            }

            byte segCount = rawOgg[pos + 26];
            if (pos + 27 + segCount > rawOgg.Length)
            {
                return rawOgg;
            }

            int payloadLen = 0;
            for (int i = 0; i < segCount; i++)
            {
                payloadLen += rawOgg[pos + 27 + i];
            }

            int pageLen = 27 + segCount + payloadLen;
            if (pos + pageLen > rawOgg.Length)
            {
                return rawOgg;
            }

            pages.Add((pos, pageLen));
            pos += pageLen;
        }

        if (pages.Count < 3 || pos != rawOgg.Length)
        {
            return rawOgg;
        }

        (int lastStart, int lastLen) = pages[^1];
        byte lastFlags = rawOgg[lastStart + 5];
        byte lastSegCount = rawOgg[lastStart + 26];
        int lastPayloadLen = lastLen - 27 - lastSegCount;
        if (lastFlags != 0x04 || lastPayloadLen != 0)
        {
            return rawOgg;
        }

        // Trim the empty EOS page and mark EOS on the preceding audio page.
        (int prevStart, int prevLen) = pages[^2];
        byte[] fixedOgg = new byte[rawOgg.Length - lastLen];
        Buffer.BlockCopy(rawOgg, 0, fixedOgg, 0, fixedOgg.Length);

        fixedOgg[prevStart + 5] |= 0x04;
        fixedOgg[prevStart + 22] = 0;
        fixedOgg[prevStart + 23] = 0;
        fixedOgg[prevStart + 24] = 0;
        fixedOgg[prevStart + 25] = 0;

        uint crc = ComputeOggCrc(fixedOgg.AsSpan(prevStart, prevLen));
        BinaryPrimitives.WriteUInt32LittleEndian(fixedOgg.AsSpan(prevStart + 22, 4), crc);
        return fixedOgg;
    }

    private static uint ComputeOggCrc(ReadOnlySpan<byte> page)
    {
        uint crc = 0;
        for (int i = 0; i < page.Length; i++)
        {
            crc = (crc << 8) ^ OggCrcTable[((crc >> 24) & 0xFF) ^ page[i]];
        }

        return crc;
    }

    private static uint[] BuildOggCrcTable()
    {
        const uint poly = 0x04C11DB7u;
        uint[] table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint r = i << 24;
            for (int j = 0; j < 8; j++)
            {
                r = (r & 0x80000000u) != 0 ? (r << 1) ^ poly : (r << 1);
            }

            table[i] = r;
        }

        return table;
    }
}
