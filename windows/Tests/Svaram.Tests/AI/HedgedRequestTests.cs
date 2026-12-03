using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using Svaram.AI;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Ports HedgedRequestTests, DirectGeminiHeaderTests, RetryTimingFindingsTests, and concurrency/disposal edge cases.</summary>
public sealed class HedgedRequestTests
{
    private const string TestApiKey = "AIzaHedgedTestKey0001";
    private static readonly byte[] SpeechWav = GeminiClientTests.MakeSyntheticWav(32_000);

    /// <summary>Ports HedgedRequestTests.slowPrimaryIsHedged.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "HedgedRequestTests.slowPrimaryIsHedged")]
    public async Task SlowPrimaryTriggersOneBackupAndFasterAnswerWins()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        int disposedResponses = 0;
        TaskCompletionSource primaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using FakeHttpMessageHandler handler = new(time, (index, _) => index == 1
            ? new ScriptedHttpResponse
            {
                InitialDelay = TimeSpan.FromSeconds(2.0),
                StatusCode = HttpStatusCode.OK,
                ContentType = "application/json",
                Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes(GeminiClientTests.MakeGeminiCandidateJson("slow answer")))],
                OnRequestReceived = _ => primaryArrived.TrySetResult(),
                OnResponseDisposed = () => Interlocked.Increment(ref disposedResponses),
            }
            : ScriptedHttpResponse.Json(HttpStatusCode.OK, GeminiClientTests.MakeGeminiCandidateJson("fast answer")));

        HedgePolicy policy = new(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5, outputTokensPerSecond: 150);
        using GeminiClient client = new(primaryHandler: handler, hedgePolicy: policy, timeProvider: time);

        DateTimeOffset start = time.GetUtcNow();
        Task<GeminiDictationResult> task = client.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, skipPolishing: true, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await primaryArrived.Task.WaitAsync(ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(2.0), ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        time.Advance(TimeSpan.FromSeconds(0.2));

        GeminiDictationResult result = await task;
        Assert.Contains("fast answer", result.StructuredOutput, StringComparison.Ordinal);
        Assert.True((time.GetUtcNow() - start) < TimeSpan.FromSeconds(1.5));
        Assert.Equal(2, handler.RequestCount);
        Assert.Equal(0, disposedResponses);
    }

    /// <summary>Ports HedgedRequestTests.fastPrimaryIsNotHedged.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "HedgedRequestTests.fastPrimaryIsNotHedged")]
    public async Task FastPrimaryNeverSendsBackup()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();

        using FakeHttpMessageHandler handler = new(time, (_, _) =>
            ScriptedHttpResponse.Json(HttpStatusCode.OK, GeminiClientTests.MakeGeminiCandidateJson("only answer")));

        HedgePolicy policy = new(firstTokenDelaySeconds: 0.3, completionGraceSeconds: 5, outputTokensPerSecond: 150);
        using GeminiClient client = new(primaryHandler: handler, hedgePolicy: policy, timeProvider: time);

        GeminiDictationResult result = await client.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, skipPolishing: true, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        Assert.Contains("only answer", result.StructuredOutput, StringComparison.Ordinal);

        time.Advance(TimeSpan.FromMilliseconds(500));
        await Task.Yield();
        Assert.Equal(1, handler.RequestCount);
    }

    /// <summary>Ports HedgedRequestTests.clientErrorIsNotHedged.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "HedgedRequestTests.clientErrorIsNotHedged")]
    public async Task ClientErrorOnFirstRequestIsNotHedged()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();

        using FakeHttpMessageHandler handler = new(time, (_, _) =>
            ScriptedHttpResponse.Json(HttpStatusCode.BadRequest, """{"error":{"message":"bad request","status":"INVALID_ARGUMENT"}}"""));

        HedgePolicy policy = new(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5, outputTokensPerSecond: 150);
        using GeminiClient client = new(primaryHandler: handler, hedgePolicy: policy, timeProvider: time);

        await Assert.ThrowsAsync<GeminiServiceException>(() =>
            client.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, skipPolishing: true, appContext: ActiveAppContext.Empty, cancellationToken: ct));

        time.Advance(TimeSpan.FromMilliseconds(400));
        await Task.Yield();
        Assert.Equal(1, handler.RequestCount);
    }

    /// <summary>Ports HedgedRequestTests.backupUsesSeparateSession and verifies separate handler pool receives the backup request.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "HedgedRequestTests.backupUsesSeparateSession")]
    public async Task BackupRequestUsesSeparateHandlerPool()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        TaskCompletionSource primaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using FakeHttpMessageHandler primary = new(time, (_, _) => new ScriptedHttpResponse
        {
            InitialDelay = TimeSpan.FromSeconds(3.0),
            StatusCode = HttpStatusCode.OK,
            ContentType = "application/json",
            Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes(GeminiClientTests.MakeGeminiCandidateJson("stalled connection")))],
            OnRequestReceived = _ => primaryArrived.TrySetResult(),
        });
        using FakeHttpMessageHandler backup = new(time, (_, _) =>
            ScriptedHttpResponse.Json(HttpStatusCode.OK, GeminiClientTests.MakeGeminiCandidateJson("fresh connection")));

        HedgePolicy policy = new(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5, outputTokensPerSecond: 150);
        using GeminiClient client = new(primaryHandler: primary, backupHandler: backup, hedgePolicy: policy, timeProvider: time);

        DateTimeOffset start = time.GetUtcNow();
        Task<GeminiDictationResult> task = client.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, skipPolishing: true, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await primaryArrived.Task.WaitAsync(ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(3.0), ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        time.Advance(TimeSpan.FromSeconds(0.2));

        GeminiDictationResult result = await task;
        Assert.Contains("fresh connection", result.StructuredOutput, StringComparison.Ordinal);
        Assert.True((time.GetUtcNow() - start) < TimeSpan.FromSeconds(1.5));
        Assert.Equal(1, primary.RequestCount);
        Assert.Equal(1, backup.RequestCount);
    }

    /// <summary>Ports HedgedRequestTests.doubleStallHitsDeadline.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "HedgedRequestTests.doubleStallHitsDeadline")]
    public async Task DoubleStallHitsDeadlineCancelsBothAndRetriesOnceOnFreshHandler()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        int totalAttempts = 0;
        TaskCompletionSource primaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource backupArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using FakeHttpMessageHandler primaryHandler = new(time, (_, _) =>
        {
            Interlocked.Increment(ref totalAttempts);
            return new ScriptedHttpResponse
            {
                InitialDelay = TimeSpan.FromSeconds(6.0),
                StatusCode = HttpStatusCode.OK,
                ContentType = "application/json",
                Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes(GeminiClientTests.MakeGeminiCandidateJson("stalled")))],
                OnRequestReceived = _ => primaryArrived.TrySetResult(),
            };
        });
        using FakeHttpMessageHandler backupHandler = new(time, (_, _) =>
        {
            Interlocked.Increment(ref totalAttempts);
            return new ScriptedHttpResponse
            {
                InitialDelay = TimeSpan.FromSeconds(6.0),
                StatusCode = HttpStatusCode.OK,
                ContentType = "application/json",
                Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes(GeminiClientTests.MakeGeminiCandidateJson("stalled backup")))],
                OnRequestReceived = _ => backupArrived.TrySetResult(),
            };
        });
        List<FakeHttpMessageHandler> freshHandlers = [];

        HedgePolicy policy = new(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5, outputTokensPerSecond: 150, stallDeadlineSeconds: 0.6);
        using GeminiClient client = new(
            primaryHandler: primaryHandler,
            backupHandler: backupHandler,
            freshHandlerFactory: () =>
            {
                FakeHttpMessageHandler h = new(time, (_, _) =>
                {
                    Interlocked.Increment(ref totalAttempts);
                    return ScriptedHttpResponse.Json(HttpStatusCode.OK, GeminiClientTests.MakeGeminiCandidateJson("recovered"));
                });
                freshHandlers.Add(h);
                return h;
            },
            hedgePolicy: policy,
            timeProvider: time);

        DateTimeOffset start = time.GetUtcNow();
        Task<GeminiDictationResult> task = client.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, skipPolishing: true, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await primaryArrived.Task.WaitAsync(ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(6.0), ct);
        await time.WaitForTimerAsync(d => d > TimeSpan.FromSeconds(1.2) && d < TimeSpan.FromSeconds(1.3), ct);
        time.Advance(TimeSpan.FromSeconds(0.2));

        await backupArrived.Task.WaitAsync(ct);
        await time.WaitForTimerCountAsync(TimeSpan.FromSeconds(6.0), expectedCount: 2, ct);
        time.Advance(TimeSpan.FromSeconds(1.1)); // 0.2 + 1.1 = 1.3s > 0.6 + 64044/100000 (1.24044s)

        await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.6), ct);
        time.Advance(TimeSpan.FromSeconds(0.6));

        GeminiDictationResult result = await task;
        Assert.Contains("recovered", result.StructuredOutput, StringComparison.Ordinal);
        Assert.True((time.GetUtcNow() - start) < TimeSpan.FromSeconds(2.5));
        Assert.Equal(3, totalAttempts);
        Assert.Single(freshHandlers);
        Assert.True(freshHandlers[0].IsDisposed);
    }

    /// <summary>Ports HedgedRequestTests.winningBackupBecomesPrimary and verifies losing primary/backup pools are disposed when factory owns them.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "HedgedRequestTests.winningBackupBecomesPrimary")]
    public async Task WinningBackupPoolBecomesPrimaryAndStalledOwnedPrimaryIsDisposed()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        List<FakeHttpMessageHandler> createdFreshHandlers = [];
        int backupRequests = 0;
        TaskCompletionSource initialPrimaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using FakeHttpMessageHandler initialPrimary = new(time, (_, _) => new ScriptedHttpResponse
        {
            InitialDelay = TimeSpan.FromSeconds(3.0),
            StatusCode = HttpStatusCode.OK,
            ContentType = "application/json",
            Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes(GeminiClientTests.MakeGeminiCandidateJson("slow pool")))],
            OnRequestReceived = _ => initialPrimaryArrived.TrySetResult(),
        });

        FakeHttpMessageHandler CreateFreshBackup()
        {
            FakeHttpMessageHandler h = new(time, (_, _) =>
            {
                Interlocked.Increment(ref backupRequests);
                return ScriptedHttpResponse.Json(HttpStatusCode.OK, GeminiClientTests.MakeGeminiCandidateJson("fresh pool"));
            });
            createdFreshHandlers.Add(h);
            return h;
        }

        HedgePolicy policy = new(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5, outputTokensPerSecond: 150);
        using (GeminiClient client = new(
            primaryHandler: initialPrimary,
            freshHandlerFactory: CreateFreshBackup,
            hedgePolicy: policy,
            timeProvider: time))
        {
            Task<GeminiDictationResult> task1 = client.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, skipPolishing: true, appContext: ActiveAppContext.Empty, cancellationToken: ct);
            await initialPrimaryArrived.Task.WaitAsync(ct);
            await time.WaitForTimerAsync(TimeSpan.FromSeconds(3.0), ct);
            await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
            time.Advance(TimeSpan.FromSeconds(0.2));
            GeminiDictationResult res1 = await task1;
            Assert.Contains("fresh pool", res1.StructuredOutput, StringComparison.Ordinal);

            // Second call must go straight to the promoted backup pool without touching initialPrimary.
            GeminiDictationResult res2 = await client.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, skipPolishing: true, appContext: ActiveAppContext.Empty, cancellationToken: ct);
            Assert.Contains("fresh pool", res2.StructuredOutput, StringComparison.Ordinal);

            Assert.Equal(1, initialPrimary.RequestCount);
            Assert.Equal(2, backupRequests);
            Assert.Single(createdFreshHandlers);
            Assert.False(createdFreshHandlers[0].IsDisposed);
        }

        Assert.True(createdFreshHandlers[0].IsDisposed);

        // Verify pre-configured backup handler is promoted and replaced by freshHandlerFactory when it wins.
        TestTimeProvider promoTime = new();
        TaskCompletionSource seededPrimaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int replacedBackupCalls = 0;
        using FakeHttpMessageHandler seededPrimary = new(promoTime, (_, _) => new ScriptedHttpResponse
        {
            InitialDelay = TimeSpan.FromSeconds(3.0),
            StatusCode = HttpStatusCode.OK,
            ContentType = "application/json",
            Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes(GeminiClientTests.MakeGeminiCandidateJson("slow seeded")))],
            OnRequestReceived = _ => seededPrimaryArrived.TrySetResult(),
        });
        using FakeHttpMessageHandler seededBackup = new(promoTime, (_, _) =>
            ScriptedHttpResponse.Json(HttpStatusCode.OK, GeminiClientTests.MakeGeminiCandidateJson("promoted seeded backup")));
        FakeHttpMessageHandler? replacementBackup = null;
        using GeminiClient seededClient = new(
            primaryHandler: seededPrimary,
            backupHandler: seededBackup,
            freshHandlerFactory: () =>
            {
                replacementBackup = new FakeHttpMessageHandler(promoTime, (_, _) =>
                {
                    Interlocked.Increment(ref replacedBackupCalls);
                    return ScriptedHttpResponse.Json(HttpStatusCode.OK, GeminiClientTests.MakeGeminiCandidateJson("replacement"));
                });
                return replacementBackup;
            },
            hedgePolicy: policy,
            timeProvider: promoTime);

        Task<GeminiDictationResult> promoTask = seededClient.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await seededPrimaryArrived.Task.WaitAsync(ct);
        await promoTime.WaitForTimerAsync(TimeSpan.FromSeconds(3.0), ct);
        await promoTime.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        promoTime.Advance(TimeSpan.FromSeconds(0.2));
        Assert.Equal("promoted seeded backup", (await promoTask).StructuredOutput);
        Assert.NotNull(replacementBackup);
        Assert.Equal(0, replacedBackupCalls);

        // Now verify losing factory-created backup handler is disposed when primary wins.
        int slowBackupCreated = 0;
        FakeHttpMessageHandler? slowBackupInstance = null;
        TaskCompletionSource fastPrimaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource slowBackupArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using FakeHttpMessageHandler fastPrimary = new(time, (_, _) => new ScriptedHttpResponse
        {
            InitialDelay = TimeSpan.FromSeconds(0.5),
            StatusCode = HttpStatusCode.OK,
            ContentType = "application/json",
            Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes(GeminiClientTests.MakeGeminiCandidateJson("primary wins")))],
            OnRequestReceived = _ => fastPrimaryArrived.TrySetResult(),
        });

        using GeminiClient loserDisposalClient = new(
            primaryHandler: fastPrimary,
            freshHandlerFactory: () =>
            {
                Interlocked.Increment(ref slowBackupCreated);
                slowBackupInstance = new FakeHttpMessageHandler(time, (_, _) => new ScriptedHttpResponse
                {
                    InitialDelay = TimeSpan.FromSeconds(2.0),
                    StatusCode = HttpStatusCode.OK,
                    ContentType = "application/json",
                    Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes(GeminiClientTests.MakeGeminiCandidateJson("backup loses")))],
                    OnRequestReceived = _ => slowBackupArrived.TrySetResult(),
                });
                return slowBackupInstance;
            },
            hedgePolicy: new HedgePolicy(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5, outputTokensPerSecond: 150),
            timeProvider: time);

        Task<GeminiDictationResult> winTask = loserDisposalClient.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, skipPolishing: true, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await fastPrimaryArrived.Task.WaitAsync(ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.5), ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        time.Advance(TimeSpan.FromSeconds(0.2));

        await slowBackupArrived.Task.WaitAsync(ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(2.0), ct);
        time.Advance(TimeSpan.FromSeconds(0.3)); // primary reaches 0.5s while backup is still delayed to 2.2s

        GeminiDictationResult winRes = await winTask;
        Assert.Contains("primary wins", winRes.StructuredOutput, StringComparison.Ordinal);
        Assert.Equal(1, slowBackupCreated);
        Assert.NotNull(slowBackupInstance);
        Assert.True(slowBackupInstance.IsDisposed);
    }

    /// <summary>Ports HedgedRequestTests.stallDeadlineScalesWithUpload.</summary>
    [Fact]
    [Trait("Parity", "HedgedRequestTests.stallDeadlineScalesWithUpload")]
    public void StallDeadlineScalesWithUploadSize()
    {
        HedgePolicy policy = HedgePolicy.Default;
        Assert.True(policy.GetStallDeadline(40_000) < TimeSpan.FromSeconds(10));
        Assert.True(policy.GetStallDeadline(900_000) > TimeSpan.FromSeconds(15));
        Assert.Equal(TimeSpan.FromSeconds(8), policy.GetStallDeadline(-100));
    }

    /// <summary>Ports HedgedRequestTests.defaultPolicy.</summary>
    [Fact]
    [Trait("Parity", "HedgedRequestTests.defaultPolicy")]
    public void DefaultPolicyWaits2Point5SecondsAndCanBeDisabled()
    {
        Assert.Equal(2.5, HedgePolicy.Default.FirstTokenDelaySeconds);
        Assert.Equal(2.5, HedgePolicy.Default.CompletionGraceSeconds);
        Assert.Equal(150.0, HedgePolicy.Default.OutputTokensPerSecond);
        Assert.Equal(8.0, HedgePolicy.Default.StallDeadlineSeconds);
        Assert.True(HedgePolicy.Default.IsEnabled);
        Assert.False(HedgePolicy.Disabled.IsEnabled);
    }

    /// <summary>Ports DirectGeminiHeaderTests.directKeySendsGoogleHeaderOnly, emptyKeyThrowsBeforeHedgedIO, and hedgedBackupUsesDirectHeaders.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "DirectGeminiHeaderTests.directKeySendsGoogleHeaderOnly")]
    [Trait("Parity", "DirectGeminiHeaderTests.emptyKeyThrowsBeforeHedgedIO")]
    [Trait("Parity", "DirectGeminiHeaderTests.hedgedBackupUsesDirectHeaders")]
    public async Task DirectGeminiHeaderAndEmptyKeyTestsMatchMacOS()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;

        // 1. Direct request sends x-goog-api-key and neither X-Svaram-Client-Key nor User-Agent.
        TestTimeProvider t1 = new();
        using FakeHttpMessageHandler h1 = new(t1, (_, _) =>
            ScriptedHttpResponse.Json(HttpStatusCode.OK, GeminiClientTests.MakeGeminiCandidateJson("ok")));
        using GeminiClient c1 = new(primaryHandler: h1, hedgePolicy: HedgePolicy.Disabled, timeProvider: t1);
        _ = await c1.ProcessAudioAsync(SpeechWav, 2.0, "audio/wav", apiKey: "AIzaDirectHeaderTest", mode: OutputMode.Direct, skipPolishing: true, appContext: ActiveAppContext.Empty, cancellationToken: ct);

        RecordedHttpRequest directReq = Assert.Single(h1.RecordedRequests);
        Assert.Equal("generativelanguage.googleapis.com", directReq.RequestUri?.Host);
        Assert.Equal("AIzaDirectHeaderTest", directReq.TryGetHeader("x-goog-api-key"));
        Assert.Null(directReq.TryGetHeader(string.Concat("X-Svaram-", "Client-Key")));
        Assert.Null(directReq.TryGetHeader("User-Agent"));

        // 2. Empty or whitespace key throws MissingApiKey before any hedged network I/O.
        TestTimeProvider t2 = new();
        using FakeHttpMessageHandler h2 = new(t2, (_, _) => ScriptedHttpResponse.Json(HttpStatusCode.OK, "{}"));
        using GeminiClient c2 = new(primaryHandler: h2, hedgePolicy: HedgePolicy.Default, timeProvider: t2);
        GeminiServiceException ex = await Assert.ThrowsAsync<GeminiServiceException>(() =>
            c2.ProcessAudioAsync(SpeechWav, 2.0, "audio/wav", apiKey: "   \n  ", mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct));
        Assert.Equal(GeminiErrorKind.MissingApiKey, ex.Kind);
        Assert.Equal("Add a Gemini API key in Preferences", ex.ConsumerMessage);
        Assert.Equal(0, h2.RequestCount);

        // 3. Hedged backup copy also sends x-goog-api-key and neither X-Svaram-Client-Key nor User-Agent.
        TestTimeProvider t3 = new();
        TaskCompletionSource pArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using FakeHttpMessageHandler h3 = new(t3, (idx, _) => idx == 1
            ? new ScriptedHttpResponse
            {
                InitialDelay = TimeSpan.FromSeconds(1.5),
                StatusCode = HttpStatusCode.OK,
                ContentType = "application/json",
                Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes(GeminiClientTests.MakeGeminiCandidateJson("slow primary")))],
                OnRequestReceived = _ => pArrived.TrySetResult(),
            }
            : ScriptedHttpResponse.Json(HttpStatusCode.OK, GeminiClientTests.MakeGeminiCandidateJson("fast backup")));
        using GeminiClient c3 = new(
            primaryHandler: h3,
            hedgePolicy: new HedgePolicy(firstTokenDelaySeconds: 0.15, completionGraceSeconds: 5.0, outputTokensPerSecond: 150),
            timeProvider: t3);

        Task<GeminiDictationResult> hedgedTask = c3.ProcessAudioAsync(SpeechWav, 2.0, "audio/wav", apiKey: "AIzaHedgeDirectKey", mode: OutputMode.Direct, skipPolishing: true, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await pArrived.Task.WaitAsync(ct);
        await t3.WaitForTimerAsync(TimeSpan.FromSeconds(1.5), ct);
        await t3.WaitForTimerAsync(TimeSpan.FromSeconds(0.15), ct);
        t3.Advance(TimeSpan.FromSeconds(0.15));

        GeminiDictationResult hedgedRes = await hedgedTask;
        Assert.Equal("fast backup", hedgedRes.StructuredOutput);
        Assert.Equal(2, h3.RecordedRequests.Count);
        Assert.All(h3.RecordedRequests, r =>
        {
            Assert.Equal("AIzaHedgeDirectKey", r.TryGetHeader("x-goog-api-key"));
            Assert.Null(r.TryGetHeader(string.Concat("X-Svaram-", "Client-Key")));
            Assert.Null(r.TryGetHeader("User-Agent"));
        });
    }

    /// <summary>Ports RetryTimingFindingsTests.rateLimitBacksOffLonger and verifies actual virtual delay timing for 429 vs 408/socket/DNS/TLS.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "RetryTimingFindingsTests.rateLimitBacksOffLonger")]
    public async Task RateLimit429Waits2SecondsAndOtherTransientsWait0Point6Seconds()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Assert.True(RetryPolicy.GetRetryDelay(GeminiServiceException.ApiError(429, "Too many requests")) >= TimeSpan.FromSeconds(2.0));
        Assert.Equal(TimeSpan.FromSeconds(0.6), RetryPolicy.GetRetryDelay(new TimeoutException()));

        // Verify 429 waits 2.0s before retry.
        TestTimeProvider time429 = new();
        List<DateTimeOffset> attemptTimes429 = [];
        using FakeHttpMessageHandler handler429 = new(time429, (_, _) =>
        {
            attemptTimes429.Add(time429.GetUtcNow());
            return ScriptedHttpResponse.Json(HttpStatusCode.TooManyRequests, """{"error":{"code":429,"message":"rate limit","status":"RESOURCE_EXHAUSTED"}}""", extraHeaders: new Dictionary<string, string> { ["Retry-After"] = "30" });
        });
        using FakeHttpMessageHandler retry429 = new(time429, (_, _) =>
        {
            attemptTimes429.Add(time429.GetUtcNow());
            return ScriptedHttpResponse.Json(HttpStatusCode.OK, GeminiClientTests.MakeGeminiCandidateJson("ok after 429"));
        });
        using GeminiClient client429 = new(primaryHandler: handler429, freshHandlerFactory: () => retry429, hedgePolicy: HedgePolicy.Disabled, timeProvider: time429);

        Task<GeminiDictationResult> task429 = client429.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await time429.WaitForTimerAsync(TimeSpan.FromSeconds(2.0), ct);
        time429.Advance(TimeSpan.FromSeconds(2.0));

        GeminiDictationResult res429 = await task429;
        Assert.Equal("ok after 429", res429.StructuredOutput);
        Assert.Equal(2, attemptTimes429.Count);
        Assert.Equal(TimeSpan.FromSeconds(2.0), attemptTimes429[1] - attemptTimes429[0]);

        // Verify connection reset, DNS failure, and TLS failure each retry once after 0.6s.
        Exception[] transientTransportFailures =
        [
            new HttpRequestException(HttpRequestError.ConnectionError, "reset", new SocketException((int)SocketError.ConnectionReset)),
            new HttpRequestException(HttpRequestError.NameResolutionError, "dns", new SocketException((int)SocketError.HostNotFound)),
            new HttpRequestException(HttpRequestError.SecureConnectionError, "tls", new AuthenticationException("handshake")),
        ];

        foreach (Exception transientEx in transientTransportFailures)
        {
            TestTimeProvider time = new();
            List<DateTimeOffset> times = [];
            using FakeHttpMessageHandler h = new(time, (_, _) =>
            {
                times.Add(time.GetUtcNow());
                return ScriptedHttpResponse.FromException(transientEx);
            });
            using FakeHttpMessageHandler retryH = new(time, (_, _) =>
            {
                times.Add(time.GetUtcNow());
                return ScriptedHttpResponse.Json(HttpStatusCode.OK, GeminiClientTests.MakeGeminiCandidateJson("ok after transport"));
            });
            using GeminiClient c = new(primaryHandler: h, freshHandlerFactory: () => retryH, hedgePolicy: HedgePolicy.Disabled, timeProvider: time);
            Task<GeminiDictationResult> t = c.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
            await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.6), ct);
            time.Advance(TimeSpan.FromSeconds(0.6));

            Assert.Equal("ok after transport", (await t).StructuredOutput);
            Assert.Equal(2, times.Count);
            Assert.Equal(TimeSpan.FromSeconds(0.6), times[1] - times[0]);
        }

        // Verify 408 RequestTimeout also retries after 0.6s.
        TestTimeProvider time408 = new();
        List<DateTimeOffset> times408 = [];
        using FakeHttpMessageHandler h408 = new(time408, (_, _) =>
        {
            times408.Add(time408.GetUtcNow());
            return ScriptedHttpResponse.Json(HttpStatusCode.RequestTimeout, """{"error":{"code":408,"message":"timeout","status":"DEADLINE_EXCEEDED"}}""");
        });
        using FakeHttpMessageHandler retry408 = new(time408, (_, _) =>
        {
            times408.Add(time408.GetUtcNow());
            return ScriptedHttpResponse.Json(HttpStatusCode.OK, GeminiClientTests.MakeGeminiCandidateJson("ok after 408"));
        });
        using GeminiClient c408 = new(primaryHandler: h408, freshHandlerFactory: () => retry408, hedgePolicy: HedgePolicy.Disabled, timeProvider: time408);
        Task<GeminiDictationResult> t408 = c408.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await time408.WaitForTimerAsync(TimeSpan.FromSeconds(0.6), ct);
        time408.Advance(TimeSpan.FromSeconds(0.6));

        Assert.Equal("ok after 408", (await t408).StructuredOutput);
        Assert.Equal(TimeSpan.FromSeconds(0.6), times408[1] - times408[0]);
    }

    /// <summary>Verifies out-of-order completion: primary emits first token then stalls past expectedFinish + grace, backup runs and wins; plus backup error while primary succeeds.</summary>
    [Fact(Timeout = 5000)]
    public async Task FirstTokenThenMidStreamStallTriggersBackupAndBackupErrorDoesNotCancelRunningPrimary()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();

        // Scenario 1: Primary sends first SSE token at 0.1s then stalls mid-stream; backup fires after expectedFinish + grace and wins!
        byte[] firstTokenChunk = Encoding.UTF8.GetBytes("""data: {"candidates":[{"content":{"parts":[{"text":"partial "}]}}]}""" + "\n\n");
        byte[] stalledSecondChunk = Encoding.UTF8.GetBytes("""data: {"candidates":[{"content":{"parts":[{"text":"late"}]}}]}""" + "\n\n");
        TaskCompletionSource primaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource firstChunkConsumed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource backupArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using FakeHttpMessageHandler primary = new(time, (_, _) => new ScriptedHttpResponse
        {
            StatusCode = HttpStatusCode.OK,
            ContentType = "text/event-stream; charset=utf-8",
            OnRequestReceived = _ => primaryArrived.TrySetResult(),
            Chunks =
            [
                new ScriptedStreamChunk(firstTokenChunk, TimeSpan.FromMilliseconds(100), () => firstChunkConsumed.TrySetResult()),
                new ScriptedStreamChunk(stalledSecondChunk, TimeSpan.FromSeconds(10)),
            ],
        });
        using FakeHttpMessageHandler backup = new(time, (_, _) => new ScriptedHttpResponse
        {
            StatusCode = HttpStatusCode.OK,
            ContentType = "application/json",
            Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes(GeminiClientTests.MakeGeminiCandidateJson("backup complete")))],
            OnRequestReceived = _ => backupArrived.TrySetResult(),
        });

        HedgePolicy policy = new(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 0.3, outputTokensPerSecond: 150, stallDeadlineSeconds: 8.0);
        using GeminiClient client = new(primaryHandler: primary, backupHandler: backup, hedgePolicy: policy, timeProvider: time);

        Task<GeminiDictationResult> task = client.ProcessAudioAsync(
            SpeechWav,
            audioDurationSeconds: 2.0,
            mimeType: "audio/wav",
            apiKey: TestApiKey,
            mode: OutputMode.Direct,
            appContext: ActiveAppContext.Empty,
            cancellationToken: ct);

        await primaryArrived.Task.WaitAsync(ct);
        await time.WaitForTimerAsync(TimeSpan.FromMilliseconds(100), ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        await time.WaitForTimerAsync(d => d > TimeSpan.FromSeconds(8.0) && d < TimeSpan.FromSeconds(9.0), ct);
        time.Advance(TimeSpan.FromMilliseconds(100)); // firstTokenChunk arrives; second chunk starts 10s delay
        await firstChunkConsumed.Task.WaitAsync(ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(10), ct);
        time.Advance(TimeSpan.FromMilliseconds(100)); // 0.2s firstToken timer fires; schedules remaining ~147ms grace timer
        await time.WaitForTimerAsync(d => d > TimeSpan.FromMilliseconds(100) && d < TimeSpan.FromMilliseconds(250), ct);
        time.Advance(TimeSpan.FromMilliseconds(200));
        await backupArrived.Task.WaitAsync(ct);

        GeminiDictationResult result = await task;
        Assert.Equal("backup complete", result.StructuredOutput);
        Assert.Equal(1, primary.RequestCount);
        Assert.Equal(1, backup.RequestCount);

        // Scenario 1b: SmartContextual synchronizes directly on the client's first-token decision status callback before advancing time.
        TestTimeProvider smartTime = new();
        TaskCompletionSource smartPrimaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource smartDecisionObserved = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource smartBackupArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        byte[] smartFirstTokenChunk = Encoding.UTF8.GetBytes("""data: {"candidates":[{"content":{"parts":[{"text":"{\"original_transcript\":\"hi\",\"decision\":\"Chat Message\","}]}}]}""" + "\n\n");
        byte[] smartStalledChunk = Encoding.UTF8.GetBytes("""data: {"candidates":[{"content":{"parts":[{"text":"\"formatted_text\":\"late\"}"}]}}]}""" + "\n\n");

        using FakeHttpMessageHandler smartPrimary = new(smartTime, (_, _) => new ScriptedHttpResponse
        {
            StatusCode = HttpStatusCode.OK,
            ContentType = "text/event-stream; charset=utf-8",
            OnRequestReceived = _ => smartPrimaryArrived.TrySetResult(),
            Chunks =
            [
                new ScriptedStreamChunk(smartFirstTokenChunk, TimeSpan.FromMilliseconds(100)),
                new ScriptedStreamChunk(smartStalledChunk, TimeSpan.FromSeconds(10)),
            ],
        });
        using FakeHttpMessageHandler smartBackup = new(smartTime, (_, _) => new ScriptedHttpResponse
        {
            StatusCode = HttpStatusCode.OK,
            ContentType = "application/json",
            Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes(GeminiClientTests.MakeGeminiCandidateJson("""{"original_transcript":"hi","decision":"Chat Message","formatted_text":"Hi team."}""")))],
            OnRequestReceived = _ => smartBackupArrived.TrySetResult(),
        });
        using GeminiClient smartClient = new(primaryHandler: smartPrimary, backupHandler: smartBackup, hedgePolicy: policy, timeProvider: smartTime);

        Task<GeminiDictationResult> smartTask = smartClient.ProcessAudioAsync(
            SpeechWav,
            audioDurationSeconds: 2.0,
            mimeType: "audio/wav",
            apiKey: TestApiKey,
            mode: OutputMode.SmartContextual,
            appContext: ActiveAppContext.Empty,
            onStatusUpdate: status =>
            {
                if (status.Contains("Chat Message", StringComparison.Ordinal))
                {
                    smartDecisionObserved.TrySetResult();
                }
            },
            cancellationToken: ct);

        await smartPrimaryArrived.Task.WaitAsync(ct);
        await smartTime.WaitForTimerAsync(TimeSpan.FromMilliseconds(100), ct);
        await smartTime.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        await smartTime.WaitForTimerAsync(d => d > TimeSpan.FromSeconds(8.0) && d < TimeSpan.FromSeconds(9.0), ct);
        smartTime.Advance(TimeSpan.FromMilliseconds(100));
        await smartDecisionObserved.Task.WaitAsync(ct);
        await smartTime.WaitForTimerAsync(TimeSpan.FromSeconds(10), ct);
        smartTime.Advance(TimeSpan.FromMilliseconds(100));
        await smartTime.WaitForTimerAsync(d => d > TimeSpan.FromMilliseconds(100) && d < TimeSpan.FromMilliseconds(250), ct);
        smartTime.Advance(TimeSpan.FromMilliseconds(200));
        await smartBackupArrived.Task.WaitAsync(ct);
        Assert.Equal("Hi team.", (await smartTask).StructuredOutput);

        // Scenario 2: Primary takes 1.0s; backup starts at 0.2s and fails immediately with 503; primary still wins without error!
        TestTimeProvider time2 = new();
        TaskCompletionSource primary2Arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource backup2Arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource backup2Disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using FakeHttpMessageHandler primarySlowOk = new(time2, (_, _) => new ScriptedHttpResponse
        {
            InitialDelay = TimeSpan.FromSeconds(1.0),
            StatusCode = HttpStatusCode.OK,
            ContentType = "application/json",
            Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes(GeminiClientTests.MakeGeminiCandidateJson("primary survived backup 503")))],
            OnRequestReceived = _ => primary2Arrived.TrySetResult(),
        });
        using FakeHttpMessageHandler backupFastErr = new(time2, (_, _) => new ScriptedHttpResponse
        {
            StatusCode = HttpStatusCode.ServiceUnavailable,
            ContentType = "application/json",
            Chunks = [new ScriptedStreamChunk("""{"error":{"code":503,"message":"unavailable"}}"""u8.ToArray())],
            OnRequestReceived = _ => backup2Arrived.TrySetResult(),
            OnResponseDisposed = () => backup2Disposed.TrySetResult(),
        });

        using GeminiClient client2 = new(
            primaryHandler: primarySlowOk,
            backupHandler: backupFastErr,
            hedgePolicy: new HedgePolicy(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5.0, outputTokensPerSecond: 150),
            timeProvider: time2);

        Task<GeminiDictationResult> task2 = client2.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await primary2Arrived.Task.WaitAsync(ct);
        await time2.WaitForTimerAsync(TimeSpan.FromSeconds(1.0), ct);
        await time2.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        time2.Advance(TimeSpan.FromSeconds(0.2)); // backup starts and fails immediately; primary keeps running
        await backup2Arrived.Task.WaitAsync(ct);
        await backup2Disposed.Task.WaitAsync(ct);
        time2.Advance(TimeSpan.FromSeconds(0.8)); // primary completes at 1.0s

        Assert.Equal("primary survived backup 503", (await task2).StructuredOutput);
    }

    /// <summary>Verifies out-of-order primary errors after backup starts, mid-hedge cancellation, and hedging for text transforms.</summary>
    [Fact(Timeout = 5000)]
    public async Task PrimaryFailureAfterBackupStartsCancellationAndTextTransformHedgingWorkCorrectly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;

        // 1. Primary fails with 503 after backup already started -> backup wins with 200 and emits decision tag.
        TestTimeProvider time1 = new();
        TaskCompletionSource primary1Arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource primary1Disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource backup1Arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<string> decisionStatuses = [];
        using FakeHttpMessageHandler primaryLate503 = new(time1, (_, _) => new ScriptedHttpResponse
        {
            InitialDelay = TimeSpan.FromSeconds(0.3),
            StatusCode = HttpStatusCode.ServiceUnavailable,
            ContentType = "application/json",
            Chunks = [new ScriptedStreamChunk("""{"error":{"message":"late 503"}}"""u8.ToArray())],
            OnRequestReceived = _ => primary1Arrived.TrySetResult(),
            OnResponseDisposed = () => primary1Disposed.TrySetResult(),
        });
        using FakeHttpMessageHandler backupSlowerOk = new(time1, (_, _) => new ScriptedHttpResponse
        {
            InitialDelay = TimeSpan.FromSeconds(0.3),
            StatusCode = HttpStatusCode.OK,
            ContentType = "text/event-stream",
            Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes("""data: {"candidates":[{"content":{"parts":[{"text":"{\"original_transcript\":\"hi\",\"decision\":\"Chat Message\",\"formatted_text\":\"Hi.\"}"}]}}]}""" + "\n\n"))],
            OnRequestReceived = _ => backup1Arrived.TrySetResult(),
        });

        using GeminiClient client1 = new(
            primaryHandler: primaryLate503,
            backupHandler: backupSlowerOk,
            hedgePolicy: new HedgePolicy(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5.0, outputTokensPerSecond: 150),
            timeProvider: time1);

        Task<GeminiDictationResult> t1 = client1.ProcessAudioAsync(
            SpeechWav,
            audioDurationSeconds: 2.0,
            mimeType: "audio/wav",
            apiKey: TestApiKey,
            mode: OutputMode.SmartContextual,
            appContext: ActiveAppContext.Empty,
            onStatusUpdate: decisionStatuses.Add,
            cancellationToken: ct);
        await primary1Arrived.Task.WaitAsync(ct);
        await time1.WaitForTimerAsync(TimeSpan.FromSeconds(0.3), ct);
        await time1.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        time1.Advance(TimeSpan.FromSeconds(0.2));
        await backup1Arrived.Task.WaitAsync(ct);
        await time1.WaitForTimerCountAsync(TimeSpan.FromSeconds(0.3), expectedCount: 2, ct);
        time1.Advance(TimeSpan.FromSeconds(0.1)); // primary fails at 0.3s while backup is at 0.1s of 0.3s
        await primary1Disposed.Task.WaitAsync(ct);
        time1.Advance(TimeSpan.FromSeconds(0.2)); // backup succeeds at 0.5s

        GeminiDictationResult res1 = await t1;
        Assert.Equal("Hi.", res1.StructuredOutput);
        Assert.Contains("Mac • Chat Message", decisionStatuses);

        // 2. Primary fails with 400 after backup started, and backup also fails with 503 -> surfaces 400 without retry.
        TestTimeProvider time2 = new();
        TaskCompletionSource primary2Arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource primary2Disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource backup2Arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using FakeHttpMessageHandler primaryLate400 = new(time2, (_, _) => new ScriptedHttpResponse
        {
            InitialDelay = TimeSpan.FromSeconds(0.3),
            StatusCode = HttpStatusCode.BadRequest,
            ContentType = "application/json",
            Chunks = [new ScriptedStreamChunk("""{"error":{"code":400,"message":"bad payload","status":"INVALID_ARGUMENT"}}"""u8.ToArray())],
            OnRequestReceived = _ => primary2Arrived.TrySetResult(),
            OnResponseDisposed = () => primary2Disposed.TrySetResult(),
        });
        using FakeHttpMessageHandler backupLate503 = new(time2, (_, _) => new ScriptedHttpResponse
        {
            InitialDelay = TimeSpan.FromSeconds(0.3),
            StatusCode = HttpStatusCode.ServiceUnavailable,
            ContentType = "application/json",
            Chunks = [new ScriptedStreamChunk("""{"error":{"code":503,"message":"unavailable"}}"""u8.ToArray())],
            OnRequestReceived = _ => backup2Arrived.TrySetResult(),
        });

        using GeminiClient client2 = new(
            primaryHandler: primaryLate400,
            backupHandler: backupLate503,
            hedgePolicy: new HedgePolicy(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5.0, outputTokensPerSecond: 150),
            timeProvider: time2);

        Task<GeminiDictationResult> t2 = client2.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await primary2Arrived.Task.WaitAsync(ct);
        await time2.WaitForTimerAsync(TimeSpan.FromSeconds(0.3), ct);
        await time2.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        time2.Advance(TimeSpan.FromSeconds(0.2));
        await backup2Arrived.Task.WaitAsync(ct);
        await time2.WaitForTimerCountAsync(TimeSpan.FromSeconds(0.3), expectedCount: 2, ct);
        time2.Advance(TimeSpan.FromSeconds(0.1));
        await primary2Disposed.Task.WaitAsync(ct);
        time2.Advance(TimeSpan.FromSeconds(0.2));

        GeminiServiceException ex2 = await Assert.ThrowsAsync<GeminiServiceException>(() => t2);
        Assert.Equal(400, ex2.HttpStatusCode);
        Assert.Equal(1, primaryLate400.RequestCount);
        Assert.Equal(1, backupLate503.RequestCount);

        // 3. Caller cancellation while both primary and backup are in flight cancels both with no retry.
        TestTimeProvider time3 = new();
        TaskCompletionSource p3Arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource b3Arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenSource userCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        using FakeHttpMessageHandler p3 = new(time3, (_, _) => new ScriptedHttpResponse { HangForever = true, OnRequestReceived = _ => p3Arrived.TrySetResult() });
        using FakeHttpMessageHandler b3 = new(time3, (_, _) => new ScriptedHttpResponse { HangForever = true, OnRequestReceived = _ => b3Arrived.TrySetResult() });

        using GeminiClient client3 = new(
            primaryHandler: p3,
            backupHandler: b3,
            hedgePolicy: new HedgePolicy(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5.0, outputTokensPerSecond: 150),
            timeProvider: time3);

        Task<GeminiDictationResult> t3 = client3.ProcessAudioAsync(SpeechWav, audioDurationSeconds: 2.0, mimeType: "audio/wav", apiKey: TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: userCts.Token);
        await p3Arrived.Task.WaitAsync(ct);
        await time3.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        time3.Advance(TimeSpan.FromSeconds(0.2));
        await b3Arrived.Task.WaitAsync(ct);
        userCts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => t3);
        Assert.Equal(1, p3.RequestCount);
        Assert.Equal(1, b3.RequestCount);

        // 4. SmartTransformTextAsync & TransformTextAsync use hedged backup when primary stalls.
        TestTimeProvider time4 = new();
        TaskCompletionSource smartPrimaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using FakeHttpMessageHandler slowTransformPrimary = new(time4, (_, _) => new ScriptedHttpResponse
        {
            InitialDelay = TimeSpan.FromSeconds(5.0),
            StatusCode = HttpStatusCode.OK,
            ContentType = "application/json",
            Chunks = [new ScriptedStreamChunk(Encoding.UTF8.GetBytes(GeminiClientTests.MakeGeminiCandidateJson("slow")))],
            OnRequestReceived = _ => smartPrimaryArrived.TrySetResult(),
        });
        using FakeHttpMessageHandler fastTransformBackup = new(time4, (_, _) =>
            ScriptedHttpResponse.Json(HttpStatusCode.OK, GeminiClientTests.MakeGeminiCandidateJson("""{"original_transcript":"hi","decision":"Chat Message","formatted_text":"Hi team."}""")));

        using GeminiClient client4 = new(
            primaryHandler: slowTransformPrimary,
            backupHandler: fastTransformBackup,
            hedgePolicy: new HedgePolicy(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5.0, outputTokensPerSecond: 150),
            timeProvider: time4);

        Task<GeminiSmartTransformResult> smartTask = client4.SmartTransformTextAsync("hi", apiKey: TestApiKey, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await smartPrimaryArrived.Task.WaitAsync(ct);
        await time4.WaitForTimerAsync(TimeSpan.FromSeconds(5.0), ct);
        await time4.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        time4.Advance(TimeSpan.FromSeconds(0.2));
        GeminiSmartTransformResult smartRes = await smartTask;
        Assert.Equal("Hi team.", smartRes.TransformedText);
    }
}
