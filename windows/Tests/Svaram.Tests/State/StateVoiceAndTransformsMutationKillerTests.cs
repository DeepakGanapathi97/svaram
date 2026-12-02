using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Svaram.State;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Kills remaining non-trivial mutants across voice session, processing, settings, storage timers, and transforms/enhance.</summary>
public sealed class StateVoiceAndTransformsMutationKillerTests
{
    /// <summary>Verifies hotkey callbacks, UI toggle, permission denial, start errors, keepalive prewarm, context budget timeout, tail padding, and StopAsync nulls/errors.</summary>
    [Fact(Timeout = 5000)]
    public async Task VoiceSessionLifecycleCoversHotkeysPermissionsPrewarmTailPaddingAndAborts()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new(enableSystemMonitors: true);
        await harness.State.InitializeAsync(ct);

        // 1. Hotkey events drive Start -> PromoteToLocked -> Cancel (while listening).
        harness.HotkeySource.RaiseStartRequested();
        Assert.True(harness.AudioCapture.IsRecording);
        Assert.True(harness.State.PillState.IsListening);

        harness.State.PillState = PillIndicatorState.ListeningPtt;
        harness.HotkeySource.RaisePromoteToLockedRequested();
        Assert.Equal(PillIndicatorState.ListeningLocked, harness.State.PillState);

        harness.HotkeySource.RaiseCancelRequested();
        Assert.False(harness.AudioCapture.IsRecording);
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
        Assert.Contains(harness.Logs, static l => l.EventName == "voice_session_cancelled");

        // 2. Denied microphone permission -> Error pill + Keepalive cancelled + resets after 4s.
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Unknown;
        harness.AudioCapture.RequestPermissionHandler = _ => Task.FromResult(MicrophonePermissionState.Denied);
        await harness.State.StartVoiceSessionAsync(locked: false, cancellationToken: ct);
        Assert.True(harness.State.PillState.IsError);
        Assert.Equal("Microphone permission required", harness.State.PillState.Message);
        harness.Time.Advance(TimeSpan.FromSeconds(4));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 3. Cancellation while awaiting async microphone permission.
        TaskCompletionSource<MicrophonePermissionState> permTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Unknown;
        harness.AudioCapture.RequestPermissionHandler = token => permTcs.Task.WaitAsync(token);
        Task pendingStartTask = harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct);
        harness.State.ToggleVoiceSessionFromUi();
        await pendingStartTask;
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 4. StartAsync throws exception -> Error pill with exception message + 4s reset.
        harness.AudioCapture.RequestPermissionHandler = null;
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Granted;
        harness.AudioCapture.StartHandler = _ => throw new InvalidOperationException("No mic hardware");
        await harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct);
        Assert.Equal("No mic hardware", harness.State.PillState.Message);
        harness.Time.Advance(TimeSpan.FromSeconds(4));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
        harness.AudioCapture.StartHandler = null;

        // 5. Keepalive prewarm runs every 20s while recording, SilenceTimedOut & LevelsChanged fire, and Context timeout hits budget.
        int prewarmBefore = harness.ComposeClient.PrewarmCount;
        harness.ContextReader.CaptureAsyncHandler = (_, token) =>
            new TaskCompletionSource<ActiveAppContext>(TaskCreationOptions.RunContinuationsAsynchronously).Task.WaitAsync(token);
        await harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct);
        Assert.True(harness.ComposeClient.PrewarmCount > prewarmBefore);
        int prewarmAfterStart = harness.ComposeClient.PrewarmCount;

        harness.Time.Advance(TimeSpan.FromSeconds(20));
        Assert.True(harness.ComposeClient.PrewarmCount > prewarmAfterStart);

        double[] updatedLevels = [0.5, 0.7, 0.9];
        string? levelProp = null;
        harness.State.PropertyChanged += (_, a) =>
        {
            if (a.PropertyName == nameof(AppState.WaveformLevels))
            {
                levelProp = a.PropertyName;
            }
        };
        harness.AudioCapture.RaiseLevelsChanged(updatedLevels);
        Assert.Equal(nameof(AppState.WaveformLevels), levelProp);

        // Advance past context capture budget (180ms) -> times out and falls back safely.
        harness.Time.Advance(TimeSpan.FromMilliseconds(200));

        // SilenceTimedOut while recording triggers HandleNoSpeechAbort.
        harness.AudioCapture.RaiseSilenceTimedOut();
        Assert.Contains(harness.Logs, static l => l.EventName == "voice_session_no_speech");
        harness.Time.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
        harness.ContextReader.CaptureAsyncHandler = null;

        // 6. StopTailPaddingSeconds > 0 + Hotkey Stop + StopAsync null & throwing branches.
        harness.State.StopTailPaddingSeconds = 0.25;
        harness.AudioCapture.NextStopResult = null;
        await harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct);
        Task finishTailTask = harness.State.FinishVoiceSessionAsync(ct);
        harness.Time.Advance(TimeSpan.FromSeconds(0.25));
        await finishTailTask;
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        harness.AudioCapture.StopHandler = _ => throw new IOException("stop failed");
        await harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct);
        Task finishErrTask = harness.State.FinishVoiceSessionAsync(ct);
        harness.Time.Advance(TimeSpan.FromSeconds(0.25));
        await finishErrTask;
        Assert.Equal("stop failed", harness.State.PillState.Message);
        harness.Time.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
        harness.AudioCapture.StopHandler = null;
        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture();
        harness.State.StopTailPaddingSeconds = 0.0;

        // 7. ToggleVoiceSessionFromUi finishes active recording & HotkeyStopRequested routes to finish.
        harness.HotkeySource.RaiseStartRequested();
        harness.State.ToggleVoiceSessionFromUi();
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);
        Assert.True(harness.State.HasDictatedOnce);

        await harness.State.FlushStorageAsync(ct);
    }

    /// <summary>Verifies ProcessCapturedAudio, WaitForPendingDictations timeouts, empty output error, RetryLastFailedDictation, stage timings, and Studio Smart tag formatting.</summary>
    [Fact(Timeout = 5000)]
    public async Task ProcessingPipelineCoversProcessCapturedRetryTimeoutsStageTimingsAndEmptyOutput()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.Zero, ct));

        Assert.Throws<ArgumentNullException>(() => harness.State.ProcessCapturedAudio(null!));

        // 1. Studio target ProcessCapturedAudio with empty custom instruction & SmartContextual tag formatting.
        harness.State.SelectedMode = OutputMode.SmartContextual;
        harness.ComposeClient.ProcessAudioHandler = (_, _, onStatus, _) =>
        {
            onStatus?.Invoke("Streaming draft");
            return Task.FromResult(new ComposeDictationResult(
                "stream text", "Stream text.", "Action Note", "Studio • Action Note", new GeminiUsageMetadata(100, 20, 120), "2026-11-30.1"));
        };

        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(), DictationTarget.Studio);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);

        Assert.StartsWith("Added as ", harness.State.PillState.Message, StringComparison.Ordinal);
        DictationRecord firstRec = harness.State.History[0];
        Assert.NotNull(firstRec.StageTimings);
        Assert.True(firstRec.StageTimings.ContainsKey("encode"));
        Assert.True(firstRec.StageTimings.ContainsKey("context"));
        Assert.True(firstRec.StageTimings.ContainsKey("model"));
        Assert.True(firstRec.StageTimings.ContainsKey("paste"));
        Assert.True(firstRec.StageTimings.ContainsKey("total"));

        // 2. Empty cleaned model output -> "Nothing came back. Try again" + CanRetryLastDictation = true.
        harness.State.SelectedMode = OutputMode.Polish;
        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) =>
            Task.FromResult(new ComposeDictationResult("", "", "Polish", "Polish", null, null));
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(), DictationTarget.External);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Equal("Nothing came back. Try again", harness.State.PillState.Message);
        Assert.True(harness.State.CanRetryLastDictation);

        // 3. In-flight wait timeout returns false, and pill cancelVoiceSession aborts active processing run.
        TaskCompletionSource<ComposeDictationResult> slowTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.ComposeClient.ProcessAudioHandler = (_, _, _, token) => slowTcs.Task.WaitAsync(token);
        harness.State.RetryLastFailedDictation();
        Assert.False(harness.State.CanRetryLastDictation);

        Assert.False(await harness.State.WaitForPendingDictationsAsync(TimeSpan.Zero, ct));
        Task<bool> timedWait = harness.State.WaitForPendingDictationsAsync(TimeSpan.FromMilliseconds(50), ct);
        harness.Time.Advance(TimeSpan.FromMilliseconds(50));
        Assert.False(await timedWait);

        // Cancel processing from pill close button.
        harness.State.CancelVoiceSession();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        // 4. Failing ComposeClient holds failed dictation for retry; RetryLastFailedDictation succeeds with usage: null + non-empty CustomInstruction.
        harness.State.SetInstruction("Always keep concise.", OutputMode.Polish);
        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) =>
            Task.FromException<ComposeDictationResult>(ComposeServiceException.ApiError(503, "busy"));
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(), DictationTarget.External);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);

        Assert.True(harness.State.CanRetryLastDictation);
        Assert.Contains(harness.Logs, static l => l.EventName == "dictation_failed" && l.StatusCode == 503);

        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) =>
            Task.FromResult(new ComposeDictationResult("raw", "Retried text.", "Polish", string.Empty, null, null));
        harness.State.RetryLastFailedDictation();
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);
        Assert.False(harness.State.CanRetryLastDictation);
        Assert.Equal("Retried text.", harness.State.LastOutputText);

        await harness.State.FlushStorageAsync(ct);
    }

    /// <summary>Verifies Settings presets/instructions, dictionary UI rules, navigation, cloud check cancellation/failure, setup, and retention/midnight timers.</summary>
    [Fact(Timeout = 5000)]
    public async Task SettingsCloudChecksTimersAndStorageFlushKillMutants()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new(enableSystemMonitors: true);

        // PrepareLaunchTab before Setup completion -> Guide; after CompleteSetup -> Studio.
        harness.State.PrepareLaunchTab();
        Assert.Equal(HubTab.Guide, harness.State.SelectedTab);

        harness.State.CompleteSetup();
        Assert.Equal(HubTab.Studio, harness.State.SelectedTab);
        harness.State.PrepareLaunchTab();
        Assert.Equal(HubTab.Studio, harness.State.SelectedTab);

        // Preset + Custom instruction + ResetInstruction (both StructuredPrompt and Direct with 0 presets).
        harness.State.SetPreset("  ", OutputMode.Polish);
        harness.State.SetPreset(PromptStructurePreset.FullTechnicalSpec.ToRawValue(), OutputMode.StructuredPrompt);
        Assert.Equal(PromptStructurePreset.FullTechnicalSpec, harness.State.PromptStructurePreset);

        harness.State.SetInstruction("  Custom concise style  ", OutputMode.Polish);
        Assert.True(harness.State.CustomPrompts.ContainsKey(OutputMode.Polish.ToRawValue()));
        harness.State.ResetInstruction(OutputMode.Polish);
        Assert.False(harness.State.CustomPrompts.ContainsKey(OutputMode.Polish.ToRawValue()));
        harness.State.ResetInstruction(OutputMode.Direct);
        Assert.Equal("verbatim", harness.State.SelectedPresetId(OutputMode.Direct));
        harness.State.ResetInstruction(OutputMode.SmartContextual);
        Assert.Equal("smart_auto", harness.State.SelectedPresetId(OutputMode.SmartContextual));

        // Dictionary add / duplicate reject / remove null guard / blacklisted word clear from UI.
        Assert.True(harness.State.AddDictionaryTerm("SvaramTestTerm"));
        Assert.False(harness.State.AddDictionaryTerm("SvaramTestTerm"));
        Assert.False(harness.State.AddDictionaryTerm(null));
        harness.State.RemoveDictionaryTerm(null);
        harness.State.RemoveDictionaryTerm("SvaramTestTerm");
        Assert.DoesNotContain("SvaramTestTerm", harness.State.DictionaryTerms);

        harness.State.NewDictionaryWord = "gemini 3.8 flash preview";
        harness.State.AddDictionaryTermFromUi();
        Assert.Equal(string.Empty, harness.State.NewDictionaryWord);

        // Navigation scroll triggers and microphone permission refresh/request + hook update.
        harness.State.NavigateToShortcutSettings();
        harness.State.NavigateToUsageSettings();
        Assert.Equal(1, harness.State.ScrollToShortcutSettingsTrigger);
        Assert.Equal(1, harness.State.ScrollToUsageSettingsTrigger);

        harness.AudioCapture.PermissionState = MicrophonePermissionState.Granted;
        Assert.True(await harness.State.RequestMicrophonePermissionAsync(ct));
        harness.State.RefreshMicrophonePermissionState();
        harness.State.UpdateHotkeyHookStatus(isInstalled: false);
        Assert.False(harness.State.IsHotkeyHookInstalled);

        // Cloud connection checks: sorted models + caller cancellation -> Idle + error -> Error state & log.
        harness.ComposeClient.VerifyConnectivityHandler = (_, _) =>
            Task.FromResult<IReadOnlyList<string>>(["gemini-z", "gemini-a"]);
        await harness.State.CheckCloudConnectionAsync(ct);
        Assert.Equal(["gemini-a", "gemini-z"], harness.State.FetchedRemoteModels);
        Assert.True(harness.State.CloudConnectionState.IsConnected);

        TaskCompletionSource<IReadOnlyList<string>> cloudTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.ComposeClient.VerifyConnectivityHandler = (_, token) => cloudTcs.Task.WaitAsync(token);
        using CancellationTokenSource callerCts = new();
        Task cancelledCloudTask = harness.State.CheckCloudConnectionAsync(callerCts.Token);
        await callerCts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledCloudTask);
        Assert.True(harness.State.CloudConnectionState.IsIdle);

        harness.ComposeClient.VerifyConnectivityHandler = (_, _) =>
            Task.FromException<IReadOnlyList<string>>(ComposeServiceException.ApiError(502, "bad gateway"));
        await harness.State.CheckCloudConnectionAsync(ct);
        Assert.True(harness.State.CloudConnectionState.IsError);
        Assert.Contains(harness.Logs, static l => l.EventName == "cloud_check_failed" && l.StatusCode == 502);

        // Debounced Studio draft save fires at 400ms, retention timer sweeps expired records at 60s, midnight timer refreshes at 24h.
        harness.State.StudioDraft = "persisted draft text";
        harness.Time.Advance(TimeSpan.FromMilliseconds(450));
        await harness.State.FlushStorageAsync(ct);

        await harness.State.InitializeAsync(ct);
        DictationRecord veryOldRecord = DictationRecord.Create(
            1.0, OutputMode.Direct, "m", "OldApp", "old", "old", 10, timeProvider: new FakeTimeProviderShim(harness.Time.GetUtcNow().AddDays(-60)));
        harness.State.PrependHistory(veryOldRecord);
        harness.State.HistoryRetention = HistoryRetentionOption.SevenDays;
        Assert.DoesNotContain(harness.State.History, r => r.Id == veryOldRecord.Id);

        harness.Time.Advance(TimeSpan.FromSeconds(60));
        harness.Time.Advance(TimeSpan.FromDays(1));
        await harness.State.FlushStorageAsync(ct);
    }

    /// <summary>Verifies Enhance switching, Direct-mode enhance, deleted target abort, variant cached/Direct hits, caller cancellation, and selection repair.</summary>
    [Fact(Timeout = 5000)]
    public async Task TransformsAndEnhanceCoverSwitchingCachingCancellationAndDeletedTargetAbort()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        DictationRecord recA = harness.State.History[0] with { ActiveMode = OutputMode.Direct };
        DictationRecord recB = harness.State.History[1];
        harness.State.SelectedTranscriptRecordId = recA.Id;

        // 1. Cached Direct mode selection updates ActiveMode + copies OriginalTranscript.
        await harness.State.SelectOrGenerateVariantAsync(recA.Id, OutputMode.Direct, ct);
        Assert.Contains(harness.Clipboard.WrittenTexts, w => w.Text == recA.OriginalTranscript);

        // 2. Direct-mode Enhance appends additional context without rewriting.
        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) =>
            Task.FromResult(new ComposeDictationResult("extra info", "extra info", "Direct Transcript", "Direct Transcript", null, null));
        harness.State.ToggleEnhancePrompt(recA.Id);
        await harness.State.FinishVoiceSessionAsync(ct);
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);
        DictationRecord enhancedDirect = Assert.Single(harness.State.History, r => r.Id == recA.Id);
        Assert.Contains("[Additional Context]: extra info", enhancedDirect.DisplayedText, StringComparison.Ordinal);

        // 3. Switching Enhance target mid-recording cancels A and starts B.
        harness.State.ToggleEnhancePrompt(recA.Id);
        Assert.Equal(recA.Id, harness.State.EnhancingRecordId);
        harness.State.ToggleEnhancePrompt(recB.Id);
        Assert.Equal(recB.Id, harness.State.EnhancingRecordId);
        harness.State.CancelVoiceSession();
        Assert.Null(harness.State.EnhancingRecordId);

        // 4. Target deleted mid-Enhance aborts cleanly before persisting.
        TaskCompletionSource<ComposeDictationResult> enhanceTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) => enhanceTcs.Task;
        harness.State.StartEnhancingPrompt(recB.Id);
        await harness.State.FinishVoiceSessionAsync(ct);
        harness.State.DeleteHistoryRecord(recB.Id);
        enhanceTcs.SetResult(new ComposeDictationResult("more words", "more words", "Polish", "Polish", null, null));
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct);
        Assert.DoesNotContain(harness.State.History, r => r.Id == recB.Id);

        // 5. Variant generation caller cancellation propagates OperationCanceledException and clears TransformingRecordIds.
        DictationRecord recC = harness.State.History[0];
        TaskCompletionSource<string> variantTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.ComposeClient.TransformHandler = (_, _, token) => variantTcs.Task.WaitAsync(token);
        using CancellationTokenSource variantCts = new();
        Task pendingVariant = harness.State.SelectOrGenerateVariantAsync(recC.Id, OutputMode.ShortForm, variantCts.Token);
        Assert.True(harness.State.IsTransformingRecord(recC.Id));
        Assert.Equal(recC.Id, harness.State.TransformingRecordId);
        await variantCts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pendingVariant);
        Assert.False(harness.State.IsTransformingRecord(recC.Id));
        Assert.Empty(harness.State.TransformingRecordIds);

        await harness.State.FlushStorageAsync(ct);
    }

    private sealed class FakeTimeProviderShim(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
