using Svaram.AI;
using Svaram.Models;
using Svaram.State;
using Svaram.Stores;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Kills remaining non-trivial mutants across AppState commands, storage persistence, delivery guards, transforms, Enhance, and disposed/unbind invariants.</summary>
public sealed class StateDisposedAndEdgeMutationKillerTests
{
    /// <summary>Verifies every IRelayCommand CanExecute predicate and Execute action mutates state cleanly.</summary>
    [Fact(Timeout = 15_000)]
    public async Task AllRelayCommandsEnforceCanExecutePredicatesAndExecuteTargets()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new(enableSystemMonitors: true);
        await harness.State.InitializeAsync(ct).WaitAsync(TimeSpan.FromSeconds(4), ct);

        // Wait deterministically for initial FX refresh (if started by InitializeAsync) to settle.
        if (harness.State.IsFetchingExchangeRate)
        {
            TaskCompletionSource initFxIdle = new(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnInitFx(object? _, System.ComponentModel.PropertyChangedEventArgs a)
            {
                if (a.PropertyName == nameof(AppState.IsFetchingExchangeRate) && !harness.State.IsFetchingExchangeRate)
                {
                    initFxIdle.TrySetResult();
                }
            }

            harness.State.PropertyChanged += OnInitFx;
            if (!harness.State.IsFetchingExchangeRate)
            {
                initFxIdle.TrySetResult();
            }

            harness.Time.Advance(TimeSpan.FromMilliseconds(500));
            await initFxIdle.Task.WaitAsync(TimeSpan.FromSeconds(4), ct);
            harness.State.PropertyChanged -= OnInitFx;
        }

        Assert.False(harness.State.RetryLastFailedDictationCommand.CanExecute(null));
        Assert.False(harness.State.ClearStudioDraftCommand.CanExecute(null));
        Assert.False(harness.State.CopyStudioDraftCommand.CanExecute(null));
        Assert.False(harness.State.FormatStudioDraftCommand.CanExecute(null));
        Assert.False(harness.State.CreateCardFromQuickTextCommand.CanExecute(null));

        // Whitespace draft enables Clear only, not Copy or Format.
        harness.State.StudioDraft = "   ";
        Assert.True(harness.State.ClearStudioDraftCommand.CanExecute(null));
        Assert.False(harness.State.CopyStudioDraftCommand.CanExecute(null));
        Assert.False(harness.State.FormatStudioDraftCommand.CanExecute(null));

        // Non-whitespace draft enables Clear, Copy, Format.
        harness.State.StudioDraft = "draft text";
        Assert.True(harness.State.CopyStudioDraftCommand.CanExecute(null));
        Assert.True(harness.State.FormatStudioDraftCommand.CanExecute(null));

        // In-flight quick transform disables Format and CreateCardFromQuickText.
        harness.State.QuickComposeText = "hello";
        Assert.True(harness.State.CreateCardFromQuickTextCommand.CanExecute(null));
        TaskCompletionSource<string> slowFormat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.GeminiClient.TransformHandler = (_, _, _) => slowFormat.Task;
        harness.State.SelectedMode = OutputMode.Polish;
        TaskCompletionSource formatDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnFormatChanged(object? _, System.ComponentModel.PropertyChangedEventArgs a)
        {
            if (a.PropertyName == nameof(AppState.IsQuickTransforming) && !harness.State.IsQuickTransforming)
            {
                formatDone.TrySetResult();
            }
        }

        harness.State.PropertyChanged += OnFormatChanged;
        harness.State.FormatStudioDraftCommand.Execute(null);
        Assert.False(harness.State.FormatStudioDraftCommand.CanExecute(null));
        Assert.False(harness.State.CreateCardFromQuickTextCommand.CanExecute(null));
        slowFormat.SetResult("Formatted draft.");
        harness.GeminiClient.TransformHandler = null;
        if (!harness.State.IsQuickTransforming)
        {
            formatDone.TrySetResult();
        }

        await formatDone.Task.WaitAsync(TimeSpan.FromSeconds(4), ct);
        harness.State.PropertyChanged -= OnFormatChanged;

        await harness.State.FlushStorageAsync(ct).WaitAsync(TimeSpan.FromSeconds(4), ct);

        harness.State.CopyStudioDraftCommand.Execute(null);
        harness.Time.Advance(TimeSpan.FromSeconds(2));
        harness.State.FlushStudioDraftCommand.Execute(null);
        await harness.State.FlushStorageAsync(ct).WaitAsync(TimeSpan.FromSeconds(4), ct);

        harness.State.ClearStudioDraftCommand.Execute(null);
        Assert.Equal(string.Empty, harness.State.StudioDraft);

        harness.State.QuickComposeText = "quick card";
        TaskCompletionSource quickDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnQuickChanged(object? _, System.ComponentModel.PropertyChangedEventArgs a)
        {
            if (a.PropertyName == nameof(AppState.IsQuickTransforming) && !harness.State.IsQuickTransforming)
            {
                quickDone.TrySetResult();
            }
        }

        harness.State.PropertyChanged += OnQuickChanged;
        harness.State.CreateCardFromQuickTextCommand.Execute(null);
        if (!harness.State.IsQuickTransforming)
        {
            quickDone.TrySetResult();
        }

        await quickDone.Task.WaitAsync(TimeSpan.FromSeconds(4), ct);
        harness.State.PropertyChanged -= OnQuickChanged;

        await harness.State.FlushStorageAsync(ct).WaitAsync(TimeSpan.FromSeconds(4), ct);
        Assert.Equal(string.Empty, harness.State.QuickComposeText);

        // ToggleStudioDictation, Start, Cancel, Finish, PreviewFloatingPill commands.
        harness.State.StopTailPaddingSeconds = 0.0;
        harness.State.PreviewFloatingPillCommand.Execute(null);
        Assert.True(harness.State.PillState.IsListening);
        harness.State.CancelVoiceSessionCommand.Execute(null);
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        harness.State.ToggleStudioDictationCommand.Execute(null);
        Assert.True(harness.AudioCapture.IsRecording);
        harness.State.FinishVoiceSessionCommand.Execute(null);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct).WaitAsync(TimeSpan.FromSeconds(4), ct);

        harness.State.StartVoiceSessionCommand.Execute(null);
        Assert.True(harness.AudioCapture.IsRecording);
        harness.State.CancelVoiceSessionCommand.Execute(null);

        harness.State.ToggleVoiceSessionFromUiCommand.Execute(null);
        Assert.True(harness.AudioCapture.IsRecording);
        harness.State.ToggleVoiceSessionFromUiCommand.Execute(null);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct).WaitAsync(TimeSpan.FromSeconds(4), ct);

        // RetryLastFailedDictationCommand CanExecute true after failure, then Execute retries.
        harness.GeminiClient.ProcessAudioHandler = (_, _, _, _) =>
            Task.FromException<GeminiDictationResult>(GeminiServiceException.NetworkError("drop"));
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct).WaitAsync(TimeSpan.FromSeconds(4), ct);
        Assert.True(harness.State.RetryLastFailedDictationCommand.CanExecute(null));
        harness.GeminiClient.ProcessAudioHandler = null;
        harness.State.RetryLastFailedDictationCommand.Execute(null);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct).WaitAsync(TimeSpan.FromSeconds(4), ct);
        Assert.False(harness.State.RetryLastFailedDictationCommand.CanExecute(null));

        // Navigation, settings, vocabulary, Gemini key verification, FX, usage, and history commands.
        harness.State.NavigateToShortcutSettingsCommand.Execute(null);
        harness.State.NavigateToUsageSettingsCommand.Execute(null);
        Assert.Equal(1, harness.State.ScrollToShortcutSettingsTrigger);
        Assert.Equal(1, harness.State.ScrollToUsageSettingsTrigger);

        harness.State.OpenSetupCommand.Execute(null);
        Assert.Equal(HubTab.Guide, harness.State.SelectedTab);
        harness.State.CompleteSetupCommand.Execute(null);
        Assert.True(harness.State.HasCompletedSetup);

        harness.State.NewDictionaryWord = "CommandTerm";
        harness.State.AddDictionaryTermFromUiCommand.Execute(null);
        Assert.Contains("CommandTerm", harness.State.DictionaryTerms);
        harness.State.RemoveDictionaryTermCommand.Execute("CommandTerm");
        Assert.DoesNotContain("CommandTerm", harness.State.DictionaryTerms);

        harness.State.ApiKey = "AIza-command-key";
        harness.State.VerifyAndSaveApiKeyCommand.Execute(null);
        Assert.True(harness.State.ApiKeyVerificationState.IsValid);

        TaskCompletionSource fxDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnFxChanged(object? _, System.ComponentModel.PropertyChangedEventArgs a)
        {
            if (a.PropertyName == nameof(AppState.IsFetchingExchangeRate) && !harness.State.IsFetchingExchangeRate)
            {
                fxDone.TrySetResult();
            }
        }

        harness.State.PropertyChanged += OnFxChanged;
        harness.State.RefreshExchangeRateCommand.Execute(null);
        harness.Time.Advance(TimeSpan.FromMilliseconds(500));
        if (!harness.State.IsFetchingExchangeRate)
        {
            fxDone.TrySetResult();
        }

        await fxDone.Task.WaitAsync(TimeSpan.FromSeconds(4), ct);
        harness.State.PropertyChanged -= OnFxChanged;
        Assert.False(harness.State.IsFetchingExchangeRate);

        harness.State.ResetUsageCommand.Execute(null);
        Assert.Empty(harness.State.UsageHistory);

        harness.State.ClearHistoryCommand.Execute(null);
        Assert.Empty(harness.State.History);
        await harness.State.FlushStorageAsync(ct).WaitAsync(TimeSpan.FromSeconds(4), ct);
    }

    /// <summary>Verifies StudioDraft debounce cancellation, History/Usage disk writes on Initialize and mutators, and FX monitor startup.</summary>
    [Fact(Timeout = 15_000)]
    public async Task StorageDebounceDiskWritesAndInitializeNeedsSavePersistAccurately()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        DateTimeOffset start = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        using StateTestHarness harness = new(enableSystemMonitors: true, initialTime: start);

        // Seed history with 1 valid + 1 expired entry (NeedsSave via expiredPurged) and unsorted usage entries.
        DictationRecord recentRec = DictationRecord.Create(
            2.0, OutputMode.Direct, GeminiModelInfo.DefaultModelId, "Notes", "recent", "recent", 10,
            timeProvider: new OffsetTimeProvider(start.AddHours(-1)));
        DictationRecord oldRec = DictationRecord.Create(
            2.0, OutputMode.Direct, GeminiModelInfo.DefaultModelId, "Notes", "old", "old", 10,
            timeProvider: new OffsetTimeProvider(start.AddDays(-30)));
        await harness.HistoryStore.SaveAsync([recentRec, oldRec], ct);
        await File.WriteAllTextAsync(
            harness.Paths.UsageFilePath,
            """[{"id":"00000000-0000-0000-0000-000000000001","timestamp":"2026-12-01T08:00:00Z","audioDurationSeconds":2.0,"inputTokens":1,"outputTokens":2,"wordCount":3,"isPolished":false,"modelStt":"m","estimatedCostUsd":0.01},{"id":"00000000-0000-0000-0000-000000000002","timestamp":"2026-12-01T09:00:00Z","audioDurationSeconds":2.0,"inputTokens":1,"outputTokens":2,"wordCount":3,"isPolished":false,"modelStt":"m","estimatedCostUsd":0.02}]""",
            ct);

        harness.ExchangeRateService.NextResult = new ExchangeRateResult(86.4, "ECB");
        await harness.State.InitializeAsync(ct).WaitAsync(TimeSpan.FromSeconds(4), ct);
        harness.Time.Advance(TimeSpan.FromMilliseconds(500));
        await harness.State.FlushStorageAsync(ct);

        // Verify NeedsSave re-persisted pruned history cleanly on disk and Initialize triggered initial FX refresh.
        HistoryLoadResult reloadedHistory = await new HistoryStore(harness.Paths, harness.Settings, harness.Time).LoadAsync(ct);
        Assert.Single(reloadedHistory.Records);
        Assert.Equal(recentRec.Id, reloadedHistory.Records[0].Id);
        Assert.True(harness.ExchangeRateService.CallCount >= 1);

        // Debounce test: rapid updates cancel earlier save; only second draft is saved after 400ms total.
        harness.State.StudioDraft = "first draft";
        harness.Time.Advance(TimeSpan.FromMilliseconds(200));
        harness.State.StudioDraft = "second draft";
        harness.Time.Advance(TimeSpan.FromMilliseconds(200));
        Assert.Equal(string.Empty, await new StudioDraftStore(harness.Paths, harness.Time).LoadAsync(ct));

        harness.Time.Advance(TimeSpan.FromMilliseconds(250));
        await harness.State.FlushStorageAsync(ct);
        Assert.Equal("second draft", await new StudioDraftStore(harness.Paths, harness.Time).LoadAsync(ct));

        // Pre-canceled FlushStorageAsync throws OperationCanceledException.
        using CancellationTokenSource canceledCts = new();
        await canceledCts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => harness.State.FlushStorageAsync(canceledCts.Token));
    }

    /// <summary>Verifies Dispose unbinds events and every mutating method/callback is a strict no-op once disposed.</summary>
    [Fact(Timeout = 15_000)]
    public async Task DisposeUnbindsCallbacksAndBlocksAllSubsequentMutations()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new(enableSystemMonitors: true);
        await harness.State.InitializeAsync(ct).WaitAsync(TimeSpan.FromSeconds(4), ct);

        DictationRecord seedRec = harness.State.History[0];
        harness.State.StudioDraft = "keep intact";
        harness.State.SelectedTab = HubTab.Transcripts;
        harness.State.AddDictionaryTerm("KeepTerm");
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);
        await harness.State.FlushStorageAsync(ct);

        // Record exact baseline before Dispose.
        int historyCount = harness.State.History.Count;
        int usageCount = harness.State.UsageHistory.Count;
        int clipWrites = harness.Clipboard.WrittenTexts.Count;
        int audioCalls = harness.GeminiClient.ProcessAudioCalls.Count;
        int transformCalls = harness.GeminiClient.TransformCalls.Count;
        int fxCalls = harness.ExchangeRateService.CallCount;
        int abortCues = harness.SoundCues.AbortCount;
        int cancelCapture = harness.AudioCapture.CancelCount;
        int refreshPerm = harness.AudioCapture.RefreshPermissionCount;
        int reqPerm = harness.AudioCapture.RequestPermissionCount;

        harness.State.Dispose();

        // Invoke every public mutator and event source after Dispose.
        harness.HotkeySource.RaiseStartRequested();
        harness.HotkeySource.RaisePromoteToLockedRequested();
        harness.HotkeySource.RaiseStopRequested();
        harness.HotkeySource.RaiseCancelRequested();
        harness.AudioCapture.RaiseSilenceTimedOut();
        harness.AudioCapture.RaiseInterrupted();
        harness.AudioCapture.RaiseLevelsChanged([0.1, 0.2]);

        harness.State.StartVoiceSession();
        harness.State.FinishVoiceSession();
        harness.State.CancelVoiceSession();
        harness.State.HandleNoSpeechAbort("ignored");
        harness.State.ToggleVoiceSessionFromUi();
        harness.State.ToggleEnhancePrompt(seedRec.Id);
        harness.State.StartEnhancingPrompt(seedRec.Id);
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        harness.State.RetryLastFailedDictation();
        harness.State.PrependHistory(seedRec with { Id = Guid.NewGuid() });
        harness.State.PurgeExpiredHistory();
        harness.State.ClearHistory();
        harness.State.ClearStudioDraft();
        harness.State.InsertIntoStudioDraft("nope");
        harness.State.CopyStudioDraft();
        await harness.State.CopyStudioDraftAsync(ct);
        harness.State.FormatStudioDraft();
        await harness.State.FormatStudioDraftAsync(ct);
        harness.State.ToggleStudioDictation();
        await harness.State.ToggleStudioDictationAsync(ct);
        harness.State.CreateCardFromQuickText();
        await harness.State.CreateCardFromQuickTextAsync(ct);
        harness.State.FlushStudioDraft();
        await harness.State.FlushStudioDraftAsync(ct);
        harness.State.SelectOrGenerateVariant(seedRec.Id, OutputMode.Formal);
        await harness.State.SelectOrGenerateVariantAsync(seedRec.Id, OutputMode.Formal, ct);
        harness.State.ToggleShowOriginal(seedRec.Id);
        harness.State.CopyRecord(seedRec);
        await harness.State.CopyRecordAsync(seedRec, ct);
        harness.State.DeleteHistoryRecord(seedRec.Id);
        harness.State.OpenSetup();
        harness.State.CompleteSetup();
        harness.State.PrepareLaunchTab();
        Assert.False(await harness.State.RequestMicrophonePermissionAsync(ct));
        harness.State.RefreshMicrophonePermissionState();
        harness.State.UpdateHotkeyHookStatus(false);
        harness.State.SetPreset("formal", OutputMode.Formal);
        harness.State.SetInstruction("abc", OutputMode.Formal);
        harness.State.ResetInstruction(OutputMode.Formal);
        Assert.False(harness.State.AddDictionaryTerm("AnotherTerm"));
        harness.State.RemoveDictionaryTerm("KeepTerm");
        harness.State.AddDictionaryTermFromUi();
        harness.State.NavigateToShortcutSettings();
        harness.State.NavigateToUsageSettings();
        harness.State.VerifyAndSaveApiKey();
        await harness.State.VerifyAndSaveApiKeyAsync(ct);
        harness.State.ReplaceApiKey();
        await harness.State.PasteApiKeyFromClipboardAsync(ct);
        harness.State.RefreshLocalEngineStatuses();
        harness.State.RefreshCatalogModels();
        await harness.State.RefreshOllamaModelsAsync(ct);
        harness.State.RefreshExchangeRate(force: true);
        await harness.State.RefreshExchangeRateAsync(force: true, ct);
        harness.State.ResetUsage();
        harness.State.PreviewFloatingPill(2.0);

        Assert.False(harness.HotkeySource.IsMonitoring);
        Assert.Equal("keep intact", harness.State.StudioDraft);
        Assert.Equal(HubTab.Transcripts, harness.State.SelectedTab);
        Assert.Equal(historyCount, harness.State.History.Count);
        Assert.Equal(usageCount, harness.State.UsageHistory.Count);
        Assert.Contains("KeepTerm", harness.State.DictionaryTerms);
        Assert.Equal(clipWrites, harness.Clipboard.WrittenTexts.Count);
        Assert.Equal(audioCalls, harness.GeminiClient.ProcessAudioCalls.Count);
        Assert.Equal(transformCalls, harness.GeminiClient.TransformCalls.Count);
        Assert.Equal(fxCalls, harness.ExchangeRateService.CallCount);
        Assert.Equal(abortCues, harness.SoundCues.AbortCount);
        Assert.Equal(cancelCapture, harness.AudioCapture.CancelCount);
        Assert.Equal(refreshPerm, harness.AudioCapture.RefreshPermissionCount);
        Assert.Equal(reqPerm, harness.AudioCapture.RequestPermissionCount);
        Assert.Equal(0, harness.State.ScrollToShortcutSettingsTrigger);
        Assert.Equal(0, harness.State.ScrollToUsageSettingsTrigger);
    }

    /// <summary>Verifies Delivery edge guards, FX cache boundaries, Studio empty fallback/concurrency, Enhance guards, and Variant superseding.</summary>
    [Fact(Timeout = 15_000)]
    public async Task DeliveryStudioUsageFxTransformsAndEnhanceEdgeBranchesHold()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        DateTimeOffset now = new(2026, 12, 2, 14, 0, 0, TimeSpan.Zero);
        using StateTestHarness harness = new(initialTime: now);
        await harness.State.InitializeAsync(ct).WaitAsync(TimeSpan.FromSeconds(4), ct);

        // 1. AutoPaste=false writes clipboard only, skips focus restore and paste; RestoreClipboard=false skips snapshot.
        harness.State.AutoPasteIntoActiveApp = false;
        harness.State.RestoreClipboardAfterPaste = false;
        harness.ForegroundWatcher.ForegroundMatchesTarget = false;
        harness.ProcessInfo.ElevatedProcessIds.Add(0);
        harness.ContextReader.BaselineResult = new ActiveAppContext("Notes", "notes.exe", "General", processIdentifier: 0);
        harness.ContextReader.EnrichedResult = harness.ContextReader.BaselineResult;
        harness.GeminiClient.ProcessAudioHandler = (_, _, _, _) =>
            Task.FromResult(new GeminiDictationResult("raw", "clipped only", "Polish", "Clipped status", null));

        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(), DictationTarget.External);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Empty(harness.TextInserter.ExternalPastes);
        Assert.Empty(harness.TextInserter.OwnFieldPastes);
        Assert.Equal(0, harness.ForegroundWatcher.TryRestoreCount);
        Assert.Equal(0, harness.Clipboard.RestoreCount);
        Assert.Contains(harness.Clipboard.WrittenTexts, static w => w.Text == "clipped only");

        // 2. Own app with Transcripts tab selected must NOT self-paste into own field when focus is missing and restore fails.
        harness.State.AutoPasteIntoActiveApp = true;
        harness.State.SelectedTab = HubTab.Transcripts;
        harness.ForegroundWatcher.IsOwnTextFieldFocused = true;
        harness.ForegroundWatcher.ForegroundMatchesTarget = false;
        harness.ForegroundWatcher.TryRestoreResult = false;
        harness.ContextReader.BaselineResult = new ActiveAppContext("Svaram", "svaram.exe", "General", processIdentifier: harness.ProcessInfo.CurrentProcessId);
        harness.ContextReader.EnrichedResult = harness.ContextReader.BaselineResult;
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(), DictationTarget.External);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Empty(harness.TextInserter.OwnFieldPastes);
        Assert.Equal(SystemStrings.CopiedFocusLost, harness.State.PillState.Message);

        // 3. FX cache exact 86400s boundary triggers fresh fetch; non-same-day cache (<86400s across midnight) triggers fetch.
        DateTimeOffset boundaryNow = new(2026, 12, 3, 0, 30, 0, TimeSpan.Zero);
        harness.Time.SetUtcNow(boundaryNow);
        double thirtyMinAgoEpoch = (boundaryNow.AddHours(-1) - DateTimeOffset.UnixEpoch).TotalSeconds; // Yesterday 23:30 UTC -> < 86400s ago, different day!
        harness.Settings.SetLastExchangeRateFetchTime(thirtyMinAgoEpoch);
        int fxBefore = harness.ExchangeRateService.CallCount;
        Task fxDiffDayTask = harness.State.RefreshExchangeRateAsync(force: false, ct);
        harness.Time.Advance(TimeSpan.FromMilliseconds(500));
        await fxDiffDayTask;
        Assert.Equal(fxBefore + 1, harness.ExchangeRateService.CallCount);

        // Exact 86400s boundary at midnight must NOT hit cache.
        DateTimeOffset midnightNow = harness.Time.GetUtcNow();
        harness.Settings.SetLastExchangeRateFetchTime((midnightNow.AddSeconds(-86_400) - DateTimeOffset.UnixEpoch).TotalSeconds);
        int fxBeforeBoundary = harness.ExchangeRateService.CallCount;
        Task fxBoundaryTask = harness.State.RefreshExchangeRateAsync(force: false, ct);
        harness.Time.Advance(TimeSpan.FromMilliseconds(500));
        await fxBoundaryTask;
        Assert.Equal(fxBeforeBoundary + 1, harness.ExchangeRateService.CallCount);

        // 4. Studio: empty draft/quick compose no-ops, empty cleanedOut fallback, non-empty context AppName preserved, Selection at end boundary.
        List<StudioTextEditOperation> edits = [];
        harness.State.StudioTextEditRequested += (_, op) => edits.Add(op);
        harness.State.StudioDraft = string.Empty;
        harness.State.ClearStudioDraft();
        Assert.Empty(edits);
        await harness.State.CopyStudioDraftAsync(ct);
        await harness.State.FormatStudioDraftAsync(ct);

        harness.State.StudioDraft = "original draft";
        harness.State.StudioSelection = (harness.State.StudioDraft.Length, 0);
        harness.State.InsertIntoStudioDraft(" added");
        Assert.Contains(edits, static e => e.Kind == StudioTextEditKind.Insert);

        harness.State.ActiveContext = new ActiveAppContext("CustomApp", "custom.exe", "General", processIdentifier: 55);
        harness.State.SelectedMode = OutputMode.Polish;
        harness.State.QuickComposeText = "quick custom raw";
        harness.GeminiClient.TransformHandler = (_, _, _) => Task.FromResult(string.Empty);
        await harness.State.CreateCardFromQuickTextAsync(ct);
        Assert.Equal("CustomApp", harness.State.History[0].TargetAppName);
        Assert.Equal("quick custom raw", harness.State.History[0].DisplayedText);

        await harness.State.FormatStudioDraftAsync(ct);
        Assert.Equal("Svaram Studio", harness.State.History[0].TargetAppName);
        Assert.Equal("original draft added", harness.State.History[0].OriginalTranscript);

        // 5. Enhance same-record toggle while recording finishes session; non-existent record no-op; Transform empty/supersede/PropertyChanged.
        List<string?> transformProps = [];
        harness.State.PropertyChanged += (_, a) =>
        {
            if (a.PropertyName is nameof(AppState.TransformingRecordId) or nameof(AppState.TransformingRecordIds) or nameof(AppState.CopiedRecordId))
            {
                transformProps.Add(a.PropertyName);
            }
        };

        harness.State.StartEnhancingPrompt(Guid.NewGuid());
        Assert.Null(harness.State.EnhancingRecordId);

        DictationRecord rec = harness.State.History[0];
        harness.GeminiClient.ProcessAudioHandler = null;
        harness.State.ToggleEnhancePrompt(rec.Id);
        Assert.Equal(rec.Id, harness.State.EnhancingRecordId);
        harness.State.ToggleEnhancePrompt(rec.Id); // Same record -> calls FinishVoiceSession.
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);

        TaskCompletionSource<string> firstTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int callNum = 0;
        harness.GeminiClient.TransformHandler = (_, _, _) =>
        {
            callNum++;
            return callNum == 1 ? firstTcs.Task : Task.FromResult("Second variant wins.");
        };

        Task t1 = harness.State.SelectOrGenerateVariantAsync(rec.Id, OutputMode.ShortForm, ct);
        Task t2 = harness.State.SelectOrGenerateVariantAsync(rec.Id, OutputMode.LongForm, ct);
        firstTcs.SetResult("Stale variant must lose.");
        await Task.WhenAll(t1, t2);

        DictationRecord updated = Assert.Single(harness.State.History, r => r.Id == rec.Id);
        Assert.Equal("Second variant wins.", updated.DisplayedText);
        Assert.Contains(nameof(AppState.TransformingRecordId), transformProps);
        Assert.Contains(nameof(AppState.TransformingRecordIds), transformProps);
        Assert.Contains(nameof(AppState.CopiedRecordId), transformProps);

        await harness.State.FlushStorageAsync(ct);
    }

    private sealed class OffsetTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
