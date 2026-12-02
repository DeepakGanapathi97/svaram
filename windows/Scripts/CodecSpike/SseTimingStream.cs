using System.Diagnostics;
using System.Text;
using Svaram.AI;

namespace CodecSpike;

/// <summary>Wraps an HTTP response stream to record the exact SSE time-to-first-nonempty-token without altering bytes.</summary>
internal sealed class SseTimingStream : Stream
{
    private readonly Stream _inner;
    private readonly long _startTimestamp;
    private readonly AttemptTiming _timing;
    private readonly List<byte> _lineBuffer = [];
    private bool _completedRecorded;

    public SseTimingStream(Stream inner, long startTimestamp, AttemptTiming timing)
    {
        _inner = inner;
        _startTimestamp = startTimestamp;
        _timing = timing;
    }

    public override bool CanRead => _inner.CanRead;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => _inner.Length;
    public override long Position
    {
        get => _inner.Position;
        set => throw new NotSupportedException();
    }

    public override void Flush() => _inner.Flush();

    public override int Read(byte[] buffer, int offset, int count)
    {
        int bytesRead = _inner.Read(buffer, offset, count);
        ProcessBytes(buffer.AsSpan(offset, bytesRead), bytesRead == 0);
        return bytesRead;
    }

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        int bytesRead = await _inner.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).ConfigureAwait(false);
        ProcessBytes(buffer.AsSpan(offset, bytesRead), bytesRead == 0);
        return bytesRead;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        int bytesRead = await _inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        ProcessBytes(buffer.Span[..bytesRead], bytesRead == 0);
        return bytesRead;
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        await _inner.DisposeAsync().ConfigureAwait(false);
        await base.DisposeAsync().ConfigureAwait(false);
    }

    private void ProcessBytes(ReadOnlySpan<byte> chunk, bool atEof)
    {
        for (int i = 0; i < chunk.Length; i++)
        {
            byte b = chunk[i];
            if (b == (byte)'\n')
            {
                InspectBufferedLine();
                _lineBuffer.Clear();
            }
            else if (b != (byte)'\r')
            {
                _lineBuffer.Add(b);
            }
        }

        if (atEof && !_completedRecorded)
        {
            if (_lineBuffer.Count > 0)
            {
                InspectBufferedLine();
                _lineBuffer.Clear();
            }

            _completedRecorded = true;
            _timing.StreamEndMs = Stopwatch.GetElapsedTime(_startTimestamp).TotalMilliseconds;
            _timing.Completed = true;
        }
    }

    private void InspectBufferedLine()
    {
        if (_timing.TtftMs.HasValue || _lineBuffer.Count == 0)
        {
            return;
        }

        string line = Encoding.UTF8.GetString(_lineBuffer.ToArray());
        if (!line.StartsWith("data:", StringComparison.Ordinal))
        {
            return;
        }

        string payload = line[5..].Trim();
        if (payload.Length == 0 || string.Equals(payload, "[DONE]", StringComparison.Ordinal))
        {
            return;
        }

        (_, string rawJoinedText, _) = GeminiStreamParser.ParseCandidatesAndUsage(payload);
        if (rawJoinedText.Length > 0)
        {
            _timing.TtftMs = Stopwatch.GetElapsedTime(_startTimestamp).TotalMilliseconds;
            _timing.SawSseToken = true;
        }
    }
}
