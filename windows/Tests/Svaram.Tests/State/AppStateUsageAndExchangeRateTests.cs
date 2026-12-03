using System.Net;
using Svaram.AI;
using Svaram.Models;
using Svaram.State;
using Svaram.Tests.AI;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Verifies usage metrics, top bar summaries, midnight refresh, reset usage, FX caching, and FX refresh behavior.</summary>
public sealed class AppStateUsageAndExchangeRateTests
{
    /// <summary>Ports ModelsAndPricingTests.usageMetricsWpmAndRecordFormatting for AppState today, rolling 24h, and total summaries.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "ModelsAndPricingTests.usageMetricsWpmAndRecordFormatting")]
    public async Task TodayRolling24HourAndTotalUsageSummariesMatchMacOS()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        DateTimeOffset now = new(2026, 12, 1, 14, 0, 0, TimeSpan.Zero);
        using StateTestHarness harness = new(initialTime: now);
        harness.Time.SetLocalTimeZone(TimeZoneInfo.Utc);

        UsageEvent[] seededEvents =
        [
            // Today (10 minutes ago)
            new(
                timestamp: now.AddMinutes(-10),
                audioDurationSeconds: 30,
                inputTokens: 100,
                outputTokens: 50,
                wordCount: 75,
                isPolished: true,
                modelStt: GeminiModelInfo.TranscriptionModelId,
                estimatedCostUsd: 0.0025),
            // Yesterday evening (within rolling 24h, before today's midnight)
            new(
                timestamp: new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero),
                audioDurationSeconds: 60,
                inputTokens: 200,
                outputTokens: 100,
                wordCount: 150,
                isPolished: true,
                modelStt: GeminiModelInfo.TranscriptionModelId,
                estimatedCostUsd: 0.005),
            // Two days ago (outside rolling 24h and outside today)
            new(
                timestamp: now.AddDays(-2),
                audioDurationSeconds: 120,
                inputTokens: 500,
                outputTokens: 250,
                wordCount: 300,
                isPolished: true,
                modelStt: GeminiModelInfo.TranscriptionModelId,
                estimatedCostUsd: 0.010),
        ];
        await harness.UsageStore.SaveAsync(seededEvents, ct);
        await harness.State.InitializeAsync(ct);

        harness.State.SelectedCurrency = UsageCurrency.Usd;
        harness.State.UsdToInrRate = 86.50;

        Assert.Equal(1, harness.State.TodayUsage.SessionCount);
        Assert.Equal(30.0, harness.State.TodayUsage.AudioDurationSeconds);
        Assert.Equal(75, harness.State.TodayUsage.TotalWords);
        Assert.Equal(150, harness.State.TodayUsage.WordsPerMinute);
        Assert.Equal("$0.003", harness.State.TodayCostFormatted);
        Assert.Equal("150 WPM · $0.003 today", harness.State.TodaySummaryText);

        Assert.Equal(2, harness.State.Rolling24HourUsage.SessionCount);
        Assert.Equal(225, harness.State.Rolling24HourUsage.TotalWords);
        Assert.Equal("$0.007", harness.State.Rolling24HourCostFormatted);

        Assert.Equal(3, harness.State.TotalUsage.SessionCount);
        Assert.Equal(525, harness.State.TotalUsage.TotalWords);
        Assert.Equal("150 WPM", harness.State.TotalUsage.FormattedWpm);
        Assert.Equal("$0.02", harness.State.TotalCostFormatted);

        // Reset usage clears usage events without affecting transcript history.
        int historyCountBefore = harness.State.History.Count;
        harness.State.ResetUsage();
        Assert.Empty(harness.State.UsageHistory);
        Assert.Equal(0, harness.State.TodayUsage.SessionCount);
        Assert.Equal(0, harness.State.TotalUsage.SessionCount);
        Assert.Equal("No dictations today", harness.State.TodaySummaryText);
        Assert.Equal("$0.00", harness.State.TodayCostFormatted);
        Assert.Equal(historyCountBefore, harness.State.History.Count);

        harness.State.SelectedCurrency = UsageCurrency.Inr;
        Assert.Equal("₹0.00", harness.State.TodayCostFormatted);
        Assert.Equal("₹0.00", harness.State.Rolling24HourCostFormatted);
        Assert.Equal("₹0.00", harness.State.TotalCostFormatted);
    }

    /// <summary>Verifies ScheduleMidnightUsageRefresh updates TodayUsage just after local midnight across non-UTC timezones.</summary>
    [Fact(Timeout = 5000)]
    public async Task MidnightUsageRefreshFiresAtLocalMidnightPlusOneSecondUsingTimeProvider()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TimeZoneInfo ist = TimeZoneInfo.CreateCustomTimeZone("IST", TimeSpan.FromHours(5.5), "India Standard Time", "IST");
        // 2026-12-01 23:59:50 +05:30 = 2026-12-01 18:29:50 UTC
        DateTimeOffset startUtc = new(2026, 12, 1, 18, 29, 50, TimeSpan.Zero);

        using StateTestHarness harness = new(enableSystemMonitors: true, initialTime: startUtc);
        harness.Time.SetLocalTimeZone(ist);
        // Recreate state with IST already configured on FakeTimeProvider so the midnight timer targets IST 00:00:01.
        harness.Settings.SetLastExchangeRateFetchTime((startUtc - DateTimeOffset.UnixEpoch).TotalSeconds);
        await harness.Settings.FlushAsync(ct);

        using AppState istState = new(
            harness.Settings,
            harness.HistoryStore,
            harness.UsageStore,
            harness.DictionaryStore,
            harness.StudioDraftStore,
            harness.GeminiClient,
            harness.AudioCapture,
            harness.AudioEncoder,
            harness.SoundCues,
            harness.HotkeySource,
            harness.ContextReader,
            harness.TextInserter,
            harness.Clipboard,
            harness.ForegroundWatcher,
            harness.ProcessInfo,
            harness.Time,
            harness.Dispatcher,
            enableSystemMonitors: true,
            exchangeRateService: harness.ExchangeRateService,
            secretStore: harness.SecretStore,
            localModelStore: harness.LocalModelStore,
            localEngineSupervisor: harness.LocalEngineSupervisor,
            ollamaFormatter: harness.OllamaFormatter);

        await harness.UsageStore.SaveAsync(
            [
                new UsageEvent(
                    timestamp: startUtc.AddMinutes(-5),
                    audioDurationSeconds: 30,
                    inputTokens: 100,
                    outputTokens: 50,
                    wordCount: 75,
                    isPolished: true,
                    estimatedCostUsd: 0.002),
            ],
            ct);
        await istState.InitializeAsync(ct);

        List<string?> changedProps = [];
        istState.PropertyChanged += (_, args) => changedProps.Add(args.PropertyName);

        Assert.Equal(1, istState.TodayUsage.SessionCount);
        Assert.Contains("150 WPM", istState.TodaySummaryText, StringComparison.Ordinal);

        // 10s advance reaches 00:00:00 IST — midnight refresh is at 00:00:01 IST (11s away).
        harness.Time.Advance(TimeSpan.FromSeconds(10));
        Assert.DoesNotContain(nameof(AppState.TodayUsage), changedProps);

        // +1s reaches 00:00:01 IST: notification fires and TodayUsage drops to 0 while Rolling24HourUsage keeps the event.
        harness.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.Contains(nameof(AppState.TodayUsage), changedProps);
        Assert.Contains(nameof(AppState.TodayCostFormatted), changedProps);
        Assert.Contains(nameof(AppState.TodaySummaryText), changedProps);
        Assert.Equal(0, istState.TodayUsage.SessionCount);
        Assert.Equal("No dictations today", istState.TodaySummaryText);
        Assert.Equal(1, istState.Rolling24HourUsage.SessionCount);

        // Verify next midnight refresh also fires 24 hours later.
        changedProps.Clear();
        harness.Time.Advance(TimeSpan.FromHours(24));
        Assert.Contains(nameof(AppState.TodayUsage), changedProps);
    }

    /// <summary>Verifies FX caching (24h + same day), yesterday boundary, force refresh, 350ms settle delay, offline fallback, cancellation, and real ExchangeRateService integration.</summary>
    [Fact(Timeout = 5000)]
    public async Task ExchangeRateCacheForceRefresh350MsDelayOfflineAndCancellationBehaveCorrectly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        DateTimeOffset morning = new(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);
        using StateTestHarness harness = new(initialTime: morning);
        harness.Time.SetLocalTimeZone(TimeZoneInfo.Utc);
        await harness.State.InitializeAsync(ct);

        // 1. Cached today (<24h and same local day) skips network fetch and sets "Updated today at h:mm tt".
        DateTimeOffset cachedAt = new(2026, 12, 1, 8, 15, 0, TimeSpan.Zero);
        harness.Settings.SetLastExchangeRateFetchTime((cachedAt - DateTimeOffset.UnixEpoch).TotalSeconds);
        harness.State.UsdToInrRate = 86.40;
        await harness.State.RefreshExchangeRateAsync(force: false, cancellationToken: ct);
        Assert.Equal(0, harness.ExchangeRateService.CallCount);
        Assert.Equal("Updated today at 8:15 AM", harness.State.ExchangeRateFetchStatus);
        Assert.False(harness.State.IsFetchingExchangeRate);

        // 2. Cached yesterday at 23:00 while now is 01:00 today (<24h elapsed, NOT same calendar day) MUST refresh!
        harness.Time.SetUtcNow(new DateTimeOffset(2026, 12, 2, 1, 0, 0, TimeSpan.Zero));
        DateTimeOffset yesterdayLate = new(2026, 12, 1, 23, 0, 0, TimeSpan.Zero);
        harness.Settings.SetLastExchangeRateFetchTime((yesterdayLate - DateTimeOffset.UnixEpoch).TotalSeconds);
        harness.ExchangeRateService.NextResult = new ExchangeRateResult(87.456, "ExchangeRate-API");

        Task refreshTask = harness.State.RefreshExchangeRateAsync(force: false, cancellationToken: ct);
        Assert.True(harness.State.IsFetchingExchangeRate);
        Assert.Equal("Fetching live FX rates", harness.State.ExchangeRateFetchStatus);

        // Duplicate call while already fetching is ignored.
        harness.State.RefreshExchangeRate(force: true);
        Assert.Equal(1, harness.ExchangeRateService.CallCount);

        // 350ms settle delay matching macOS.
        harness.Time.Advance(TimeSpan.FromMilliseconds(349));
        Assert.True(harness.State.IsFetchingExchangeRate);
        harness.Time.Advance(TimeSpan.FromMilliseconds(1));
        await refreshTask;

        Assert.False(harness.State.IsFetchingExchangeRate);
        Assert.Equal(87.46, harness.State.UsdToInrRate);
        Assert.Equal(new DateTimeOffset(2026, 12, 2, 1, 0, 0, TimeSpan.Zero).AddMilliseconds(350), harness.State.LastExchangeRateUpdateTime);
        Assert.Equal("Updated at 1:00 AM (ExchangeRate-API)", harness.State.ExchangeRateFetchStatus);

        // 3. Force=true bypasses today's fresh cache, and offline (null) keeps cached rate and sets offline status.
        harness.ExchangeRateService.NextResult = null;
        Task offlineTask = harness.State.RefreshExchangeRateAsync(force: true, cancellationToken: ct);
        Assert.True(harness.State.IsFetchingExchangeRate);
        harness.Time.Advance(TimeSpan.FromMilliseconds(350));
        await offlineTask;
        Assert.False(harness.State.IsFetchingExchangeRate);
        Assert.Equal(87.46, harness.State.UsdToInrRate);
        Assert.Equal("Using cached rate (offline)", harness.State.ExchangeRateFetchStatus);

        // 4. Caller cancellation mid-fetch resets IsFetchingExchangeRate cleanly and throws OperationCanceledException.
        TaskCompletionSource fxEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<ExchangeRateResult?> hungFx = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.ExchangeRateService.FetchHandler = token =>
        {
            fxEntered.TrySetResult();
            return hungFx.Task.WaitAsync(token);
        };
        using CancellationTokenSource cancelCts = new();
        Task cancelledFx = harness.State.RefreshExchangeRateAsync(force: true, cancellationToken: cancelCts.Token);
        await fxEntered.Task.WaitAsync(ct);
        await cancelCts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledFx);
        Assert.False(harness.State.IsFetchingExchangeRate);

        // 5. Real ExchangeRateService wired via FakeHttpMessageHandler (no real network) works end-to-end.
        TestTimeProvider httpTime = new();
        httpTime.SetUtcNow(new DateTimeOffset(2026, 12, 2, 14, 5, 0, TimeSpan.Zero));
        using FakeHttpMessageHandler handler = new(httpTime, (_, _) =>
            ScriptedHttpResponse.Json(HttpStatusCode.OK, """{"rates":{"INR":88.124}}"""));
        using ExchangeRateService realServiceOverFakeHttp = new(handler, httpTime);
        using AppState wiredState = new(
            harness.Settings,
            harness.HistoryStore,
            harness.UsageStore,
            harness.DictionaryStore,
            harness.StudioDraftStore,
            harness.GeminiClient,
            harness.AudioCapture,
            harness.AudioEncoder,
            harness.SoundCues,
            harness.HotkeySource,
            harness.ContextReader,
            harness.TextInserter,
            harness.Clipboard,
            harness.ForegroundWatcher,
            harness.ProcessInfo,
            httpTime,
            harness.Dispatcher,
            enableSystemMonitors: false,
            exchangeRateService: new ExchangeRateServiceAdapter(realServiceOverFakeHttp),
            secretStore: harness.SecretStore,
            localModelStore: harness.LocalModelStore,
            localEngineSupervisor: harness.LocalEngineSupervisor,
            ollamaFormatter: harness.OllamaFormatter);

        Task realRefresh = wiredState.RefreshExchangeRateAsync(force: true, cancellationToken: ct);
        httpTime.Advance(TimeSpan.FromMilliseconds(350));
        await realRefresh;
        Assert.Equal(88.12, wiredState.UsdToInrRate);
        Assert.Equal("Updated at 2:05 PM (ExchangeRate-API)", wiredState.ExchangeRateFetchStatus);
    }

    /// <summary>Verifies offline/error/cancellation/concurrency FX paths, Usage commands, midnight DST transitions, and disposal safety.</summary>
    [Fact(Timeout = 5000)]
    public async Task ExchangeRateFailuresConcurrencyMidnightDstAndUsageCommandsAreHandledCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        DateTimeOffset now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        using StateTestHarness harness = new(enableSystemMonitors: true, initialTime: now);
        harness.Time.SetLocalTimeZone(TimeZoneInfo.Utc);
        await harness.State.InitializeAsync(ct);
        harness.Time.Advance(TimeSpan.FromMilliseconds(350));
        Assert.False(harness.State.IsFetchingExchangeRate);

        // Concurrent FX call skips duplicate in-flight request cleanly.
        int callsBeforeConcurrency = harness.ExchangeRateService.CallCount;
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.ExchangeRateService.FetchHandler = async token =>
        {
            entered.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return null;
        };

        using CancellationTokenSource firstCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        Task firstRefresh = harness.State.RefreshExchangeRateAsync(force: true, cancellationToken: firstCts.Token);
        await entered.Task.WaitAsync(ct);
        Assert.True(harness.State.IsFetchingExchangeRate);
        await harness.State.RefreshExchangeRateAsync(force: true, cancellationToken: ct); // skipped while in flight
        Assert.Equal(callsBeforeConcurrency + 1, harness.ExchangeRateService.CallCount);

        await firstCts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => firstRefresh);
        Assert.False(harness.State.IsFetchingExchangeRate);

        // Synchronous offline null rate sets cached fallback status deterministically after 350ms settle delay.
        harness.ExchangeRateService.FetchHandler = null;
        harness.ExchangeRateService.NextResult = null;
        Task nullRefresh = harness.State.RefreshExchangeRateAsync(force: true, cancellationToken: ct);
        harness.Time.Advance(TimeSpan.FromMilliseconds(350));
        await nullRefresh;
        Assert.False(harness.State.IsFetchingExchangeRate);
        Assert.Equal("Using cached rate (offline)", harness.State.ExchangeRateFetchStatus);

        // Throwing FX service falls back cleanly.
        harness.ExchangeRateService.FetchHandler = _ => Task.FromException<ExchangeRateResult?>(new HttpRequestException("offline"));
        await harness.State.RefreshExchangeRateAsync(force: true, cancellationToken: ct);
        Assert.False(harness.State.IsFetchingExchangeRate);
        Assert.Equal("Using cached rate (offline)", harness.State.ExchangeRateFetchStatus);

        // Usage commands execute cleanly with synchronous mock handler.
        harness.ExchangeRateService.FetchHandler = null;
        harness.ExchangeRateService.NextResult = new(87.25, "ExchangeRate-API");
        int beforeSessions = harness.State.TotalUsage.SessionCount;
        harness.State.RecordUsageEvent(10.0, 50, 20, 25, true, GeminiModelInfo.TranscriptionModelId, GeminiModelInfo.RewritingModelId, 0.004);
        Assert.Equal(beforeSessions + 1, harness.State.TotalUsage.SessionCount);

        // Non-positive FX rate falls back to cached offline status.
        harness.ExchangeRateService.NextResult = new(0.0, "ZeroRate");
        Task zeroRateRefresh = harness.State.RefreshExchangeRateAsync(force: true, cancellationToken: ct);
        harness.Time.Advance(TimeSpan.FromMilliseconds(350));
        await zeroRateRefresh;
        Assert.Equal("Using cached rate (offline)", harness.State.ExchangeRateFetchStatus);

        harness.ExchangeRateService.NextResult = new(87.25, "ExchangeRate-API");
        harness.State.RefreshExchangeRate(force: false);
        harness.Time.Advance(TimeSpan.FromMilliseconds(350));
        harness.State.RefreshExchangeRateCommand.Execute(null);
        harness.Time.Advance(TimeSpan.FromMilliseconds(350));
        harness.State.ResetUsageCommand.Execute(null);
        Assert.Equal(0, harness.State.TotalUsage.SessionCount);

        // ComputeDelayUntilNextMidnightRefresh handles < 00:00:01 on the same day AND DST spring-forward invalid midnight.
        DateTimeOffset beforeOneSecond = new(2026, 12, 1, 0, 0, 0, 250, TimeSpan.Zero);
        Assert.Equal(TimeSpan.FromSeconds(1), AppState.ComputeDelayUntilNextMidnightRefresh(beforeOneSecond, TimeZoneInfo.Utc));

        TimeZoneInfo midnightDstZone = TimeZoneInfo.CreateCustomTimeZone(
            "TEST-DST",
            TimeSpan.Zero,
            "Test Midnight DST",
            "Test Daylight",
            "Test Daylight",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                    new DateTime(2026, 1, 1),
                    new DateTime(2028, 12, 31),
                    TimeSpan.FromHours(1),
                    TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 0, 0, 0), 11, 1),
                    TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 0, 0, 0), 2, 15))
            ]);
        TimeSpan dstDelay = AppState.ComputeDelayUntilNextMidnightRefresh(
            new DateTimeOffset(2027, 10, 31, 12, 0, 0, TimeSpan.Zero),
            midnightDstZone);
        Assert.Equal(TimeSpan.FromHours(12) + TimeSpan.FromSeconds(1), dstDelay);

        harness.Time.SetLocalTimeZone(midnightDstZone);
        harness.Time.SetUtcNow(new DateTimeOffset(2027, 11, 1, 12, 0, 0, TimeSpan.Zero));
        Assert.Equal(0, harness.State.TodayUsage.SessionCount);

        // Re-running InitializeAsync reschedules timers; post-dispose calls remain safe no-ops.
        await harness.State.InitializeAsync(ct);
        harness.Time.Advance(TimeSpan.FromMilliseconds(350));
        harness.State.Dispose();
        harness.State.ResetUsage();
        harness.State.RefreshExchangeRate(force: true);
        await harness.State.RefreshExchangeRateAsync(force: true, cancellationToken: ct);
    }

    private sealed class ExchangeRateServiceAdapter(ExchangeRateService inner) : IExchangeRateService
    {
        public Task<ExchangeRateResult?> FetchUsdToInrRateAsync(CancellationToken cancellationToken = default) =>
            inner.FetchUsdToInrRateAsync(cancellationToken);
    }
}
