using System.Net;

namespace CodecSpike;

/// <summary>Wraps an HTTP response content instance to expose an <see cref="SseTimingStream"/> on read.</summary>
internal sealed class TimingHttpContent : HttpContent
{
    private readonly HttpContent _inner;
    private readonly long _startTimestamp;
    private readonly AttemptTiming _timing;

    public TimingHttpContent(HttpContent inner, long startTimestamp, AttemptTiming timing)
    {
        _inner = inner;
        _startTimestamp = startTimestamp;
        _timing = timing;

        foreach (KeyValuePair<string, IEnumerable<string>> header in inner.Headers)
        {
            Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
    }

    protected override async Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken)
    {
        Stream innerStream = await _inner.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return new SseTimingStream(innerStream, _startTimestamp, _timing);
    }

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
        _inner.CopyToAsync(stream, context);

    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }
}
