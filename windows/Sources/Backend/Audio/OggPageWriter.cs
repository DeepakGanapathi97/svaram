using System.Buffers;
using System.Buffers.Binary;

namespace Svaram.Audio;

/// <summary>Writes RFC 3533 Ogg pages with segment lacing, continuation flags, granule tracking, and polynomial 0x04C11DB7 CRC-32.</summary>
internal sealed class OggPageWriter
{
    private const int MaxPageSegments = 255;
    private const int OggHeaderFixedBytes = 27;
    private const byte FlagContinuation = 0x01;
    private const byte FlagBeginningOfStream = 0x02;
    private const byte FlagEndOfStream = 0x04;
    private const uint OggCrcPolynomial = 0x04C11DB7u;

    private static readonly uint[] OggCrcTable = BuildOggCrcTable();

    private readonly uint _serialNumber;
    private readonly ArrayBufferWriter<byte> _output;
    private readonly ArrayBufferWriter<byte> _pagePayload = new(4096);
    private readonly byte[] _segments = new byte[MaxPageSegments];

    private int _segmentCount;
    private bool _pageContinuation;
    private bool _pageHasCompletedPacket;
    private long _pageGranule = -1L;
    private uint _sequenceNumber;

    /// <summary>Initializes an Ogg page writer for a single logical bitstream with the specified serial number.</summary>
    public OggPageWriter(uint serialNumber, int estimatedCapacity = 4096)
    {
        _serialNumber = serialNumber;
        _output = new ArrayBufferWriter<byte>(Math.Max(256, estimatedCapacity));
    }

    private static ReadOnlySpan<byte> OggCapturePattern => "OggS"u8;

    /// <summary>Appends a packet using RFC 3533 lacing, spilling across pages with continuation flags when needed.</summary>
    public void WritePacket(
        ReadOnlySpan<byte> packet,
        long granulePosition,
        bool flushPageAfter,
        bool isEndOfStream)
    {
        int totalSegmentsNeeded = (packet.Length / 255) + 1;
        int byteOffset = 0;

        for (int segIdx = 0; segIdx < totalSegmentsNeeded; segIdx++)
        {
            if (_segmentCount == MaxPageSegments)
            {
                FlushPage(isEndOfStream: false);
                if (segIdx > 0)
                {
                    _pageContinuation = true;
                }
            }

            bool isLastSegment = segIdx == totalSegmentsNeeded - 1;
            byte lace = isLastSegment ? (byte)(packet.Length - byteOffset) : (byte)255;
            _segments[_segmentCount++] = lace;
            if (lace > 0)
            {
                Span<byte> dest = _pagePayload.GetSpan(lace);
                packet.Slice(byteOffset, lace).CopyTo(dest);
                _pagePayload.Advance(lace);
                byteOffset += lace;
            }

            if (isLastSegment)
            {
                _pageHasCompletedPacket = true;
                _pageGranule = granulePosition;
            }
        }

        if (flushPageAfter || isEndOfStream)
        {
            FlushPage(isEndOfStream);
        }
    }

    /// <summary>Flushes any buffered segments and payload into a CRC-checksummed Ogg page.</summary>
    public void FlushPage(bool isEndOfStream)
    {
        if (_segmentCount == 0 && _pagePayload.WrittenCount == 0)
        {
            return;
        }

        int payloadLen = _pagePayload.WrittenCount;
        int headerLen = OggHeaderFixedBytes + _segmentCount;
        int pageLen = headerLen + payloadLen;

        Span<byte> pageSpan = _output.GetSpan(pageLen)[..pageLen];

        OggCapturePattern.CopyTo(pageSpan[..4]);
        pageSpan[4] = 0x00;

        byte flags = 0x00;
        if (_pageContinuation)
        {
            flags |= FlagContinuation;
        }

        if (_sequenceNumber == 0)
        {
            flags |= FlagBeginningOfStream;
        }

        if (isEndOfStream)
        {
            flags |= FlagEndOfStream;
        }

        pageSpan[5] = flags;
        long granule = _pageHasCompletedPacket ? _pageGranule : -1L;
        BinaryPrimitives.WriteInt64LittleEndian(pageSpan.Slice(6, 8), granule);
        BinaryPrimitives.WriteUInt32LittleEndian(pageSpan.Slice(14, 4), _serialNumber);
        BinaryPrimitives.WriteUInt32LittleEndian(pageSpan.Slice(18, 4), _sequenceNumber);
        pageSpan.Slice(22, 4).Clear();
        pageSpan[26] = (byte)_segmentCount;
        _segments.AsSpan(0, _segmentCount).CopyTo(pageSpan.Slice(OggHeaderFixedBytes, _segmentCount));

        if (payloadLen > 0)
        {
            _pagePayload.WrittenSpan.CopyTo(pageSpan.Slice(headerLen, payloadLen));
        }

        uint crc = ComputeOggCrc(pageSpan);
        BinaryPrimitives.WriteUInt32LittleEndian(pageSpan.Slice(22, 4), crc);
        _output.Advance(pageLen);

        _sequenceNumber++;
        _segmentCount = 0;
        _pagePayload.ResetWrittenCount();
        _pageContinuation = false;
        _pageHasCompletedPacket = false;
        _pageGranule = -1L;
    }

    /// <summary>Returns the complete Ogg stream bytes written so far.</summary>
    public byte[] ToArray() => _output.WrittenSpan.ToArray();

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
        uint[] table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint r = i << 24;
            for (int j = 0; j < 8; j++)
            {
                r = (r & 0x80000000u) != 0 ? (r << 1) ^ OggCrcPolynomial : (r << 1);
            }

            table[i] = r;
        }

        return table;
    }
}
