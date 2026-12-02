using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Svaram.State;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Kills remaining non-trivial mutants across Svaram.State orchestration, usage, delivery, Studio, transforms, and lifecycle paths.</summary>
public sealed class StateMutationKillerTests
{
    /// <summary>Verifies InlineUiDispatcher thread access, null/cancellation guards, and CloudConnectionState edge factory values.</summary>
    [Fact(Timeout = 5000)]
    public async Task DispatcherAndCloudConnectionStateEnforceGuardsAndDefaults()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        InlineUiDispatcher dispatcher = new();
        Assert.True(dispatcher.HasThreadAccess);

        Assert.Throws<ArgumentNullException>(() => dispatcher.Enqueue(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => dispatcher.InvokeAsync(null!, ct));

        using CancellationTokenSource canceledCts = new();
        await canceledCts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            dispatcher.InvokeAsync(static () => { }, canceledCts.Token));

        int executed = 0;
        dispatcher.Enqueue(() => executed++);
        await dispatcher.InvokeAsync(() => executed++, ct);
        Assert.Equal(2, executed);

        Assert.Equal(string.Empty, CloudConnectionState.Idle.Message);
        Assert.Equal(string.Empty, CloudConnectionState.Error(null!).Message);
        Assert.Equal("bad gateway", CloudConnectionState.Error("bad gateway").Message);
        Assert.Equal(0, CloudConnectionState.Connected(-5).ModelCount);
        Assert.Equal(3, CloudConnectionState.Connected(3).ModelCount);
    }

    /// <summary>Verifies PropertyChanged, CanExecuteChanged, FloatingPillVisibilityChanged, monitors, InitializeAsync saves, and Dispose lifecycle.</summary>
    [Fact(Timeout = 5000)]
    public async Task PropertiesMonitorsHookFailureAndInitializePersistenceWorkCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        DateTimeOffset initialTime = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        using StateTestHarness monitorHarness = new(enableSystemMonitors: true, initialTime: initialTime);

        Assert.Equal(1, monitorHarness.AudioCapture.RefreshPermissionCount);
        Assert.True(monitorHarness.HotkeySource.IsMonitoring);
        Assert.True(monitorHarness.State.IsHotkeyHookInstalled);
        Assert.Equal(AppState.PastingReadyStatus, monitorHarness.State.PastingStatusLabel);

        // Old history entry triggers NeedsSave = true and expired pruning during InitializeAsync.
        string expiredJson = $$"""[{"id":"{{Guid.NewGuid()}}","timestamp":"2020-01-01T00:00:00Z","duration":1.0,"mode":"direct","modelId":"gemini-2.5-flash","targetAppName":"Notes","originalTranscript":"old","structuredOutput":"old","latencyMs":10}]""";
        await File.WriteAllTextAsync(monitorHarness.Paths.HistoryFilePath, expiredJson, ct);
        await File.WriteAllTextAsync(monitorHarness.Paths.UsageFilePath, """[{"timestamp":"2026-12-01T09:00:00Z","audioDurationSeconds":1.0,"inputTokens":5,"outputTokens":5,"wordCount":1,"isPolished":false,"modelStt":"gemini-2.5-flash","estimatedCostUsd":0.001}]""", ct);

        await monitorHarness.State.InitializeAsync(ct);
        await monitorHarness.State.FlushStorageAsync(ct);
        Assert.Contains(monitorHarness.State.History, static r => r.TargetAppName == "Antigravity");

        // Exercise PropertyChanged and CanExecuteChanged wiring.
        HashSet<string> changedProps = [];
        monitorHarness.State.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is not null)
            {
                changedProps.Add(args.PropertyName);
            }
        };

        int clearCanExecCount = 0;
        int copyCanExecCount = 0;
        int formatCanExecCount = 0;
        int quickCanExecCount = 0;
        monitorHarness.State.ClearStudioDraftCommand.CanExecuteChanged += (_, _) => clearCanExecCount++;
        monitorHarness.State.CopyStudioDraftCommand.CanExecuteChanged += (_, _) => copyCanExecCount++;
        monitorHarness.State.FormatStudioDraftCommand.CanExecuteChanged += (_, _) => formatCanExecCount++;
        monitorHarness.State.CreateCardFromQuickTextCommand.CanExecuteChanged += (_, _) => quickCanExecCount++;

        monitorHarness.State.SelectedModelId = "custom-model";
        Assert.Equal("custom-model", monitorHarness.State.SelectedModelId);
        Assert.Equal(GeminiModelInfo.TranscriptionModelId, monitorHarness.State.EffectiveModelId);
        monitorHarness.State.SelectedModelId = "  ";
        Assert.Equal(GeminiModelInfo.TranscriptionModelId, monitorHarness.State.SelectedModelId);

        monitorHarness.State.IsStylePresetsExpanded = true;
        monitorHarness.State.IsPromptEditorExpanded = true;
        monitorHarness.State.SelectedMode = OutputMode.Direct;
        Assert.False(monitorHarness.State.IsStylePresetsExpanded);
        Assert.False(monitorHarness.State.IsPromptEditorExpanded);

        monitorHarness.State.ActiveDictationTarget = DictationTarget.Studio;
        monitorHarness.State.PillState = PillIndicatorState.ListeningLocked;
        Assert.False(monitorHarness.State.ShouldShowFloatingPill);
        monitorHarness.State.ActiveDictationTarget = DictationTarget.External;
        Assert.True(monitorHarness.State.ShouldShowFloatingPill);
        monitorHarness.State.PillState = PillIndicatorState.Resting;
        monitorHarness.State.ActiveDictationTarget = DictationTarget.Studio;
        monitorHarness.State.PillState = PillIndicatorState.ListeningLocked;
        monitorHarness.State.PillState = PillIndicatorState.Resting;
        Assert.Equal(DictationTarget.External, monitorHarness.State.ActiveDictationTarget);
        Assert.Contains(true, monitorHarness.FloatingPillVisibilityTransitions);
        Assert.Contains(false, monitorHarness.FloatingPillVisibilityTransitions);

        monitorHarness.State.StudioDraft = "draft";
        Assert.True(monitorHarness.State.ClearStudioDraftCommand.CanExecute(null));
        Assert.True(monitorHarness.State.CopyStudioDraftCommand.CanExecute(null));
        Assert.True(monitorHarness.State.FormatStudioDraftCommand.CanExecute(null));
        Assert.True(clearCanExecCount > 0 && copyCanExecCount > 0 && formatCanExecCount > 0);

        monitorHarness.State.QuickComposeText = "quick";
        Assert.True(monitorHarness.State.CreateCardFromQuickTextCommand.CanExecute(null));
        Assert.True(quickCanExecCount > 0);

        monitorHarness.State.HistorySearchQuery = "nomatch";
        Assert.Contains(nameof(AppState.FilteredHistory), changedProps);

        // Hook installation failure branch + owned DefaultExchangeRateService disposal path.
        using StateTestHarness hookFailHarness = new(enableSystemMonitors: false, initialTime: initialTime);
        hookFailHarness.HotkeySource.StartMonitoringException = new InvalidOperationException("hook blocked");
        using AppState ownedFxState = new(
            settingsStore: hookFailHarness.Settings,
            historyStore: hookFailHarness.HistoryStore,
            usageStore: hookFailHarness.UsageStore,
            dictionaryStore: hookFailHarness.DictionaryStore,
            studioDraftStore: hookFailHarness.StudioDraftStore,
            composeClient: hookFailHarness.ComposeClient,
            audioCapture: hookFailHarness.AudioCapture,
            audioEncoder: hookFailHarness.AudioEncoder,
            soundCues: hookFailHarness.SoundCues,
            hotkeySource: hookFailHarness.HotkeySource,
            contextReader: hookFailHarness.ContextReader,
            textInserter: hookFailHarness.TextInserter,
            clipboard: hookFailHarness.Clipboard,
            foregroundWatcher: hookFailHarness.ForegroundWatcher,
            processInfo: hookFailHarness.ProcessInfo,
            timeProvider: hookFailHarness.Time,
            uiDispatcher: hookFailHarness.Dispatcher,
            enableSystemMonitors: true,
            logSink: hookFailHarness.Logs.Add,
            exchangeRateService: null);

        Assert.False(ownedFxState.IsHotkeyHookInstalled);
        Assert.False(ownedFxState.IsPastingReady);
        Assert.Equal(AppState.PastingUnavailableStatus, ownedFxState.PastingStatusLabel);
        Assert.Contains(ownedFxState.SetupSteps, s => s.Id == SetupStepID.Accessibility && s.Detail == AppState.SetupPastingHookFailedDetail);
        Assert.Contains(hookFailHarness.Logs, l => l.EventName == "hotkey_hook_failed");

        // Complete setup updates HasCompletedSetup + SetupSteps notifications.
        HashSet<string> setupProps = [];
        ownedFxState.PropertyChanged += (_, a) =>
        {
            if (a.PropertyName is not null)
            {
                setupProps.Add(a.PropertyName);
            }
        };
        ownedFxState.OpenSetup();
        ownedFxState.CompleteSetup();
        Assert.Contains(nameof(AppState.HasCompletedSetup), setupProps);
        Assert.Contains(nameof(AppState.SetupSteps), setupProps);

        // Disposed instance must be completely safe and no-op for mutators.
        ownedFxState.Dispose();
        ownedFxState.Dispose();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => ownedFxState.InitializeAsync(ct));
        ownedFxState.StartVoiceSession();
        ownedFxState.FinishVoiceSession();
        ownedFxState.CancelVoiceSession();
        ownedFxState.ToggleVoiceSessionFromUi();
        ownedFxState.ToggleEnhancePrompt(Guid.NewGuid());
        ownedFxState.StartEnhancingPrompt(Guid.NewGuid());
        ownedFxState.ClearStudioDraft();
        ownedFxState.ClearHistory();
        ownedFxState.PurgeExpiredHistory();
        ownedFxState.PreviewFloatingPill(1.0);
    }

    /// <summary>Verifies external delivery branches: own-field paste, elevated PID clipboard-only, focus restore, and clipboard restore.</summary>
    [Fact(Timeout = 5000)]
    public async Task ExternalDeliveryHandlesOwnFieldElevatedTargetFocusRestoreAndClipboardRestore()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        harness.State.AutoPasteIntoActiveApp = true;
        harness.State.RestoreClipboardAfterPaste = true;
        harness.State.SelectedTab = HubTab.Studio;
        harness.State.SelectedMode = OutputMode.Polish;

        // 1. Own process + own text field focused + non-Transcripts tab -> PasteIntoOwnField.
        harness.ProcessInfo.CurrentProcessId = 1000;
        harness.ForegroundWatcher.IsOwnTextFieldFocused = true;
        harness.ContextReader.BaselineResult = new ActiveAppContext("Svaram", "svaram.exe", "General", processIdentifier: 1000);
        harness.ContextReader.EnrichedResult = new ActiveAppContext("Svaram", "svaram.exe", "General", processIdentifier: 1000);
        harness.Clipboard.CurrentSnapshot = new ClipboardSnapshot([new ClipboardFormatData(13, "CF_UNICODETEXT", new byte[] { 1, 0, 0, 0 })]);
        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(new ComposeDictationResult(
            "raw", "own field text", "Polished", "Polished", new GeminiUsageMetadata(5, 5, 10), "2026-11-30.1"));

        await harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct);
        await harness.State.FinishVoiceSessionAsync(ct);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Single(harness.TextInserter.OwnFieldPastes);
        Assert.Equal("own field text", harness.TextInserter.OwnFieldPastes[0]);
        Assert.Empty(harness.TextInserter.ExternalPastes);
        Assert.Equal(0, harness.ForegroundWatcher.TryRestoreCount);

        // Advance past clipboard restore delay while sequence matches -> restores previous snapshot.
        harness.Time.Advance(ClipboardRestorePolicy.RestoreDelay);
        Assert.Equal(1, harness.Clipboard.RestoreCount);

        // 2. External elevated process -> skips TryRestoreTargetFocus and writes clipboard only (no paste).
        harness.ForegroundWatcher.IsOwnTextFieldFocused = false;
        harness.ProcessInfo.ElevatedProcessIds.Add(3000);
        harness.ContextReader.BaselineResult = new ActiveAppContext("AdminTool", "admintool.exe", "General", processIdentifier: 3000);
        harness.ContextReader.EnrichedResult = new ActiveAppContext("AdminTool", "admintool.exe", "General", processIdentifier: 3000);
        harness.Clipboard.WrittenTexts.Clear();

        await harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct);
        await harness.State.FinishVoiceSessionAsync(ct);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Empty(harness.TextInserter.ExternalPastes);
        Assert.Contains(harness.Clipboard.WrittenTexts, static w => w.Text == "own field text" && w.ExcludeFromHistory);
        Assert.Equal(SystemStrings.CopiedElevatedTarget, harness.State.PillState.Message);

        // 3. Non-elevated external process that lost focus -> restores focus and external-pastes; log assertions verify events.
        harness.ProcessInfo.ElevatedProcessIds.Remove(3000);
        harness.ContextReader.BaselineResult = new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 4000);
        harness.ContextReader.EnrichedResult = new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 4000);
        harness.ForegroundWatcher.ForegroundMatchesTarget = false;
        harness.ForegroundWatcher.TryRestoreResult = true;

        await harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct);
        await harness.State.FinishVoiceSessionAsync(ct);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Equal(1, harness.ForegroundWatcher.TryRestoreCount);
        Assert.Single(harness.TextInserter.ExternalPastes);
        Assert.Contains(harness.Logs, static l => l.EventName == "dictation_completed");
        Assert.Contains(harness.Logs, static l => l.EventName == "dictation_stage_timings");

        harness.Time.Advance(TimeSpan.FromSeconds(10));
        await harness.State.FlushStorageAsync(ct);
    }

    /// <summary>Verifies UsageHistory inclusive boundaries, DST midnight refresh math, FX caching/hydration, and offline error recovery.</summary>
    [Fact(Timeout = 5000)]
    public async Task UsageBoundariesMidnightDstAndExchangeRateCacheAreAccurate()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        DateTimeOffset utcNow = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
        using StateTestHarness harness = new(initialTime: utcNow);

        DateTimeOffset startOfToday = new(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset cutoff24h = utcNow.AddDays(-1);
        DateTimeOffset beforeToday = startOfToday.AddTicks(-1);
        DateTimeOffset beforeCutoff = cutoff24h.AddTicks(-1);

        List<UsageEvent> seeded =
        [
            new(Guid.NewGuid(), startOfToday, 2.0, 10, 5, 1, false, GeminiModelInfo.DefaultModelId, null, 0.01),
            new(Guid.NewGuid(), beforeToday, 2.0, 10, 5, 1, false, GeminiModelInfo.DefaultModelId, null, 0.02),
            new(Guid.NewGuid(), cutoff24h, 2.0, 10, 5, 1, false, GeminiModelInfo.DefaultModelId, null, 0.04),
            new(Guid.NewGuid(), beforeCutoff, 2.0, 10, 5, 1, false, GeminiModelInfo.DefaultModelId, null, 0.08),
        ];
        await harness.UsageStore.SaveAsync(seeded, ct);
        await harness.State.InitializeAsync(ct);

        Assert.Equal(0.01, harness.State.TodayUsage.EstimatedCostUsd, 6);
        Assert.Equal(0.07, harness.State.Rolling24HourUsage.EstimatedCostUsd, 6);
        Assert.Equal(0.15, harness.State.TotalUsage.EstimatedCostUsd, 6);

        // ComputeDelayUntilNextMidnightRefresh exact time-of-day and DST invalid midnight cases.
        Assert.Equal(
            TimeSpan.FromSeconds(1),
            AppState.ComputeDelayUntilNextMidnightRefresh(new DateTimeOffset(2026, 12, 2, 0, 0, 0, 500, TimeSpan.Zero), TimeZoneInfo.Utc));
        Assert.Equal(
            TimeSpan.FromDays(1),
            AppState.ComputeDelayUntilNextMidnightRefresh(new DateTimeOffset(2026, 12, 2, 0, 0, 1, TimeSpan.Zero), TimeZoneInfo.Utc));

        TimeZoneInfo dstMidnightInvalidZone = TimeZoneInfo.CreateCustomTimeZone(
            "TestDstMidnight",
            TimeSpan.Zero,
            "TestDstMidnight",
            "Standard",
            "Daylight",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                    new DateTime(2026, 1, 1),
                    new DateTime(2026, 12, 31),
                    TimeSpan.FromHours(1),
                    TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 0, 0, 0), 6, 1),
                    TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 10, 1)),
            ]);
        TimeSpan dstDelay = AppState.ComputeDelayUntilNextMidnightRefresh(
            new DateTimeOffset(2026, 5, 31, 12, 0, 0, TimeSpan.Zero),
            dstMidnightInvalidZone);
        Assert.True(dstDelay > TimeSpan.FromHours(11));

        // Non-finite UsdToInrRate is ignored; finite rate + currency change notify formatted cost properties.
        double previousRate = harness.State.UsdToInrRate;
        harness.State.UsdToInrRate = double.NaN;
        Assert.Equal(previousRate, harness.State.UsdToInrRate);

        List<string?> costProps = [];
        harness.State.PropertyChanged += (_, a) => costProps.Add(a.PropertyName);
        harness.State.UsdToInrRate = 85.5;
        harness.State.SelectedCurrency = UsageCurrency.Inr;
        Assert.Contains(nameof(AppState.TodayCostFormatted), costProps);
        Assert.Contains(nameof(AppState.TodaySummaryText), costProps);

        // Hydrate same-day cached exchange rate via InitializeAsync + RefreshExchangeRateAsync(force: false) -> "Updated today at ...".
        double recentEpoch = (utcNow.AddHours(-1) - DateTimeOffset.UnixEpoch).TotalSeconds;
        harness.Settings.SetLastExchangeRateFetchTime(recentEpoch);
        await harness.Settings.FlushAsync(ct);
        await harness.State.InitializeAsync(ct);
        Assert.StartsWith("Updated today at ", harness.State.ExchangeRateFetchStatus, StringComparison.Ordinal);

        await harness.State.RefreshExchangeRateAsync(force: false, ct);
        Assert.StartsWith("Updated today at ", harness.State.ExchangeRateFetchStatus, StringComparison.Ordinal);

        // Offline / failing exchange rate refresh sets offline status and resets IsFetchingExchangeRate.
        harness.ExchangeRateService.FetchHandler = _ => throw new HttpRequestException("offline");
        Task failRefresh = harness.State.RefreshExchangeRateAsync(force: true, ct);
        harness.Time.Advance(TimeSpan.FromMilliseconds(500));
        await failRefresh;
        Assert.False(harness.State.IsFetchingExchangeRate);
        Assert.Equal("Using cached rate (offline)", harness.State.ExchangeRateFetchStatus);

        // Rounding branch in RefreshExchangeRateAsync.
        harness.ExchangeRateService.FetchHandler = _ => Task.FromResult<ExchangeRateResult?>(new ExchangeRateResult(88.255, "ECB"));
        Task okRefresh = harness.State.RefreshExchangeRateAsync(force: true, ct);
        harness.Time.Advance(TimeSpan.FromMilliseconds(500));
        await okRefresh;
        Assert.Equal(88.26, harness.State.UsdToInrRate, 4);
        Assert.Contains("(ECB)", harness.State.ExchangeRateFetchStatus, StringComparison.Ordinal);
    }

    /// <summary>Verifies History, Studio Quick Compose/Format, AAC fallback, voice Enhance follow-up, and Transcript variant/delete flows.</summary>
    [Fact(Timeout = 5000)]
    public async Task StudioHistoryEnhanceAndTransformsKillBranchAndLogMutants()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        Assert.Throws<ArgumentNullException>(() => harness.State.PrependHistory(null!));
        Assert.Throws<ArgumentNullException>(() => harness.State.CopyRecord(null!));

        // 1. Studio Format in Direct mode with empty AppName falls back to "Svaram Studio" and null token counts.
        harness.ContextReader.BaselineResult = new ActiveAppContext(string.Empty);
        harness.ContextReader.EnrichedResult = new ActiveAppContext(string.Empty);
        harness.State.SelectedMode = OutputMode.Direct;
        harness.State.StudioDraft = "hello studio";
        await harness.State.FormatStudioDraftAsync(ct);

        DictationRecord studioRec = harness.State.History[0];
        Assert.Equal(6, harness.State.History.Count);
        Assert.Equal("Svaram Studio", studioRec.TargetAppName);
        Assert.Null(studioRec.PromptTokens);
        Assert.Null(studioRec.EstimatedCostUsd);
        Assert.Contains(harness.Logs, static l => l.EventName == "quick_format_completed");

        // Advance clipboard/studio copied timer (1.6s).
        Task copyDraftTask = harness.State.CopyStudioDraftAsync(ct);
        Assert.True(harness.State.StudioDraftCopied);
        harness.Time.Advance(TimeSpan.FromSeconds(2));
        await copyDraftTask;
        Assert.False(harness.State.StudioDraftCopied);

        // 2. Quick Compose in Polish mode records token metrics + emits failure log on exception.
        string nextTransformText = "Make this cleaner.";
        Exception? nextTransformException = null;
        harness.ComposeClient.TransformHandler = (_, _, _) =>
            nextTransformException is not null
                ? Task.FromException<string>(nextTransformException)
                : Task.FromResult(nextTransformText);

        harness.State.SelectedMode = OutputMode.Polish;
        harness.State.QuickComposeText = "make this cleaner";
        await harness.State.CreateCardFromQuickTextAsync(ct);
        Assert.Equal(7, harness.State.History.Count);

        harness.State.QuickComposeText = "will fail";
        nextTransformException = ComposeServiceException.Timeout("slow");
        await harness.State.CreateCardFromQuickTextAsync(ct);
        Assert.Contains(harness.Logs, static l => l.EventName == "quick_format_failed");
        nextTransformException = null;

        // 3. Variant transform success + failure + ToggleShowOriginal + CopyRecord + DeleteHistoryRecord repair selection.
        DictationRecord target = harness.State.History[0];
        harness.State.SelectedTranscriptRecordId = target.Id;
        harness.State.PendingDeleteRecordId = target.Id;

        harness.State.ToggleShowOriginal(target.Id);
        Assert.True(harness.State.History[0].IsShowingOriginal);

        harness.ComposeClient.SmartTransformHandler = (_, _, _) =>
            Task.FromResult(new ComposeSmartTransformResult("Smart out", "Bullet Points", "Bullet Points", null, null));
        await harness.State.SelectOrGenerateVariantAsync(target.Id, OutputMode.SmartContextual, ct);
        Assert.Contains(harness.Logs, static l => l.EventName == "variant_transform_completed");

        nextTransformException = ComposeServiceException.NetworkError("offline");
        await harness.State.SelectOrGenerateVariantAsync(target.Id, OutputMode.Formal, ct);
        Assert.Contains(harness.Logs, static l => l.EventName == "variant_transform_failed");
        nextTransformException = null;

        Task copyRecTask = harness.State.CopyRecordAsync(harness.State.History[0], ct);
        Assert.Equal(harness.State.History[0].Id, harness.State.CopiedRecordId);
        harness.Time.Advance(TimeSpan.FromSeconds(2));
        await copyRecTask;
        Assert.Null(harness.State.CopiedRecordId);

        harness.State.DeleteHistoryRecord(target.Id);
        Assert.Null(harness.State.PendingDeleteRecordId);
        Assert.NotEqual(target.Id, harness.State.SelectedTranscriptRecordId);

        // 4. Voice Enhance follow-up accumulates tokens & cost onto existing record, and non-letter noise aborts cleanly.
        DictationRecord enhanceTarget = harness.State.History[0] with
        {
            Id = Guid.NewGuid(),
            Timestamp = harness.Time.GetUtcNow().AddSeconds(1),
            ActiveMode = OutputMode.Polish,
            PromptTokens = 10,
            CandidateTokens = 5,
            EstimatedCostUsd = 0.001,
        };
        harness.State.PrependHistory(enhanceTarget);
        DictationRecord latestTarget = harness.State.History[0];

        Assert.False(AppState.IsMeaningfulFollowUp("123 !@#"));
        Assert.True(AppState.IsMeaningfulFollowUp("अच्छा"));

        ComposeDictationResult nextAudioResult = new(
            "123 !", "123 !", "Direct Transcript", "Direct Transcript", new GeminiUsageMetadata(4, 2, 6), null);
        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(nextAudioResult);

        harness.State.StartEnhancingPrompt(latestTarget.Id);
        await harness.State.FinishVoiceSessionAsync(ct);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);

        nextAudioResult = new ComposeDictationResult(
            "make shorter", "make shorter", "Direct Transcript", "Direct Transcript", new GeminiUsageMetadata(20, 10, 30), null);
        nextTransformText = "Short version.";
        harness.State.ToggleEnhancePrompt(latestTarget.Id);
        await harness.State.FinishVoiceSessionAsync(ct);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);

        DictationRecord? enhanced = harness.State.History.FirstOrDefault(r => r.Id == latestTarget.Id);
        Assert.NotNull(enhanced);
        Assert.Equal("Short version.", enhanced.DisplayedText);
        Assert.True(enhanced.PromptTokens > latestTarget.PromptTokens);
        Assert.Contains(harness.Logs, static l => l.EventName == "enhance_completed");

        // 5. Audio encoder failure / empty output falls back to WAV; PreviewFloatingPill(NaN/0), SilenceTimedOut, Interrupted, and ClearHistory.
        harness.AudioEncoder.ExceptionToThrow = new InvalidOperationException("codec error");
        await harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct);
        await harness.State.FinishVoiceSessionAsync(ct);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Equal("audio/wav", harness.ComposeClient.ProcessAudioCalls[^1].MimeType);
        harness.AudioEncoder.ExceptionToThrow = null;

        harness.State.PreviewFloatingPill(double.NaN);
        Assert.True(harness.State.PillState.IsListening);
        harness.State.PreviewFloatingPill(0);
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // Short tap + no-speech + mic interrupted log events.
        harness.AudioCapture.NextStopResult = new AudioCaptureResult(new byte[] { 1, 2, 3 }, 0.1, false, -90, -90);
        await harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct);
        await harness.State.FinishVoiceSessionAsync(ct);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Contains(harness.Logs, static l => l.EventName == "voice_session_short_tap");

        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSilentCapture(2.0);
        await harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct);
        await harness.State.FinishVoiceSessionAsync(ct);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Contains(harness.Logs, static l => l.EventName == "voice_session_no_speech");

        await harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct);
        harness.AudioCapture.RaiseInterrupted();
        Assert.Contains(harness.Logs, static l => l.EventName == "mic_interrupted");

        harness.State.ClearStudioDraft();
        Assert.Equal(string.Empty, harness.State.StudioDraft);
        harness.State.ClearHistory();
        Assert.Empty(harness.State.History);

        harness.Time.Advance(TimeSpan.FromSeconds(10));
        await harness.State.FlushStorageAsync(ct);
    }
}
