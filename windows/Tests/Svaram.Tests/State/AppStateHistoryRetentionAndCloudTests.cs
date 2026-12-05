using System.Net;
using Svaram.AI;
using Svaram.Models;
using Svaram.State;
using Svaram.SystemServices;
using Svaram.Tests.AI;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Verifies history prepend/200-cap/purge/clear, 60s retention sweep timer, and Gemini API key check with 10s UI timeout.</summary>
public sealed class AppStateHistoryRetentionAndCloudTests
{
    /// <summary>Ports AppStateAndStoresTests.historyLifecycleQuickComposeAndCloudCopy API key verification and clearHistory assertions.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "AppStateAndStoresTests.historyLifecycleQuickComposeAndCloudCopy")]
    public async Task VerifyAndSaveApiKeyAndClearHistoryMatchMacOS()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new(initialApiKey: null);
        await harness.State.InitializeAsync(ct);

        Assert.Equal(ApiKeyVerificationState.Idle, harness.State.ApiKeyVerificationState);

        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<IReadOnlyList<string>> checkTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.GeminiClient.VerifyApiKeyHandler = (apiKey, timeout, token) =>
        {
            Assert.Equal("AIza-test-verified-key", apiKey);
            Assert.Equal(TimeSpan.FromSeconds(10), timeout);
            entered.TrySetResult();
            return checkTcs.Task.WaitAsync(token);
        };

        harness.State.ApiKey = "AIza-test-verified-key";
        Task checkTask = harness.State.VerifyAndSaveApiKeyAsync(ct);
        await entered.Task.WaitAsync(ct);
        Assert.True(harness.State.ApiKeyVerificationState.IsVerifying);
        Assert.Equal(AppState.GeminiKeyCheckingMessage, harness.State.ApiKeyVerificationState.Message);

        checkTcs.SetResult(["gemini-2.5-pro", "gemini-3.5-flash-lite"]);
        await checkTask;

        Assert.True(harness.State.ApiKeyVerificationState.IsValid);
        Assert.Equal(2, harness.State.ApiKeyVerificationState.ModelCount);
        Assert.Equal(AppState.GeminiKeyReadyStatus, harness.State.ApiKeyVerificationState.Message);
        Assert.True(harness.State.IsApiKeySaved);
        Assert.Equal("AIza-test-verified-key", harness.SecretStore.LoadApiKey());
        Assert.Equal(["gemini-2.5-pro", "gemini-3.5-flash-lite"], harness.State.FetchedRemoteModels);

        // ClearHistory cancels active transforms, empties history, clears selections, and prevents starter resurrection.
        harness.State.PendingDeleteRecordId = harness.State.History[0].Id;
        harness.State.SelectedTranscriptRecordId = harness.State.History[0].Id;

        TaskCompletionSource rewriteStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<string> hungRewrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.GeminiClient.TransformHandler = (_, _, token) =>
        {
            rewriteStarted.TrySetResult();
            return hungRewrite.Task.WaitAsync(token);
        };
        Task inflightTransform = harness.State.SelectOrGenerateVariantAsync(harness.State.History[0].Id, OutputMode.Formal, ct);
        await rewriteStarted.Task.WaitAsync(ct);
        Assert.NotEmpty(harness.State.TransformingRecordIds);

        harness.State.ClearHistory();
        await inflightTransform;
        Assert.Empty(harness.State.History);
        Assert.Empty(harness.State.TransformingRecordIds);
        Assert.Null(harness.State.TransformingRecordId);
        Assert.Null(harness.State.PendingDeleteRecordId);
        Assert.Null(harness.State.SelectedTranscriptRecordId);
        Assert.True(harness.Settings.GetHasSeededStarterHistory());
        await harness.State.FlushStorageAsync(ct);

        using AppState reloaded = new(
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
            enableSystemMonitors: false,
            exchangeRateService: harness.ExchangeRateService,
            secretStore: harness.SecretStore,
            localModelStore: harness.LocalModelStore,
            localEngineSupervisor: harness.LocalEngineSupervisor,
            ollamaFormatter: harness.OllamaFormatter);
        await reloaded.InitializeAsync(ct);
        Assert.Empty(reloaded.History);
    }

    /// <summary>Verifies 10s Check timeout against real GeminiClient, HTTP 503 error state, out-of-order supersede, and caller cancellation.</summary>
    [Fact(Timeout = 5000)]
    public async Task ApiKeyCheckUses10SecondTimeoutMapsErrorsSupersedesAndCancelsCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TestTimeProvider time = new();
        int scenario = 0;
        TaskCompletionSource hangEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using FakeHttpMessageHandler handler = new(time, (_, _) => scenario switch
        {
            0 => new ScriptedHttpResponse
            {
                HangForever = true,
                OnRequestReceived = _ => hangEntered.TrySetResult(),
            },
            1 => ScriptedHttpResponse.Json(HttpStatusCode.ServiceUnavailable, """{"error":{"message":"Service busy"}}"""),
            _ => ScriptedHttpResponse.Json(HttpStatusCode.OK, """{"models":[{"name":"models/gemini-3.5-flash-lite"}]}"""),
        });

        using GeminiClient directClient = new(
            primaryHandler: handler,
            hedgePolicy: HedgePolicy.Disabled,
            timeProvider: time);

        using StateTestHarness harness = new();
        using AppState state = new(
            harness.Settings,
            harness.HistoryStore,
            harness.UsageStore,
            harness.DictionaryStore,
            harness.StudioDraftStore,
            directClient,
            harness.AudioCapture,
            harness.AudioEncoder,
            harness.SoundCues,
            harness.HotkeySource,
            harness.ContextReader,
            harness.TextInserter,
            harness.Clipboard,
            harness.ForegroundWatcher,
            harness.ProcessInfo,
            time,
            harness.Dispatcher,
            enableSystemMonitors: false,
            exchangeRateService: harness.ExchangeRateService,
            secretStore: new InMemorySecretStore(),
            localModelStore: harness.LocalModelStore,
            localEngineSupervisor: harness.LocalEngineSupervisor,
            ollamaFormatter: harness.OllamaFormatter);

        state.ApiKey = "AIza-state-check-key";

        // 1. 10s UI-bound timeout (NOT 90s) transitions to Invalid state with timeout copy.
        scenario = 0;
        Task timeoutCheck = state.VerifyAndSaveApiKeyAsync(ct);
        await hangEntered.Task.WaitAsync(ct);
        await time.WaitForTimerAsync(TimeSpan.FromSeconds(10), ct);
        time.Advance(TimeSpan.FromSeconds(10));
        await timeoutCheck;

        Assert.True(state.ApiKeyVerificationState.IsInvalid);
        Assert.Equal("Service error (408): Connectivity check timed out.", state.ApiKeyVerificationState.Message);

        // 2. HTTP 503 surfaces server message.
        scenario = 1;
        await state.VerifyAndSaveApiKeyAsync(ct);
        Assert.True(state.ApiKeyVerificationState.IsInvalid);
        Assert.Equal("Service error (503): Service busy", state.ApiKeyVerificationState.Message);

        // 3. Out-of-order completion & cancellation with FakeGeminiClient.
        TaskCompletionSource firstEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<IReadOnlyList<string>> firstSlow = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<IReadOnlyList<string>> secondFast = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int callIdx = 0;
        harness.GeminiClient.VerifyApiKeyHandler = (_, _, _) =>
        {
            if (Interlocked.Increment(ref callIdx) == 1)
            {
                firstEntered.TrySetResult();
                return firstSlow.Task;
            }

            return secondFast.Task;
        };

        harness.State.ApiKey = "AIza-out-of-order-key";
        Task firstCheck = harness.State.VerifyAndSaveApiKeyAsync(ct);
        await firstEntered.Task.WaitAsync(ct);
        Task secondCheck = harness.State.VerifyAndSaveApiKeyAsync(ct);
        secondFast.SetResult(["gemini-3.5-flash-lite"]);
        await secondCheck;
        Assert.True(harness.State.ApiKeyVerificationState.IsValid);

        // Late failure from superseded first check cannot overwrite second check's Valid state.
        firstSlow.SetException(GeminiServiceException.ApiError(500, "Stale error"));
        await firstCheck;
        Assert.True(harness.State.ApiKeyVerificationState.IsValid);
        Assert.Equal(["gemini-3.5-flash-lite"], harness.State.FetchedRemoteModels);

        // Caller cancellation resets Verifying -> Idle and throws OperationCanceledException.
        TaskCompletionSource thirdEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<IReadOnlyList<string>> thirdHung = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.GeminiClient.VerifyApiKeyHandler = (_, _, token) =>
        {
            thirdEntered.TrySetResult();
            return thirdHung.Task.WaitAsync(token);
        };
        using CancellationTokenSource cancelCts = new();
        Task cancelledCheck = harness.State.VerifyAndSaveApiKeyAsync(cancelCts.Token);
        await thirdEntered.Task.WaitAsync(ct);
        Assert.True(harness.State.ApiKeyVerificationState.IsVerifying);
        await cancelCts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledCheck);
        Assert.True(harness.State.ApiKeyVerificationState.IsIdle);
    }

    /// <summary>Verifies PrependHistory 200-item cap and 60s retention sweep timer driven by FakeTimeProvider.</summary>
    [Fact(Timeout = 5000)]
    public async Task Prepend200CapAnd60SecondRetentionSweepTimerWithFakeTimeProvider()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        DateTimeOffset start = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        using StateTestHarness harness = new(enableSystemMonitors: true, initialTime: start);
        await harness.State.InitializeAsync(ct);
        harness.State.ClearHistory();

        harness.State.HistoryRetention = HistoryRetentionOption.OneHour;
        for (int i = 0; i < 205; i++)
        {
            harness.State.PrependHistory(DictationRecord.Create(
                2.0,
                OutputMode.Direct,
                GeminiModelInfo.TranscriptionModelId,
                "Notepad",
                $"line {i}",
                $"Line {i}.",
                100,
                timeProvider: harness.Time));
        }

        Assert.Equal(200, harness.State.History.Count);
        Assert.Equal("Line 204.", harness.State.History[0].DisplayedText);

        // Advance 59m59s (59 ticks of 60s sweep): records created at t=0 are still within 1h cutoff.
        for (int m = 0; m < 59; m++)
        {
            harness.Time.Advance(TimeSpan.FromSeconds(60));
        }

        Assert.Equal(200, harness.State.History.Count);

        // Advance 59s -> 3599s (still valid), +1s -> 3600s (boundary <= 3600s still kept), then +60s -> 3660s triggers sweep and purges all 200.
        harness.Time.Advance(TimeSpan.FromSeconds(59));
        Assert.Equal(200, harness.State.History.Count);
        harness.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(200, harness.State.History.Count);
        harness.Time.Advance(TimeSpan.FromSeconds(60));
        Assert.Empty(harness.State.History);
    }

    /// <summary>Verifies cloud check failure/supersede/command, selection repair on purge, timer reschedule, and disposal guards.</summary>
    [Fact(Timeout = 5000)]
    public async Task CloudCheckErrorsSupersedingSelectionRepairAndDisposeSafetyWorkCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        DateTimeOffset start = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        using StateTestHarness harness = new(enableSystemMonitors: true, initialTime: start);
        await harness.State.InitializeAsync(ct);

        // Superseding verification check: first run is cancelled by second check and only second updates state.
        TaskCompletionSource firstEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int invocation = 0;
        harness.GeminiClient.VerifyApiKeyHandler = async (_, timeout, token) =>
        {
            Assert.Equal(TimeSpan.FromSeconds(10), timeout);
            int current = Interlocked.Increment(ref invocation);
            if (current == 1)
            {
                firstEntered.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return [];
            }

            return ["gemini-b", "gemini-a"];
        };

        harness.State.ApiKey = "AIza-supersede-key";
        Task firstCheck = harness.State.VerifyAndSaveApiKeyAsync(ct);
        await firstEntered.Task.WaitAsync(ct);
        await harness.State.VerifyAndSaveApiKeyAsync(ct);
        await firstCheck;
        Assert.Equal(ApiKeyVerificationKind.Valid, harness.State.ApiKeyVerificationState.Kind);
        Assert.Equal(["gemini-a", "gemini-b"], harness.State.FetchedRemoteModels);

        // Error path with GeminiServiceException surfaces statusCode in log and error message in state.
        harness.GeminiClient.VerifyApiKeyHandler = (_, _, _) =>
            Task.FromException<IReadOnlyList<string>>(GeminiServiceException.ApiError(503, "Service unavailable"));
        await harness.State.VerifyAndSaveApiKeyAsync(ct);
        Assert.Equal(ApiKeyVerificationKind.Invalid, harness.State.ApiKeyVerificationState.Kind);
        Assert.Equal("Service error (503): Service unavailable", harness.State.ApiKeyVerificationState.Message);
        Assert.Contains(harness.Logs, log => log.EventName == "api_key_verification_failed" && log.StatusCode == 503);

        // Commands execute cleanly.
        harness.State.VerifyAndSaveApiKey();
        harness.State.VerifyAndSaveApiKeyCommand.Execute(null);

        // HistoryRetention change / PurgeExpiredHistory repairs both PendingDeleteRecordId and SelectedTranscriptRecordId.
        harness.State.ClearHistory();
        harness.State.HistoryRetention = HistoryRetentionOption.ThirtyDays;
        DictationRecord expiredRec = DictationRecord.Create(
            1.0, OutputMode.Direct, GeminiModelInfo.TranscriptionModelId, "Notepad", "old", "Old.", 80, timeProvider: harness.Time);
        harness.State.PrependHistory(expiredRec);
        harness.Time.Advance(TimeSpan.FromMinutes(65));
        DictationRecord freshRec = DictationRecord.Create(
            1.0, OutputMode.Direct, GeminiModelInfo.TranscriptionModelId, "Notepad", "new", "New.", 90, timeProvider: harness.Time);
        harness.State.PrependHistory(freshRec);

        harness.State.PendingDeleteRecordId = expiredRec.Id;
        harness.State.SelectedTranscriptRecordId = expiredRec.Id;
        harness.State.HistoryRetention = HistoryRetentionOption.OneHour;
        harness.State.PurgeExpiredHistory();

        Assert.Single(harness.State.History);
        Assert.Null(harness.State.PendingDeleteRecordId);
        Assert.Equal(freshRec.Id, harness.State.SelectedTranscriptRecordId);

        // Execute ClearHistoryCommand.
        harness.State.ClearHistoryCommand.Execute(null);
        Assert.Empty(harness.State.History);

        // Post-dispose operations are safe no-ops.
        harness.State.Dispose();
        harness.State.PrependHistory(freshRec);
        harness.State.PurgeExpiredHistory();
        harness.State.ClearHistory();
        harness.State.VerifyAndSaveApiKey();
        await harness.State.VerifyAndSaveApiKeyAsync(ct);
    }
}
