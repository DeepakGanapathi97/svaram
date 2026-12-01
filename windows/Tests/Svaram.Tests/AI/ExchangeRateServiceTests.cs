using System.Net;
using Svaram.AI;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Verifies ExchangeRateService primary and ECB fallback behavior, malformed JSON, timeouts, and cancellation.</summary>
public sealed class ExchangeRateServiceTests
{
    /// <summary>Verifies primary ExchangeRate-API succeeds without touching the fallback URL.</summary>
    [Fact(Timeout = 5000)]
    public async Task PrimarySourceReturnsRateAndDoesNotCallFallback()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        using FakeHttpMessageHandler handler = new(time, (_, req) =>
        {
            Assert.Equal(PipelineDefaults.ExchangeRateUrls[0], req.RequestUri);
            return ScriptedHttpResponse.Json(HttpStatusCode.OK, """{"result":"success","rates":{"USD":1,"INR":86.75}}""");
        });

        using ExchangeRateService service = new(handler, time);
        ExchangeRateResult? result = await service.FetchUsdToInrRateAsync(ct);

        Assert.NotNull(result);
        Assert.Equal(86.75, result.Rate);
        Assert.Equal("ExchangeRate-API", result.Source);
        Assert.Equal(1, handler.RequestCount);
    }

    /// <summary>Verifies fallback to Frankfurter ECB when primary returns non-200, malformed JSON, invalid INR, or times out.</summary>
    [Theory(Timeout = 5000)]
    [InlineData(HttpStatusCode.InternalServerError, """{"rates":{"INR":86.5}}""", false)]
    [InlineData(HttpStatusCode.Created, """{"rates":{"INR":86.5}}""", false)]
    [InlineData(HttpStatusCode.OK, """{malformed json""", false)]
    [InlineData(HttpStatusCode.OK, """null""", false)]
    [InlineData(HttpStatusCode.OK, """[]""", false)]
    [InlineData(HttpStatusCode.OK, """{"rates":null}""", false)]
    [InlineData(HttpStatusCode.OK, """{"rates":{"EUR":0.92,"नमस्ते":1.5,"తెలుగు":2.5,"🚀":3.5}}""", false)]
    [InlineData(HttpStatusCode.OK, """{"rates":{"INR":0}}""", false)]
    [InlineData(HttpStatusCode.OK, """{"rates":{"INR":-12.5}}""", false)]
    [InlineData(HttpStatusCode.OK, """{"rates":{"INR":"86.5"}}""", false)]
    [InlineData(HttpStatusCode.OK, """{"rates":{"INR":86.5}}""", true)]
    public async Task PrimaryFailuresFallBackToFrankfurterEcbInOrder(
        HttpStatusCode primaryStatus,
        string primaryBody,
        bool primaryTimesOut)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        TaskCompletionSource primaryEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using FakeHttpMessageHandler handler = new(time, (idx, req) =>
        {
            if (idx == 1)
            {
                Assert.Equal(PipelineDefaults.ExchangeRateUrls[0], req.RequestUri);
                return primaryTimesOut
                    ? new ScriptedHttpResponse
                    {
                        HangForever = true,
                        OnRequestReceived = _ => primaryEntered.TrySetResult(),
                    }
                    : ScriptedHttpResponse.Json(primaryStatus, primaryBody);
            }

            Assert.Equal(PipelineDefaults.ExchangeRateUrls[1], req.RequestUri);
            return ScriptedHttpResponse.Json(HttpStatusCode.OK, """{"amount":1.0,"base":"USD","rates":{"INR":87.12}}""");
        });

        using ExchangeRateService service = new(handler, time, TimeSpan.FromSeconds(5));
        Task<ExchangeRateResult?> task = service.FetchUsdToInrRateAsync(ct);

        if (primaryTimesOut)
        {
            await primaryEntered.Task.WaitAsync(ct);
            await time.WaitForTimerAsync(TimeSpan.FromSeconds(5), ct);
            time.Advance(TimeSpan.FromSeconds(5));
        }

        ExchangeRateResult? result = await task;
        Assert.NotNull(result);
        Assert.Equal(87.12, result.Rate);
        Assert.Equal("European Central Bank (ECB)", result.Source);
        Assert.Equal(2, handler.RequestCount);
    }

    /// <summary>Verifies null is returned when both primary and fallback fail or time out.</summary>
    [Fact(Timeout = 5000)]
    public async Task BothSourcesFailingOrTimingOutReturnsNull()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        using FakeHttpMessageHandler handler = new(time, (idx, _) =>
            idx == 1
                ? ScriptedHttpResponse.FromException(new HttpRequestException(HttpRequestError.NameResolutionError, "dns"))
                : ScriptedHttpResponse.Json(HttpStatusCode.BadGateway, """{"error":"down"}"""));

        using ExchangeRateService service = new(handler, time);
        ExchangeRateResult? result = await service.FetchUsdToInrRateAsync(ct);

        Assert.Null(result);
        Assert.Equal(2, handler.RequestCount);

        // Both timeout -> returns null deterministically at virtual 10s.
        TestTimeProvider timeoutTime = new();
        TaskCompletionSource req1Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource req2Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using FakeHttpMessageHandler timeoutHandler = new(timeoutTime, (idx, _) => new ScriptedHttpResponse
        {
            HangForever = true,
            OnRequestReceived = _ =>
            {
                if (idx == 1)
                {
                    req1Entered.TrySetResult();
                }
                else
                {
                    req2Entered.TrySetResult();
                }
            },
        });

        using ExchangeRateService timeoutService = new(timeoutHandler, timeoutTime, TimeSpan.FromSeconds(5));
        Task<ExchangeRateResult?> timeoutTask = timeoutService.FetchUsdToInrRateAsync(ct);

        await req1Entered.Task.WaitAsync(ct);
        await timeoutTime.WaitForTimerAsync(TimeSpan.FromSeconds(5), ct);
        timeoutTime.Advance(TimeSpan.FromSeconds(5));

        await req2Entered.Task.WaitAsync(ct);
        await timeoutTime.WaitForTimerAsync(TimeSpan.FromSeconds(5), ct);
        timeoutTime.Advance(TimeSpan.FromSeconds(5));

        Assert.Null(await timeoutTask);
        Assert.Equal(2, timeoutHandler.RequestCount);
    }

    /// <summary>Verifies caller cancellation propagates immediately without calling fallback and disposal guards operate safely.</summary>
    [Fact(Timeout = 5000)]
    public async Task CallerCancellationAndDisposalGuardsOperateSafely()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        using CancellationTokenSource userCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using FakeHttpMessageHandler handler = new(time, (_, _) => new ScriptedHttpResponse
        {
            HangForever = true,
            OnRequestReceived = _ => entered.TrySetResult(),
        });

        using ExchangeRateService service = new(handler, time);
        Task<ExchangeRateResult?> task = service.FetchUsdToInrRateAsync(userCts.Token);
        await entered.Task.WaitAsync(ct);
        userCts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.Equal(1, handler.RequestCount);

        using CancellationTokenSource preCanceled = new();
        preCanceled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.FetchUsdToInrRateAsync(preCanceled.Token));
        Assert.Equal(1, handler.RequestCount);

        service.Dispose();
        service.Dispose();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => service.FetchUsdToInrRateAsync(ct));

        using ExchangeRateService defaultCtorService = new();
        Assert.NotNull(defaultCtorService);
    }
}
