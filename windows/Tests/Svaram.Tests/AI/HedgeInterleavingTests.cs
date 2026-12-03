using System.Net;
using System.Text;
using System.Text.Json;
using Svaram.AI;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Verifies every hedged primary/backup interleaving and completion order deterministically.</summary>
public sealed class HedgeInterleavingTests
{
    private const string TestApiKey = "AIzaInterleaveKey001";
    private static readonly byte[] SpeechWav = GeminiClientTests.MakeSyntheticWav(32_000);

    private static ScriptedHttpResponse OkResponse(string text) =>
        ScriptedHttpResponse.Json(HttpStatusCode.OK, GeminiClientTests.MakeGeminiCandidateJson(text));

    private static ScriptedHttpResponse ErrorResponse(HttpStatusCode statusCode, string message) =>
        ScriptedHttpResponse.Json(
            statusCode,
            JsonSerializer.Serialize(new { error = new { code = (int)statusCode, message } }));

    private static HedgePolicy TestPolicy(double firstTokenDelay = 0.2, double stallDeadline = 8.0) =>
        new(firstTokenDelaySeconds: firstTokenDelay, completionGraceSeconds: 0.3, outputTokensPerSecond: 150, stallDeadlineSeconds: stallDeadline);

    /// <summary>Verifies primary success with backup not started (fast finish and after first-token grace).</summary>
    [Fact(Timeout = 5000)]
    public async Task PrimarySuccessWithBackupNotStartedReturnsPrimaryWithoutBackupRequest()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;

        // Case 1: Primary completes before FirstTokenDelaySeconds.
        TestTimeProvider time1 = new();
        TaskCompletionSource primaryArrived1 = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ScriptedHttpResponse> primaryGate1 = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int backupCalls1 = 0;

        using FakeHttpMessageHandler primary1 = new(time1, async (_, _, token) =>
        {
            primaryArrived1.TrySetResult();
            return await primaryGate1.Task.WaitAsync(token);
        });
        using FakeHttpMessageHandler backup1 = new(time1, (_, _) =>
        {
            Interlocked.Increment(ref backupCalls1);
            return OkResponse("unused backup");
        });
        using GeminiClient client1 = new(primaryHandler: primary1, backupHandler: backup1, hedgePolicy: TestPolicy(), timeProvider: time1);

        Task<GeminiDictationResult> task1 = client1.ProcessAudioAsync(SpeechWav, 2.0, "audio/wav", TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await primaryArrived1.Task.WaitAsync(ct);
        primaryGate1.SetResult(OkResponse("primary fast"));

        GeminiDictationResult res1 = await task1;
        Assert.Equal("primary fast", res1.StructuredOutput);
        Assert.Equal(0, backupCalls1);

        // Case 2: Primary sends first SSE token, backup waits grace period, primary completes before grace expires.
        TestTimeProvider time2 = new();
        TaskCompletionSource primaryArrived2 = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource firstChunkConsumed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int backupCalls2 = 0;
        byte[] chunk1 = Encoding.UTF8.GetBytes("""data: {"candidates":[{"content":{"parts":[{"text":"part1 "}]}}]}""" + "\n\n");
        byte[] chunk2 = Encoding.UTF8.GetBytes("""data: {"candidates":[{"content":{"parts":[{"text":"part2"}]}}]}""" + "\n\n");

        using FakeHttpMessageHandler primary2 = new(time2, (_, _) => new ScriptedHttpResponse
        {
            StatusCode = HttpStatusCode.OK,
            ContentType = "text/event-stream; charset=utf-8",
            OnRequestReceived = _ => primaryArrived2.TrySetResult(),
            Chunks =
            [
                new ScriptedStreamChunk(chunk1, OnConsumed: () => firstChunkConsumed.TrySetResult()),
                new ScriptedStreamChunk(chunk2, TimeSpan.FromMilliseconds(50)),
            ],
        });
        using FakeHttpMessageHandler backup2 = new(time2, (_, _) =>
        {
            Interlocked.Increment(ref backupCalls2);
            return OkResponse("unused backup 2");
        });
        using GeminiClient client2 = new(primaryHandler: primary2, backupHandler: backup2, hedgePolicy: TestPolicy(), timeProvider: time2);

        Task<GeminiDictationResult> task2 = client2.ProcessAudioAsync(SpeechWav, 2.0, "audio/wav", TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await primaryArrived2.Task.WaitAsync(ct);
        await firstChunkConsumed.Task.WaitAsync(ct);
        await time2.WaitForTimerAsync(TimeSpan.FromMilliseconds(50), ct);
        await time2.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        time2.Advance(TimeSpan.FromMilliseconds(50)); // completes before 0.2s + grace

        GeminiDictationResult res2 = await task2;
        Assert.Equal("part1 part2", res2.StructuredOutput);
        Assert.Equal(0, backupCalls2);
    }

    /// <summary>Verifies both primary and backup succeeding in every completion order without retries.</summary>
    [Theory(Timeout = 5000)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task PrimarySuccessAndBackupSuccessRespectsCompletionOrderAndPromotion(
        bool primaryCompletesFirst,
        bool primaryHadFirstToken)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        TaskCompletionSource primaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource backupArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource primaryFirstToken = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ScriptedHttpResponse> primaryGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ScriptedHttpResponse> backupGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int freshCalls = 0;

        byte[] sseFirst = Encoding.UTF8.GetBytes("""data: {"candidates":[{"content":{"parts":[{"text":"slow "}]}}]}""" + "\n\n");
        byte[] sseSecond = Encoding.UTF8.GetBytes("""data: {"candidates":[{"content":{"parts":[{"text":"primary"}]}}]}""" + "\n\n");

        using FakeHttpMessageHandler primary = new(time, async (_, _, token) =>
        {
            primaryArrived.TrySetResult();
            if (primaryHadFirstToken)
            {
                return new ScriptedHttpResponse
                {
                    StatusCode = HttpStatusCode.OK,
                    ContentType = "text/event-stream; charset=utf-8",
                    Chunks =
                    [
                        new ScriptedStreamChunk(sseFirst, OnConsumed: () => primaryFirstToken.TrySetResult()),
                        new ScriptedStreamChunk(sseSecond, TimeSpan.FromSeconds(5.0)),
                    ],
                };
            }

            return await primaryGate.Task.WaitAsync(token);
        });

        using FakeHttpMessageHandler backup = new(time, async (_, _, token) =>
        {
            backupArrived.TrySetResult();
            return await backupGate.Task.WaitAsync(token);
        });

        using GeminiClient client = new(
            primaryHandler: primary,
            backupHandler: backup,
            freshHandlerFactory: () => new FakeHttpMessageHandler(time, (_, _) =>
            {
                Interlocked.Increment(ref freshCalls);
                return OkResponse("fresh");
            }),
            hedgePolicy: TestPolicy(),
            timeProvider: time);

        Task<GeminiDictationResult> task = client.ProcessAudioAsync(SpeechWav, 2.0, "audio/wav", TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await primaryArrived.Task.WaitAsync(ct);

        if (primaryHadFirstToken)
        {
            await primaryFirstToken.Task.WaitAsync(ct);
            await time.WaitForTimerAsync(TimeSpan.FromSeconds(5.0), ct);
            await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
            time.Advance(TimeSpan.FromSeconds(0.2));
            await time.WaitForTimerAsync(d => d > TimeSpan.FromMilliseconds(100) && d < TimeSpan.FromMilliseconds(250), ct);
            time.Advance(TimeSpan.FromMilliseconds(200));
        }
        else
        {
            await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
            time.Advance(TimeSpan.FromSeconds(0.2));
        }

        await backupArrived.Task.WaitAsync(ct);

        if (primaryCompletesFirst)
        {
            primaryGate.SetResult(OkResponse("primary won"));
            GeminiDictationResult res = await task;
            Assert.Equal("primary won", res.StructuredOutput);
            Assert.Equal(0, freshCalls);
        }
        else
        {
            backupGate.SetResult(OkResponse("backup won"));
            GeminiDictationResult res = await task;
            Assert.Equal("backup won", res.StructuredOutput);
            Assert.Equal(0, freshCalls);

            // Next call verifies promotion occurred iff primary never sent a first token.
            primaryGate.TrySetCanceled(ct);
            int primaryRequestsBefore = primary.RequestCount;
            int backupRequestsBefore = backup.RequestCount;
            backupArrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            backupGate = new TaskCompletionSource<ScriptedHttpResponse>(TaskCreationOptions.RunContinuationsAsynchronously);

            if (!primaryHadFirstToken)
            {
                // Promoted backup pool becomes primary and handles the next request immediately.
                Task<GeminiDictationResult> nextTask = client.ProcessAudioAsync(SpeechWav, 2.0, "audio/wav", TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
                await backupArrived.Task.WaitAsync(ct);
                backupGate.SetResult(OkResponse("from promoted"));
                GeminiDictationResult nextRes = await nextTask;
                Assert.Equal("from promoted", nextRes.StructuredOutput);
                Assert.Equal(primaryRequestsBefore, primary.RequestCount);
                Assert.Equal(backupRequestsBefore + 1, backup.RequestCount);
            }
            else
            {
                // Backup won after primary emitted first token, so primary pool was NOT replaced.
                primaryArrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                primaryFirstToken = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                Task<GeminiDictationResult> nextTask = client.ProcessAudioAsync(SpeechWav, 2.0, "audio/wav", TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
                await primaryArrived.Task.WaitAsync(ct);
                await primaryFirstToken.Task.WaitAsync(ct);
                Assert.Equal(primaryRequestsBefore + 1, primary.RequestCount);
                await time.WaitForTimerAsync(TimeSpan.FromSeconds(5.0), ct);
                time.Advance(TimeSpan.FromSeconds(5.0));
                GeminiDictationResult nextRes = await nextTask;
                Assert.Equal("slow primary", nextRes.StructuredOutput);
            }
        }
    }

    /// <summary>Verifies primary 200 succeeds regardless of whether backup fails (503 or 400) before, after, or simultaneously with primary.</summary>
    [Theory(Timeout = 5000)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "backup-first")]
    [InlineData(HttpStatusCode.BadRequest, "backup-first")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "primary-first")]
    [InlineData(HttpStatusCode.BadRequest, "primary-first")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "simultaneous")]
    [InlineData(HttpStatusCode.BadRequest, "simultaneous")]
    public async Task PrimarySuccessNeverDiscardedWhenBackupFailsInAnyOrder(
        HttpStatusCode backupStatus,
        string order)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        TaskCompletionSource primaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource backupArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource backupDisposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ScriptedHttpResponse> primaryGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ScriptedHttpResponse> backupGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int freshCalls = 0;

        using FakeHttpMessageHandler primary = new(time, async (_, _, token) =>
        {
            primaryArrived.TrySetResult();
            return await primaryGate.Task.WaitAsync(token);
        });
        using FakeHttpMessageHandler backup = new(time, async (_, _, token) =>
        {
            backupArrived.TrySetResult();
            ScriptedHttpResponse err = await backupGate.Task.WaitAsync(token);
            return new ScriptedHttpResponse
            {
                StatusCode = err.StatusCode,
                ContentType = err.ContentType,
                Chunks = err.Chunks,
                OnResponseDisposed = () => backupDisposed.TrySetResult(),
            };
        });

        using GeminiClient client = new(
            primaryHandler: primary,
            backupHandler: backup,
            freshHandlerFactory: () => new FakeHttpMessageHandler(time, (_, _) =>
            {
                Interlocked.Increment(ref freshCalls);
                return OkResponse("unexpected retry");
            }),
            hedgePolicy: TestPolicy(),
            timeProvider: time);

        Task<GeminiDictationResult> task = client.ProcessAudioAsync(SpeechWav, 2.0, "audio/wav", TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await primaryArrived.Task.WaitAsync(ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        time.Advance(TimeSpan.FromSeconds(0.2));
        await backupArrived.Task.WaitAsync(ct);

        if (order == "backup-first")
        {
            backupGate.SetResult(ErrorResponse(backupStatus, "backup failed"));
            await backupDisposed.Task.WaitAsync(ct);
            primaryGate.SetResult(OkResponse("primary survived"));
        }
        else if (order == "primary-first")
        {
            primaryGate.SetResult(OkResponse("primary survived"));
            backupGate.TrySetResult(ErrorResponse(backupStatus, "backup failed"));
        }
        else
        {
            backupGate.SetResult(ErrorResponse(backupStatus, "backup failed"));
            primaryGate.SetResult(OkResponse("primary survived"));
        }

        GeminiDictationResult res = await task;
        Assert.Equal("primary survived", res.StructuredOutput);
        Assert.Equal(0, freshCalls);
    }

    /// <summary>Verifies primary failure before backup starts: 400 fails immediately without backup or retry; 503 retries once without backup.</summary>
    [Theory(Timeout = 5000)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task PrimaryFailureWithBackupNotStartedMatchesRetryPolicy(HttpStatusCode primaryStatus)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        TaskCompletionSource primaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ScriptedHttpResponse> primaryGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int backupCalls = 0;
        int freshCalls = 0;

        using FakeHttpMessageHandler primary = new(time, async (_, _, token) =>
        {
            primaryArrived.TrySetResult();
            return await primaryGate.Task.WaitAsync(token);
        });
        using FakeHttpMessageHandler backup = new(time, (_, _) =>
        {
            Interlocked.Increment(ref backupCalls);
            return OkResponse("unused");
        });

        using GeminiClient client = new(
            primaryHandler: primary,
            backupHandler: backup,
            freshHandlerFactory: () => new FakeHttpMessageHandler(time, (_, _) =>
            {
                Interlocked.Increment(ref freshCalls);
                return OkResponse("recovered");
            }),
            hedgePolicy: TestPolicy(),
            timeProvider: time);

        Task<GeminiDictationResult> task = client.ProcessAudioAsync(SpeechWav, 2.0, "audio/wav", TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await primaryArrived.Task.WaitAsync(ct);
        primaryGate.SetResult(ErrorResponse(primaryStatus, "primary error"));

        if (primaryStatus == HttpStatusCode.BadRequest)
        {
            GeminiServiceException ex = await Assert.ThrowsAsync<GeminiServiceException>(() => task);
            Assert.Equal(400, ex.HttpStatusCode);
            Assert.Equal(0, backupCalls);
            Assert.Equal(0, freshCalls);
        }
        else
        {
            await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.6), ct);
            time.Advance(TimeSpan.FromSeconds(0.6));
            GeminiDictationResult res = await task;
            Assert.Equal("recovered", res.StructuredOutput);
            Assert.Equal(0, backupCalls);
            Assert.Equal(1, freshCalls);
        }
    }

    /// <summary>Verifies backup 200 succeeds regardless of whether primary fails (503 or 400) before, after, or simultaneously with backup.</summary>
    [Theory(Timeout = 5000)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "primary-first")]
    [InlineData(HttpStatusCode.BadRequest, "primary-first")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "backup-first")]
    [InlineData(HttpStatusCode.BadRequest, "backup-first")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "simultaneous")]
    [InlineData(HttpStatusCode.BadRequest, "simultaneous")]
    public async Task BackupSuccessNeverDiscardedWhenPrimaryFailsAfterBackupStarted(
        HttpStatusCode primaryStatus,
        string order)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        TaskCompletionSource primaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource primaryDisposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource backupArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ScriptedHttpResponse> primaryGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ScriptedHttpResponse> backupGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int freshCalls = 0;

        using FakeHttpMessageHandler primary = new(time, async (_, _, token) =>
        {
            primaryArrived.TrySetResult();
            ScriptedHttpResponse err = await primaryGate.Task.WaitAsync(token);
            return new ScriptedHttpResponse
            {
                StatusCode = err.StatusCode,
                ContentType = err.ContentType,
                Chunks = err.Chunks,
                OnResponseDisposed = () => primaryDisposed.TrySetResult(),
            };
        });
        using FakeHttpMessageHandler backup = new(time, async (_, _, token) =>
        {
            backupArrived.TrySetResult();
            return await backupGate.Task.WaitAsync(token);
        });

        using GeminiClient client = new(
            primaryHandler: primary,
            backupHandler: backup,
            freshHandlerFactory: () => new FakeHttpMessageHandler(time, (_, _) =>
            {
                Interlocked.Increment(ref freshCalls);
                return OkResponse("unexpected retry");
            }),
            hedgePolicy: TestPolicy(),
            timeProvider: time);

        Task<GeminiDictationResult> task = client.ProcessAudioAsync(SpeechWav, 2.0, "audio/wav", TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await primaryArrived.Task.WaitAsync(ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        time.Advance(TimeSpan.FromSeconds(0.2));
        await backupArrived.Task.WaitAsync(ct);

        if (order == "primary-first")
        {
            primaryGate.SetResult(ErrorResponse(primaryStatus, "primary failed"));
            await primaryDisposed.Task.WaitAsync(ct);
            backupGate.SetResult(OkResponse("backup survived"));
        }
        else if (order == "backup-first")
        {
            backupGate.SetResult(OkResponse("backup survived"));
            primaryGate.TrySetResult(ErrorResponse(primaryStatus, "primary failed"));
        }
        else
        {
            primaryGate.SetResult(ErrorResponse(primaryStatus, "primary failed"));
            backupGate.SetResult(OkResponse("backup survived"));
        }

        GeminiDictationResult res = await task;
        Assert.Equal("backup survived", res.StructuredOutput);
        Assert.Equal(0, freshCalls);
    }

    /// <summary>Verifies both primary and backup failing with transient (503) or client (400) errors in every order matches retry policy.</summary>
    [Theory(Timeout = 5000)]
    [InlineData(HttpStatusCode.ServiceUnavailable, HttpStatusCode.ServiceUnavailable, "primary-first", true)]
    [InlineData(HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, "primary-first", false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, HttpStatusCode.ServiceUnavailable, "backup-first", true)]
    [InlineData(HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, "backup-first", false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, HttpStatusCode.ServiceUnavailable, "simultaneous", true)]
    [InlineData(HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, "simultaneous", false)]
    public async Task PrimaryFailureAndBackupFailureInBothOrdersFollowsFirstErrorRetrySemantics(
        HttpStatusCode primaryStatus,
        HttpStatusCode backupStatus,
        string order,
        bool expectRetry)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        TaskCompletionSource primaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource primaryDisposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource backupArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource backupDisposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ScriptedHttpResponse> primaryGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ScriptedHttpResponse> backupGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int freshCalls = 0;

        using FakeHttpMessageHandler primary = new(time, async (_, _, token) =>
        {
            primaryArrived.TrySetResult();
            ScriptedHttpResponse err = await primaryGate.Task.WaitAsync(token);
            return new ScriptedHttpResponse
            {
                StatusCode = err.StatusCode,
                ContentType = err.ContentType,
                Chunks = err.Chunks,
                OnResponseDisposed = () => primaryDisposed.TrySetResult(),
            };
        });
        using FakeHttpMessageHandler backup = new(time, async (_, _, token) =>
        {
            backupArrived.TrySetResult();
            ScriptedHttpResponse err = await backupGate.Task.WaitAsync(token);
            return new ScriptedHttpResponse
            {
                StatusCode = err.StatusCode,
                ContentType = err.ContentType,
                Chunks = err.Chunks,
                OnResponseDisposed = () => backupDisposed.TrySetResult(),
            };
        });

        using GeminiClient client = new(
            primaryHandler: primary,
            backupHandler: backup,
            freshHandlerFactory: () => new FakeHttpMessageHandler(time, (_, _) =>
            {
                Interlocked.Increment(ref freshCalls);
                return OkResponse("recovered on retry");
            }),
            hedgePolicy: TestPolicy(),
            timeProvider: time);

        Task<GeminiDictationResult> task = client.ProcessAudioAsync(SpeechWav, 2.0, "audio/wav", TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await primaryArrived.Task.WaitAsync(ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        time.Advance(TimeSpan.FromSeconds(0.2));
        await backupArrived.Task.WaitAsync(ct);

        if (order == "primary-first")
        {
            primaryGate.SetResult(ErrorResponse(primaryStatus, "primary err"));
            await primaryDisposed.Task.WaitAsync(ct);
            backupGate.SetResult(ErrorResponse(backupStatus, "backup err"));
        }
        else if (order == "backup-first")
        {
            backupGate.SetResult(ErrorResponse(backupStatus, "backup err"));
            await backupDisposed.Task.WaitAsync(ct);
            primaryGate.SetResult(ErrorResponse(primaryStatus, "primary err"));
        }
        else
        {
            primaryGate.SetResult(ErrorResponse(primaryStatus, "primary err"));
            backupGate.SetResult(ErrorResponse(backupStatus, "backup err"));
        }

        if (expectRetry)
        {
            await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.6), ct);
            time.Advance(TimeSpan.FromSeconds(0.6));
            GeminiDictationResult res = await task;
            Assert.Equal("recovered on retry", res.StructuredOutput);
            Assert.Equal(1, freshCalls);
        }
        else
        {
            GeminiServiceException ex = await Assert.ThrowsAsync<GeminiServiceException>(() => task);
            Assert.Equal(400, ex.HttpStatusCode);
            Assert.Equal(0, freshCalls);
        }
    }

    /// <summary>Verifies stalled primary paired with backup not started, backup stalled, backup failed, or backup succeeded.</summary>
    [Theory(Timeout = 5000)]
    [InlineData("backup-not-started")]
    [InlineData("backup-stalled")]
    [InlineData("backup-failed-503")]
    [InlineData("backup-failed-400")]
    [InlineData("backup-succeeded")]
    public async Task PrimaryStalledWithAllBackupStatesBehavesDeterministically(string scenario)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        TaskCompletionSource primaryArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource backupArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource backupDisposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ScriptedHttpResponse> backupGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int backupCalls = 0;
        int freshCalls = 0;

        HedgePolicy policy = scenario == "backup-not-started"
            ? TestPolicy(firstTokenDelay: 5.0, stallDeadline: 0.6)
            : TestPolicy(firstTokenDelay: 0.2, stallDeadline: 0.6);

        using FakeHttpMessageHandler primary = new(time, (_, _) => new ScriptedHttpResponse
        {
            HangForever = true,
            OnRequestReceived = _ => primaryArrived.TrySetResult(),
        });
        using FakeHttpMessageHandler backup = new(time, async (_, _, token) =>
        {
            Interlocked.Increment(ref backupCalls);
            backupArrived.TrySetResult();
            if (scenario == "backup-stalled")
            {
                return new ScriptedHttpResponse { HangForever = true };
            }

            ScriptedHttpResponse res = await backupGate.Task.WaitAsync(token);
            return new ScriptedHttpResponse
            {
                StatusCode = res.StatusCode,
                ContentType = res.ContentType,
                Chunks = res.Chunks,
                OnResponseDisposed = () => backupDisposed.TrySetResult(),
            };
        });

        using GeminiClient client = new(
            primaryHandler: primary,
            backupHandler: backup,
            freshHandlerFactory: () => new FakeHttpMessageHandler(time, (_, _) =>
            {
                Interlocked.Increment(ref freshCalls);
                return OkResponse("recovered after stall");
            }),
            hedgePolicy: policy,
            timeProvider: time);

        Task<GeminiDictationResult> task = client.ProcessAudioAsync(SpeechWav, 2.0, "audio/wav", TestApiKey, mode: OutputMode.Direct, appContext: ActiveAppContext.Empty, cancellationToken: ct);
        await primaryArrived.Task.WaitAsync(ct);

        if (scenario == "backup-not-started")
        {
            await time.WaitForTimerAsync(d => d > TimeSpan.FromSeconds(1.2) && d < TimeSpan.FromSeconds(1.3), ct);
            time.Advance(TimeSpan.FromSeconds(1.3));
            await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.6), ct);
            time.Advance(TimeSpan.FromSeconds(0.6));

            GeminiDictationResult res = await task;
            Assert.Equal("recovered after stall", res.StructuredOutput);
            Assert.Equal(0, backupCalls);
            Assert.Equal(1, freshCalls);
            return;
        }

        await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.2), ct);
        await time.WaitForTimerAsync(d => d > TimeSpan.FromSeconds(1.2) && d < TimeSpan.FromSeconds(1.3), ct);
        time.Advance(TimeSpan.FromSeconds(0.2));
        await backupArrived.Task.WaitAsync(ct);

        if (scenario == "backup-succeeded")
        {
            backupGate.SetResult(OkResponse("backup won"));
            GeminiDictationResult res = await task;
            Assert.Equal("backup won", res.StructuredOutput);
            Assert.Equal(0, freshCalls);
            return;
        }

        if (scenario == "backup-failed-503" || scenario == "backup-failed-400")
        {
            HttpStatusCode errCode = scenario == "backup-failed-503" ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.BadRequest;
            backupGate.SetResult(ErrorResponse(errCode, "backup failed"));
            await backupDisposed.Task.WaitAsync(ct);
            await Task.Yield();
        }

        // Now primary is still stalled -> advance past 1.24044s stall deadline.
        time.Advance(TimeSpan.FromSeconds(1.1));
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(0.6), ct);
        time.Advance(TimeSpan.FromSeconds(0.6));

        GeminiDictationResult recovered = await task;
        Assert.Equal("recovered after stall", recovered.StructuredOutput);
        Assert.Equal(1, freshCalls);
    }
}
