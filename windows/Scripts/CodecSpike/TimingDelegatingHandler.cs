using System.Diagnostics;
using System.Net;
using Svaram.AI;

namespace CodecSpike;

/// <summary>Thread-safe collector for HTTP attempt timings observed across primary, backup, and retry pools.</summary>
internal sealed class AttemptRecorder
{
    private readonly Lock _sync = new();
    private readonly List<AttemptTiming> _attempts = [];

    public AttemptTiming CreateAttempt(long jsonBodyBytes)
    {
        lock (_sync)
        {
            AttemptTiming entry = new(_attempts.Count + 1, jsonBodyBytes);
            _attempts.Add(entry);
            return entry;
        }
    }

    public IReadOnlyList<AttemptTiming> SnapshotAndClear()
    {
        lock (_sync)
        {
            List<AttemptTiming> copy = [.. _attempts];
            _attempts.Clear();
            return copy;
        }
    }
}

/// <summary>Records request upload byte counts, TTFB, and SSE TTFT for every compose request.</summary>
internal sealed class TimingDelegatingHandler : DelegatingHandler
{
    private readonly AttemptRecorder _recorder;

    public TimingDelegatingHandler(HttpMessageHandler innerHandler, AttemptRecorder recorder)
        : base(innerHandler)
    {
        _recorder = recorder;
    }

    public static SocketsHttpHandler CreateSocketsHandler() => new()
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        EnableMultipleHttp2Connections = true,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
    };

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        long bodyBytes = request.Content?.Headers.ContentLength ?? 0;
        long startTs = Stopwatch.GetTimestamp();
        AttemptTiming? timing = request.Method == HttpMethod.Post
            ? _recorder.CreateAttempt(bodyBytes)
            : null;

        HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (timing is not null)
        {
            timing.TtfbMs = Stopwatch.GetElapsedTime(startTs).TotalMilliseconds;
            timing.HttpStatusCode = (int)response.StatusCode;
            if (response.Headers.TryGetValues(ComposeClient.PromptVersionHeaderName, out IEnumerable<string>? values))
            {
                timing.PromptVersion = values.FirstOrDefault();
            }

            if (response.Content is not null)
            {
                response.Content = new TimingHttpContent(response.Content, startTs, timing);
            }
        }

        return response;
    }
}
