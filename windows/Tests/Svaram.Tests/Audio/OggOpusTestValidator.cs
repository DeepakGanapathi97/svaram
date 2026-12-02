using System.Buffers.Binary;
using System.Text;
using Concentus;
using Svaram.Audio;

namespace Svaram.Tests.Audio;

/// <summary>Validates RFC 3533 / RFC 7845 Ogg Opus containers and extracts packets for round-trip decode checks.</summary>
internal static class OggOpusTestValidator
{
    private static readonly uint[] OggCrcTable = BuildOggCrcTable();

    internal sealed record ParsedOggOpus(
        int PageCount,
        uint SerialNumber,
        ushort PreSkip48k,
        uint InputSampleRate,
        short OutputGain,
        long FinalGranule,
        string VendorString,
        IReadOnlyList<byte[]> AudioPackets);

    /// <summary>Validates Ogg framing, CRCs, flags, monotonic granules, OpusHead, and OpusTags, returning extracted audio packets.</summary>
    public static ParsedOggOpus Validate(byte[] oggBytes, int? expectedPreSkip48k = null)
    {
        if (oggBytes is null || oggBytes.Length < 28)
        {
            throw new InvalidDataException("Ogg Opus stream is null or shorter than minimum page size.");
        }

        List<OggPage> pages = [];
        int offset = 0;
        uint expectedSerial = 0;
        uint expectedSequence = 0;
        bool previousPageEndedMidPacket = false;

        while (offset < oggBytes.Length)
        {
            if (offset + 27 > oggBytes.Length)
            {
                throw new InvalidDataException($"Truncated Ogg page header at offset {offset}.");
            }

            ReadOnlySpan<byte> span = oggBytes.AsSpan(offset);
            if (span[0] != (byte)'O' || span[1] != (byte)'g' || span[2] != (byte)'g' || span[3] != (byte)'S')
            {
                throw new InvalidDataException($"Missing OggS capture pattern at offset {offset}.");
            }

            byte version = span[4];
            if (version != 0)
            {
                throw new InvalidDataException($"Unexpected Ogg stream structure version {version} at page {pages.Count}.");
            }

            byte flags = span[5];
            if ((flags & ~0x07) != 0)
            {
                throw new InvalidDataException($"Unknown header flags 0x{flags:X2} at page {pages.Count}.");
            }

            bool isContinuation = (flags & 0x01) != 0;
            bool isBos = (flags & 0x02) != 0;
            bool isEos = (flags & 0x04) != 0;

            if (pages.Count == 0 && !isBos)
            {
                throw new InvalidDataException("Page 0 is missing BOS flag (0x02).");
            }

            if (pages.Count > 0 && isBos)
            {
                throw new InvalidDataException($"Unexpected BOS flag (0x02) on page {pages.Count}.");
            }

            if (isContinuation != previousPageEndedMidPacket)
            {
                throw new InvalidDataException(
                    $"Continuation flag mismatch on page {pages.Count}: flag={isContinuation}, prevEndedMidPacket={previousPageEndedMidPacket}.");
            }

            long granule = BinaryPrimitives.ReadInt64LittleEndian(span.Slice(6, 8));
            uint serial = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(14, 4));
            uint seq = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(18, 4));
            uint expectedCrc = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(22, 4));
            byte segmentCount = span[26];

            if (pages.Count == 0)
            {
                expectedSerial = serial;
            }
            else if (serial != expectedSerial)
            {
                throw new InvalidDataException($"Bitstream serial mismatch on page {pages.Count}: expected {expectedSerial}, got {serial}.");
            }

            if (seq != expectedSequence)
            {
                throw new InvalidDataException($"Page sequence mismatch: expected {expectedSequence}, got {seq}.");
            }

            expectedSequence++;

            if (offset + 27 + segmentCount > oggBytes.Length)
            {
                throw new InvalidDataException($"Truncated segment table on page {pages.Count}.");
            }

            int payloadLength = 0;
            byte[] lacing = new byte[segmentCount];
            for (int i = 0; i < segmentCount; i++)
            {
                lacing[i] = span[27 + i];
                payloadLength += lacing[i];
            }

            int pageLength = 27 + segmentCount + payloadLength;
            if (offset + pageLength > oggBytes.Length)
            {
                throw new InvalidDataException($"Truncated page payload on page {pages.Count}.");
            }

            byte[] pageCopy = oggBytes.AsSpan(offset, pageLength).ToArray();
            pageCopy[22] = 0;
            pageCopy[23] = 0;
            pageCopy[24] = 0;
            pageCopy[25] = 0;
            uint actualCrc = ComputeOggCrc(pageCopy);
            if (actualCrc != expectedCrc)
            {
                throw new InvalidDataException($"CRC-32 mismatch on page {pages.Count}: expected 0x{expectedCrc:X8}, got 0x{actualCrc:X8}.");
            }

            bool endsMidPacket = segmentCount > 0 && lacing[^1] == 255;
            bool hasCompletedPacket = segmentCount > 0 && lacing.Any(static b => b < 255);
            if (!hasCompletedPacket && granule != -1L)
            {
                throw new InvalidDataException($"Page {pages.Count} finishes no packet so granule must be -1, got {granule}.");
            }

            byte[] payload = oggBytes.AsSpan(offset + 27 + segmentCount, payloadLength).ToArray();
            pages.Add(new OggPage(flags, isContinuation, isBos, isEos, granule, serial, seq, lacing, payload));

            previousPageEndedMidPacket = endsMidPacket;
            offset += pageLength;
        }

        if (pages.Count < 3)
        {
            throw new InvalidDataException($"Expected at least 3 Ogg Opus pages (OpusHead, OpusTags, >=1 audio), got {pages.Count}.");
        }

        if (previousPageEndedMidPacket)
        {
            throw new InvalidDataException("Stream ended mid-packet without a terminating segment < 255.");
        }

        for (int i = 0; i < pages.Count - 1; i++)
        {
            if (pages[i].IsEos)
            {
                throw new InvalidDataException($"EOS flag (0x04) appeared early on page {i} of {pages.Count}.");
            }
        }

        OggPage lastPage = pages[^1];
        if (!lastPage.IsEos)
        {
            throw new InvalidDataException("Final page is missing EOS flag (0x04).");
        }

        if (lastPage.Payload.Length == 0)
        {
            throw new InvalidDataException("Final EOS page has an empty payload (empty trailing page).");
        }

        // Reassemble packets across pages and track which page index each packet ends on.
        List<(byte[] Data, int EndPageIndex, long EndPageGranule)> packets = [];
        using MemoryStream currentPacket = new();
        for (int pageIdx = 0; pageIdx < pages.Count; pageIdx++)
        {
            OggPage page = pages[pageIdx];
            int pOffset = 0;
            foreach (byte lace in page.Lacing)
            {
                if (lace > 0)
                {
                    currentPacket.Write(page.Payload, pOffset, lace);
                    pOffset += lace;
                }

                if (lace < 255)
                {
                    packets.Add((currentPacket.ToArray(), pageIdx, page.Granule));
                    currentPacket.SetLength(0);
                }
            }
        }

        if (packets.Count < 3)
        {
            throw new InvalidDataException($"Expected at least 3 packets (OpusHead, OpusTags, audio), got {packets.Count}.");
        }

        // Validate OpusHead packet (packet 0 on page 0 alone).
        (byte[] headPacket, int headEndPage, long headGranule) = packets[0];
        if (headEndPage != 0 || headGranule != 0L)
        {
            throw new InvalidDataException($"OpusHead must complete on page 0 with granule 0, got page={headEndPage}, granule={headGranule}.");
        }

        if (headPacket.Length != 19 || !headPacket.AsSpan(0, 8).SequenceEqual("OpusHead"u8))
        {
            throw new InvalidDataException("Packet 0 is not a valid 19-byte OpusHead header.");
        }

        if (headPacket[8] != 1)
        {
            throw new InvalidDataException($"Unexpected OpusHead version {headPacket[8]}.");
        }

        if (headPacket[9] != AudioDefaults.OpusChannels)
        {
            throw new InvalidDataException($"Unexpected OpusHead channel count {headPacket[9]}.");
        }

        ushort preSkip48k = BinaryPrimitives.ReadUInt16LittleEndian(headPacket.AsSpan(10, 2));
        uint inputSampleRate = BinaryPrimitives.ReadUInt32LittleEndian(headPacket.AsSpan(12, 4));
        short outputGain = BinaryPrimitives.ReadInt16LittleEndian(headPacket.AsSpan(16, 2));
        byte mappingFamily = headPacket[18];

        if (expectedPreSkip48k.HasValue && preSkip48k != expectedPreSkip48k.Value)
        {
            throw new InvalidDataException($"OpusHead pre-skip mismatch: expected {expectedPreSkip48k.Value}, got {preSkip48k}.");
        }

        if (inputSampleRate != AudioDefaults.OpusSampleRateHz || outputGain != 0 || mappingFamily != 0)
        {
            throw new InvalidDataException($"Unexpected OpusHead fields: sr={inputSampleRate}, gain={outputGain}, map={mappingFamily}.");
        }

        // Validate OpusTags packet (packet 1, completes before audio pages with granule 0).
        (byte[] tagsPacket, int tagsEndPage, long tagsGranule) = packets[1];
        if (tagsGranule != 0L)
        {
            throw new InvalidDataException($"OpusTags page must have granule 0, got {tagsGranule}.");
        }

        if (tagsPacket.Length < 16 || !tagsPacket.AsSpan(0, 8).SequenceEqual("OpusTags"u8))
        {
            throw new InvalidDataException("Packet 1 is not a valid OpusTags header.");
        }

        uint vendorLen = BinaryPrimitives.ReadUInt32LittleEndian(tagsPacket.AsSpan(8, 4));
        if (12L + vendorLen + 4L > tagsPacket.Length)
        {
            throw new InvalidDataException("OpusTags vendor string length exceeds packet bounds.");
        }

        string vendor = Encoding.UTF8.GetString(tagsPacket, 12, (int)vendorLen);
        int firstAudioPageIndex = tagsEndPage + 1;

        // Ensure no audio packet shares the OpusTags page.
        if (packets[2].EndPageIndex <= tagsEndPage)
        {
            throw new InvalidDataException("Audio packets must not share a page with OpusTags (RFC 7845 §3).");
        }

        // Validate monotonically increasing granule positions across audio pages.
        long previousAudioGranule = 0L;
        for (int pIdx = firstAudioPageIndex; pIdx < pages.Count; pIdx++)
        {
            long g = pages[pIdx].Granule;
            if (g == -1L)
            {
                continue;
            }

            if (g <= previousAudioGranule)
            {
                throw new InvalidDataException(
                    $"Audio page {pIdx} granule is not strictly monotonic: prev={previousAudioGranule}, current={g}.");
            }

            previousAudioGranule = g;
        }

        List<byte[]> audioPackets = [];
        for (int i = 2; i < packets.Count; i++)
        {
            byte[] pkt = packets[i].Data;
            if (pkt.Length == 0)
            {
                throw new InvalidDataException($"Audio packet {i - 2} is empty (0 bytes).");
            }

            audioPackets.Add(pkt);
        }

        return new ParsedOggOpus(
            PageCount: pages.Count,
            SerialNumber: expectedSerial,
            PreSkip48k: preSkip48k,
            InputSampleRate: inputSampleRate,
            OutputGain: outputGain,
            FinalGranule: lastPage.Granule,
            VendorString: vendor,
            AudioPackets: audioPackets);
    }

    /// <summary>Decodes validated Ogg Opus audio packets via Concentus and trims pre-skip and RFC 7845 end granule.</summary>
    public static (short[] RawPostPreSkipSamples, short[] TrimmedSamples) DecodeWithConcentus(ParsedOggOpus parsed)
    {
        IOpusDecoder decoder = OpusCodecFactory.CreateDecoder(
            AudioDefaults.OpusSampleRateHz,
            AudioDefaults.OpusChannels);

        List<short> allDecoded = [];
        short[] frameBuf = new short[5760];
        foreach (byte[] packet in parsed.AudioPackets)
        {
            int decodedCount = decoder.Decode(packet, frameBuf, frameBuf.Length, decode_fec: false);
            for (int i = 0; i < decodedCount; i++)
            {
                allDecoded.Add(frameBuf[i]);
            }
        }

        int scale = AudioDefaults.OpusGranuleRateHz / AudioDefaults.OpusSampleRateHz;
        int preSkip16k = parsed.PreSkip48k / scale;
        int target16kSamples = (int)Math.Max(0L, (parsed.FinalGranule - parsed.PreSkip48k) / scale);

        short[] rawPostPreSkip = allDecoded.Count > preSkip16k
            ? allDecoded.Skip(preSkip16k).ToArray()
            : [];

        short[] trimmed = rawPostPreSkip.Length >= target16kSamples
            ? rawPostPreSkip[..target16kSamples]
            : rawPostPreSkip;

        return (rawPostPreSkip, trimmed);
    }

    /// <summary>Computes signal-to-noise ratio in dB allowing small codec group-delay alignment around nominal pre-skip.</summary>
    public static double ComputeAlignedSnrDb(ReadOnlySpan<short> original, ReadOnlySpan<short> decodedRawPostPreSkip)
    {
        const int margin = 320;
        if (original.Length <= margin * 2 || decodedRawPostPreSkip.Length <= margin * 2)
        {
            return double.NegativeInfinity;
        }

        double bestSnr = double.NegativeInfinity;
        for (int offset = -12; offset <= 12; offset++)
        {
            int count = Math.Min(original.Length - margin, decodedRawPostPreSkip.Length - offset - margin);
            if (count <= 0)
            {
                continue;
            }

            double signalPower = 0.0;
            double errorPower = 0.0;
            for (int i = margin; i < margin + count; i++)
            {
                int decIdx = i + offset;
                if (decIdx < 0 || decIdx >= decodedRawPostPreSkip.Length)
                {
                    continue;
                }

                double s = original[i];
                double d = decodedRawPostPreSkip[decIdx];
                signalPower += s * s;
                errorPower += (s - d) * (s - d);
            }

            if (signalPower > 0.0)
            {
                double snr = 10.0 * Math.Log10(signalPower / Math.Max(1.0, errorPower));
                if (snr > bestSnr)
                {
                    bestSnr = snr;
                }
            }
        }

        return bestSnr;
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

    private sealed record OggPage(
        byte Flags,
        bool IsContinuation,
        bool IsBos,
        bool IsEos,
        long Granule,
        uint Serial,
        uint Sequence,
        byte[] Lacing,
        byte[] Payload);
}
