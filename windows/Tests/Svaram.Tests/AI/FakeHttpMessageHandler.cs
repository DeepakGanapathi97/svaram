using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Time.Testing;

namespace Svaram.Tests.AI;

/// <summary>Deterministic test <see cref="TimeProvider"/> wrapping <see cref="FakeTimeProvider"/> with active-timer awaiters.</summary>
internal sealed class TestTimeProvider : TimeProvider
{
    private readonly FakeTimeProvider _inner = new();
    private readonly Lock _gate = new();
    private readonly List<TrackedTimer> _activeTimers = [];
    private readonly List<(Func<TimeSpan, bool> Predicate, int RequiredCount, TaskCompletionSource Waiter)> _waiters = [];

    public override TimeZoneInfo LocalTimeZone => _inner.LocalTimeZone;

    public override long TimestampFrequency => _inner.TimestampFrequency;

    public override DateTimeOffset GetUtcNow() => _inner.GetUtcNow();

    public override long GetTimestamp() => _inner.GetTimestamp();

    public void SetUtcNow(DateTimeOffset value) => _inner.SetUtcNow(value);

    public void Advance(TimeSpan delta) => _inner.Advance(delta);

    public Task WaitForTimerAsync(TimeSpan expectedDueTime, CancellationToken cancellationToken = default) =>
        WaitForTimerCountAsync(due => due == expectedDueTime, expectedCount: 1, cancellationToken);

    public Task WaitForTimerAsync(Func<TimeSpan, bool> predicate, CancellationToken cancellationToken = default) =>
        WaitForTimerCountAsync(predicate, expectedCount: 1, cancellationToken);

    public Task WaitForTimerCountAsync(TimeSpan expectedDueTime, int expectedCount, CancellationToken cancellationToken = default) =>
        WaitForTimerCountAsync(due => due == expectedDueTime, expectedCount, cancellationToken);

    public Task WaitForTimerCountAsync(Func<TimeSpan, bool> predicate, int expectedCount, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentOutOfRangeException.ThrowIfLessThan(expectedCount, 1);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (CountMatchingActiveTimers(predicate) >= expectedCount)
            {
                return Task.CompletedTask;
            }

            TaskCompletionSource waiter = new(TaskCreationOptions.RunContinuationsAsynchronously);
            if (cancellationToken.CanBeCanceled)
            {
                CancellationTokenRegistration reg = cancellationToken.Register(() =>
                {
                    lock (_gate)
                    {
                        _waiters.RemoveAll(w => ReferenceEquals(w.Waiter, waiter));
                    }

                    waiter.TrySetCanceled(cancellationToken);
                });
                _ = waiter.Task.ContinueWith(
                    static (_, r) => ((CancellationTokenRegistration)r!).Dispose(),
                    reg,
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }

            _waiters.Add((predicate, expectedCount, waiter));
            return waiter.Task;
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        new TrackedTimer(this, callback, state, dueTime, period);

    private int CountMatchingActiveTimers(Func<TimeSpan, bool> predicate)
    {
        int count = 0;
        foreach (TrackedTimer timer in _activeTimers)
        {
            if (timer.IsActive && predicate(timer.DueTime))
            {
                count++;
            }
        }

        return count;
    }

    private void OnTimerChanged(TrackedTimer timer, TimeSpan dueTime, TimeSpan period, bool alreadyFired)
    {
        List<TaskCompletionSource>? toNotify = null;
        lock (_gate)
        {
            if (dueTime == Timeout.InfiniteTimeSpan || alreadyFired)
            {
                timer.IsActive = false;
                _activeTimers.Remove(timer);
            }
            else
            {
                timer.DueTime = dueTime;
                timer.Period = period;
                timer.IsActive = true;
                if (!_activeTimers.Contains(timer))
                {
                    _activeTimers.Add(timer);
                }
            }

            if (dueTime != Timeout.InfiniteTimeSpan && _waiters.Count > 0)
            {
                for (int i = _waiters.Count - 1; i >= 0; i--)
                {
                    if (CountMatchingActiveTimers(_waiters[i].Predicate) >= _waiters[i].RequiredCount)
                    {
                        toNotify ??= [];
                        toNotify.Add(_waiters[i].Waiter);
                        _waiters.RemoveAt(i);
                    }
                }
            }
        }

        if (toNotify is not null)
        {
            foreach (TaskCompletionSource waiter in toNotify)
            {
                waiter.TrySetResult();
            }
        }
    }

    private void OnTimerTicked(TrackedTimer timer)
    {
        lock (_gate)
        {
            timer.HasFired = true;
            if (timer.Period == Timeout.InfiniteTimeSpan)
            {
                timer.IsActive = false;
                _activeTimers.Remove(timer);
            }
        }
    }

    private void OnTimerDisposed(TrackedTimer timer)
    {
        lock (_gate)
        {
            timer.IsActive = false;
            _activeTimers.Remove(timer);
        }
    }

    private sealed class TrackedTimer : ITimer
    {
        private readonly TestTimeProvider _provider;
        private readonly TimerCallback _callback;
        private readonly ITimer _innerTimer;

        public TrackedTimer(
            TestTimeProvider provider,
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period)
        {
            _provider = provider;
            _callback = callback;
            DueTime = dueTime;
            Period = period;
            _innerTimer = provider._inner.CreateTimer(OnTick, state, dueTime, period);
            provider.OnTimerChanged(this, dueTime, period, HasFired);
        }

        public TimeSpan DueTime { get; set; }

        public TimeSpan Period { get; set; }

        public bool IsActive { get; set; }

        public bool HasFired { get; set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (_provider._gate)
            {
                HasFired = false;
            }

            bool changed = _innerTimer.Change(dueTime, period);
            if (changed)
            {
                _provider.OnTimerChanged(this, dueTime, period, HasFired);
            }

            return changed;
        }

        public void Dispose()
        {
            _provider.OnTimerDisposed(this);
            _innerTimer.Dispose();
        }

        public ValueTask DisposeAsync()
        {
            _provider.OnTimerDisposed(this);
            return _innerTimer.DisposeAsync();
        }

        private void OnTick(object? state)
        {
            _provider.OnTimerTicked(this);
            _callback(state);
        }
    }
}

/// <summary>Captures an outgoing HTTP request made through <see cref="FakeHttpMessageHandler"/>.</summary>
internal sealed record RecordedHttpRequest(
    int Index,
    HttpMethod Method,
    Uri? RequestUri,
    Dictionary<string, string[]> Headers,
    Dictionary<string, string[]> ContentHeaders,
    byte[]? BodyBytes)
{
    public string BodyText => BodyBytes is null ? string.Empty : Encoding.UTF8.GetString(BodyBytes);

    public string? TryGetHeader(string name) =>
        Headers.TryGetValue(name, out string[]? values) && values.Length > 0
            ? string.Join(", ", values)
            : ContentHeaders.TryGetValue(name, out string[]? contentValues) && contentValues.Length > 0
                ? string.Join(", ", contentValues)
                : null;
}

/// <summary>Represents a scripted response chunk with an optional simulated delay via <see cref="TimeProvider"/>.</summary>
internal sealed record ScriptedStreamChunk(byte[] Bytes, TimeSpan Delay = default, Action? OnConsumed = null);

/// <summary>Represents a scripted HTTP outcome for a single request in <see cref="FakeHttpMessageHandler"/>.</summary>
internal sealed class ScriptedHttpResponse
{
    public TimeSpan InitialDelay { get; init; }

    public HttpStatusCode StatusCode { get; init; } = HttpStatusCode.OK;

    public string ContentType { get; init; } = "application/json";

    public Dictionary<string, string> ExtraHeaders { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<ScriptedStreamChunk> Chunks { get; init; } = [];

    public Exception? ThrowBeforeResponse { get; init; }

    public Exception? ThrowMidStream { get; init; }

    public bool HangForever { get; init; }

    public int? ThrowMidStreamAfterChunkCount { get; init; }

    public Action<RecordedHttpRequest>? OnRequestReceived { get; init; }

    public Action? OnResponseDisposed { get; init; }

    public static ScriptedHttpResponse Json(
        HttpStatusCode statusCode,
        string jsonBody,
        TimeSpan initialDelay = default,
        Dictionary<string, string>? extraHeaders = null) =>
        new()
        {
            StatusCode = statusCode,
            ContentType = "application/json",
            InitialDelay = initialDelay,
            ExtraHeaders = extraHeaders ?? new(StringComparer.OrdinalIgnoreCase),
            Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes(jsonBody))],
        };

    public static ScriptedHttpResponse Sse(
        IReadOnlyList<ScriptedStreamChunk> chunks,
        HttpStatusCode statusCode = HttpStatusCode.OK,
        TimeSpan initialDelay = default,
        Dictionary<string, string>? extraHeaders = null) =>
        new()
        {
            StatusCode = statusCode,
            ContentType = "text/event-stream; charset=utf-8",
            InitialDelay = initialDelay,
            ExtraHeaders = extraHeaders ?? new(StringComparer.OrdinalIgnoreCase),
            Chunks = chunks,
        };

    public static ScriptedHttpResponse FromException(
        Exception exception,
        TimeSpan initialDelay = default) =>
        new()
        {
            InitialDelay = initialDelay,
            ThrowBeforeResponse = exception,
        };
}

/// <summary>Fake <see cref="HttpMessageHandler"/> driven deterministically by <see cref="TimeProvider"/> for isolated tests.</summary>
internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly TimeProvider _timeProvider;
    private readonly Func<int, RecordedHttpRequest, CancellationToken, Task<ScriptedHttpResponse>> _responder;
    private readonly ConcurrentQueue<RecordedHttpRequest> _requests = new();
    private int _requestCount;
    private int _activeRequests;
    private int _disposedCount;
    private int _disposedResponseCount;

    public FakeHttpMessageHandler(
        TimeProvider timeProvider,
        Func<int, RecordedHttpRequest, ScriptedHttpResponse> responder)
        : this(timeProvider, (index, req, _) => Task.FromResult(responder(index, req)))
    {
    }

    public FakeHttpMessageHandler(
        TimeProvider timeProvider,
        Func<int, RecordedHttpRequest, CancellationToken, Task<ScriptedHttpResponse>> responder)
    {
        _timeProvider = timeProvider;
        _responder = responder;
    }

    public IReadOnlyList<RecordedHttpRequest> RecordedRequests => _requests.ToArray();

    public int RequestCount => Volatile.Read(ref _requestCount);

    public int ActiveRequests => Volatile.Read(ref _activeRequests);

    public bool IsDisposed => Volatile.Read(ref _disposedCount) > 0;

    public int DisposedResponseCount => Volatile.Read(ref _disposedResponseCount);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        int index = Interlocked.Increment(ref _requestCount);
        Interlocked.Increment(ref _activeRequests);
        try
        {
            byte[]? bodyBytes = request.Content is not null
                ? await request.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false)
                : null;

            Dictionary<string, string[]> headers = new(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, IEnumerable<string>> h in request.Headers)
            {
                headers[h.Key] = h.Value.ToArray();
            }

            Dictionary<string, string[]> contentHeaders = new(StringComparer.OrdinalIgnoreCase);
            if (request.Content is not null)
            {
                foreach (KeyValuePair<string, IEnumerable<string>> h in request.Content.Headers)
                {
                    contentHeaders[h.Key] = h.Value.ToArray();
                }
            }

            RecordedHttpRequest recorded = new(
                index,
                request.Method,
                request.RequestUri,
                headers,
                contentHeaders,
                bodyBytes);
            _requests.Enqueue(recorded);

            ScriptedHttpResponse scripted = await _responder(index, recorded, cancellationToken).ConfigureAwait(false);
            scripted.OnRequestReceived?.Invoke(recorded);

            if (scripted.HangForever)
            {
                TaskCompletionSource tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
                using CancellationTokenRegistration reg = cancellationToken.Register(static s => ((TaskCompletionSource)s!).TrySetCanceled(), tcs);
                await tcs.Task.ConfigureAwait(false);
            }

            if (scripted.InitialDelay > TimeSpan.Zero)
            {
                await Task.Delay(scripted.InitialDelay, _timeProvider, cancellationToken).ConfigureAwait(false);
            }

            if (scripted.ThrowBeforeResponse is not null)
            {
                throw scripted.ThrowBeforeResponse;
            }

            ScriptedStreamContent content = new(
                scripted.Chunks,
                _timeProvider,
                scripted.ThrowMidStream,
                scripted.ThrowMidStreamAfterChunkCount,
                () => Interlocked.Decrement(ref _activeRequests));

            if (!string.IsNullOrEmpty(scripted.ContentType))
            {
                content.Headers.ContentType = MediaTypeHeaderValue.Parse(scripted.ContentType);
            }

            TrackedHttpResponseMessage response = new(
                scripted.StatusCode,
                content,
                request,
                () =>
                {
                    Interlocked.Increment(ref _disposedResponseCount);
                    scripted.OnResponseDisposed?.Invoke();
                });

            foreach (KeyValuePair<string, string> pair in scripted.ExtraHeaders)
            {
                response.Headers.TryAddWithoutValidation(pair.Key, pair.Value);
            }

            return response;
        }
        catch
        {
            Interlocked.Decrement(ref _activeRequests);
            throw;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Interlocked.Increment(ref _disposedCount);
        }

        base.Dispose(disposing);
    }

    private sealed class TrackedHttpResponseMessage : HttpResponseMessage
    {
        private readonly Action _onDisposed;
        private int _disposed;

        public TrackedHttpResponseMessage(
            HttpStatusCode statusCode,
            HttpContent content,
            HttpRequestMessage request,
            Action onDisposed)
            : base(statusCode)
        {
            Content = content;
            RequestMessage = request;
            _onDisposed = onDisposed;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                _onDisposed();
            }

            base.Dispose(disposing);
        }
    }

    private sealed class ScriptedStreamContent : HttpContent
    {
        private readonly IReadOnlyList<ScriptedStreamChunk> _chunks;
        private readonly TimeProvider _timeProvider;
        private readonly Exception? _throwMidStream;
        private readonly int? _throwAfterChunks;
        private readonly Action _onStreamFinished;
        private int _finished;

        public ScriptedStreamContent(
            IReadOnlyList<ScriptedStreamChunk> chunks,
            TimeProvider timeProvider,
            Exception? throwMidStream,
            int? throwAfterChunks,
            Action onStreamFinished)
        {
            _chunks = chunks;
            _timeProvider = timeProvider;
            _throwMidStream = throwMidStream;
            _throwAfterChunks = throwAfterChunks;
            _onStreamFinished = onStreamFinished;
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
        {
            for (int i = 0; i < _chunks.Count; i++)
            {
                if (_throwAfterChunks == i && _throwMidStream is not null)
                {
                    throw _throwMidStream;
                }

                ScriptedStreamChunk chunk = _chunks[i];
                if (chunk.Delay > TimeSpan.Zero)
                {
                    await Task.Delay(chunk.Delay, _timeProvider, cancellationToken).ConfigureAwait(false);
                }

                if (chunk.Bytes.Length > 0)
                {
                    await stream.WriteAsync(chunk.Bytes, cancellationToken).ConfigureAwait(false);
                    await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                }

                chunk.OnConsumed?.Invoke();
            }

            if (_throwMidStream is not null && (_throwAfterChunks is null || _throwAfterChunks >= _chunks.Count))
            {
                throw _throwMidStream;
            }
        }

        protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken) =>
            Task.FromResult<Stream>(new ChunkedReadStream(_chunks, _timeProvider, _throwMidStream, _throwAfterChunks, MarkFinished));

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                MarkFinished();
            }

            base.Dispose(disposing);
        }

        private void MarkFinished()
        {
            if (Interlocked.Exchange(ref _finished, 1) == 0)
            {
                _onStreamFinished();
            }
        }
    }

    private sealed class ChunkedReadStream : Stream
    {
        private readonly IReadOnlyList<ScriptedStreamChunk> _chunks;
        private readonly TimeProvider _timeProvider;
        private readonly Exception? _throwMidStream;
        private readonly int? _throwAfterChunks;
        private readonly Action _onClosed;
        private int _chunkIndex;
        private int _chunkOffset;
        private int _closed;

        public ChunkedReadStream(
            IReadOnlyList<ScriptedStreamChunk> chunks,
            TimeProvider timeProvider,
            Exception? throwMidStream,
            int? throwAfterChunks,
            Action onClosed)
        {
            _chunks = chunks;
            _timeProvider = timeProvider;
            _throwMidStream = throwMidStream;
            _throwAfterChunks = throwAfterChunks;
            _onClosed = onClosed;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            while (_chunkIndex < _chunks.Count)
            {
                if (_chunkOffset == 0 && _throwAfterChunks == _chunkIndex && _throwMidStream is not null)
                {
                    throw _throwMidStream;
                }

                ScriptedStreamChunk current = _chunks[_chunkIndex];
                if (_chunkOffset == 0 && current.Delay > TimeSpan.Zero)
                {
                    await Task.Delay(current.Delay, _timeProvider, cancellationToken).ConfigureAwait(false);
                }

                if (_chunkOffset < current.Bytes.Length)
                {
                    int toCopy = Math.Min(buffer.Length, current.Bytes.Length - _chunkOffset);
                    current.Bytes.AsSpan(_chunkOffset, toCopy).CopyTo(buffer.Span);
                    _chunkOffset += toCopy;
                    if (_chunkOffset >= current.Bytes.Length)
                    {
                        _chunkIndex++;
                        _chunkOffset = 0;
                        current.OnConsumed?.Invoke();
                    }

                    return toCopy;
                }

                _chunkIndex++;
                _chunkOffset = 0;
                current.OnConsumed?.Invoke();
            }

            if (_throwMidStream is not null && (_throwAfterChunks is null || _throwAfterChunks >= _chunks.Count))
            {
                throw _throwMidStream;
            }

            return 0;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing && Interlocked.Exchange(ref _closed, 1) == 0)
            {
                _onClosed();
            }

            base.Dispose(disposing);
        }
    }
}
