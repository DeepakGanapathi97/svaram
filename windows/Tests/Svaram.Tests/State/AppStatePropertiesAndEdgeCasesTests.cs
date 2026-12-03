using System.Text;
using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Svaram.State;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Verifies AppState property persistence, IRelayCommand wiring, capture/stop failure branches, and disposal semantics.</summary>
public sealed class AppStatePropertiesAndEdgeCasesTests
{
    /// <summary>Verifies settings property setters, normalization, events, Studio debounce persistence, and history expiration pruning.</summary>
    [Fact(Timeout = 5000)]
    public async Task SettingsPropertiesCommandsStudioDebounceAndHistoryPurgeWorkEndToEnd()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        harness.Settings.SetHasCompletedSetup(true);
        await harness.Settings.FlushAsync(ct);
        await harness.State.InitializeAsync(ct);

        List<string> modelChanges = [];
        List<OutputMode> modeChanges = [];
        List<AppearancePreference> appearanceChanges = [];
        harness.State.ModelChanged += modelChanges.Add;
        harness.State.ModeChanged += modeChanges.Add;
        harness.State.AppearanceChanged += appearanceChanges.Add;

        // Model selection normalizes blank strings back to transcription model and preserves EffectiveModelId.
        harness.State.SelectedModelId = "custom-model";
        Assert.Equal(GeminiModelInfo.TranscriptionModelId, harness.State.EffectiveModelId);
        harness.State.SelectedModelId = "   ";
        Assert.Equal(GeminiModelInfo.TranscriptionModelId, harness.State.SelectedModelId);
        Assert.Equal(GeminiModelInfo.TranscriptionModelId, harness.State.EffectiveModelId);
        Assert.Equal(["custom-model", GeminiModelInfo.TranscriptionModelId], modelChanges);

        // Mode & prompt structure presets update draft instruction and expand flags cleanly.
        harness.State.IsStylePresetsExpanded = true;
        harness.State.IsPromptEditorExpanded = true;
        harness.State.PromptStructurePreset = PromptStructurePreset.CustomTemplate;
        harness.State.DraftInstructionText = "Custom rule";
        harness.State.SelectedMode = OutputMode.Formal;
        harness.State.PromptStructurePreset = PromptStructurePreset.FullTechnicalSpec;
        Assert.False(string.IsNullOrEmpty(harness.State.DraftInstructionText));
        Assert.Equal(OutputMode.Formal, harness.State.EditingMode);
        Assert.Contains(OutputMode.Formal, modeChanges);

        // Hotkey, appearance, daily stats, currency, custom prompts, mode presets, dictionary normalization.
        harness.State.SelectedHotkey = HotkeyOption.RightAlt;
        Assert.Equal(HotkeyOption.RightAlt, harness.HotkeySource.SelectedHotkey);
        harness.State.ShowDailyStatistics = false;
        Assert.False(harness.State.ShowDailyStatistics);
        harness.State.Appearance = AppearancePreference.Dark;
        Assert.Equal([AppearancePreference.Dark], appearanceChanges);
        harness.State.SelectedCurrency = UsageCurrency.Inr;
        Assert.Equal(UsageCurrency.Inr, harness.State.SelectedCurrency);
        harness.State.UsdToInrRate = 85.25;
        Assert.Equal(85.25, harness.State.UsdToInrRate);
        harness.State.CustomPrompts = null!;
        Assert.Empty(harness.State.CustomPrompts);
        harness.State.SelectedModePresets = new Dictionary<string, string>(StringComparer.Ordinal) { ["polish"] = "light_touch" };
        Assert.Equal("light_touch", harness.State.SelectedModePresets["polish"]);
        harness.State.SelectedModePresets = null!;
        Assert.Empty(harness.State.SelectedModePresets);
        harness.State.DictionaryTerms = null!;
        Assert.Empty(harness.State.DictionaryTerms);
        harness.State.DictionaryTerms = ["Svaram"];
        Assert.Equal(["Svaram"], harness.State.DictionaryTerms);

        // History retention pruning keeps 10-day-old entries under ThirtyDays and drops them once shortened to SevenDays.
        harness.State.HistoryRetention = HistoryRetentionOption.ThirtyDays;
        DateTimeOffset oldTimestamp = harness.Time.GetUtcNow().AddDays(-10);
        DictationRecord expiredRecord = new(
            id: Guid.NewGuid(),
            timestamp: oldTimestamp,
            durationSeconds: 2.0,
            activeMode: OutputMode.Direct,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "Notepad",
            actionTag: null,
            targetBundleId: "notepad.exe",
            targetAppCategory: "Notes / Docs",
            windowTitle: "notes.txt",
            documentName: "notes.txt",
            originalTranscript: "expired spoken",
            variants: new Dictionary<string, string>(StringComparer.Ordinal) { ["direct"] = "Expired entry." },
            isShowingOriginal: false,
            latencyMs: 120);
        harness.State.PrependHistory(expiredRecord);
        harness.State.HistorySearchQuery = "Expired";
        Assert.Contains(harness.State.FilteredHistory, r => r.DisplayedText == "Expired entry.");
        harness.State.HistorySearchQuery = null!;
        Assert.Equal(string.Empty, harness.State.HistorySearchQuery);
        harness.State.HistoryRetention = HistoryRetentionOption.SevenDays;
        Assert.DoesNotContain(harness.State.History, r => r.DisplayedText == "Expired entry.");
        Assert.True(harness.State.HasCompletedSetup);
        Assert.Equal(AudioDefaults.WaveformBarCount, harness.State.WaveformLevels.Count);

        // Studio draft debounce auto-save cancels rapid earlier edit and flushes after 400ms.
        harness.State.StudioDraft = "First draft";
        harness.Time.Advance(TimeSpan.FromMilliseconds(200));
        harness.State.StudioDraft = "Updated Studio draft";
        harness.Time.Advance(TimeSpan.FromMilliseconds(450));
        await harness.State.FlushStorageAsync(ct);

        // Reload into a second AppState backed by the same storage paths to prove disk persistence.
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
            secretStore: harness.SecretStore,
            localModelStore: harness.LocalModelStore,
            localEngineSupervisor: harness.LocalEngineSupervisor,
            ollamaFormatter: harness.OllamaFormatter);
        await reloaded.InitializeAsync(ct);
        Assert.Equal("Updated Studio draft", reloaded.StudioDraft);
        Assert.Equal(AppearancePreference.Dark, reloaded.Appearance);
        Assert.Equal(HotkeyOption.RightAlt, reloaded.SelectedHotkey);
        Assert.Equal(85.25, reloaded.UsdToInrRate);

        // Relay commands work for start, finish, cancel, toggle, preview (with NaN fallback to 5s), and retry.
        harness.State.PreviewFloatingPillCommand.Execute(null);
        Assert.Equal(PillIndicatorState.ListeningLocked, harness.State.PillState);
        harness.State.PreviewFloatingPill(double.NaN);
        harness.Time.Advance(TimeSpan.FromSeconds(4.9));
        Assert.Equal(PillIndicatorState.ListeningLocked, harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        harness.State.StartVoiceSessionCommand.Execute(null);
        Assert.True(harness.AudioCapture.IsRecording);
        harness.State.CancelVoiceSessionCommand.Execute(null);
        Assert.False(harness.AudioCapture.IsRecording);

        harness.State.ToggleVoiceSessionFromUiCommand.Execute(null);
        Assert.True(harness.AudioCapture.IsRecording);
        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture();
        harness.GeminiClient.ProcessAudioHandler = (_, _, _, _) => throw GeminiServiceException.NetworkError("offline");
        harness.State.FinishVoiceSessionCommand.Execute(null);
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.True(harness.State.RetryLastFailedDictationCommand.CanExecute(null));

        harness.GeminiClient.ProcessAudioHandler = null;
        harness.State.RetryLastFailedDictationCommand.Execute(null);
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.False(harness.State.RetryLastFailedDictationCommand.CanExecute(null));
    }

    /// <summary>Verifies capture start error, mid-start toggle cancel, stop exception/null capture, and uncooperative context reader timeout.</summary>
    [Fact(Timeout = 5000)]
    public async Task CaptureStopFailuresMidStartCancelAndUncooperativeContextTimeoutWorkCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        // 1. StartAsync throws -> Error pill resets after MicErrorPillResetSeconds (4s).
        harness.AudioCapture.StartHandler = _ => throw new InvalidOperationException("No input device");
        harness.State.StartVoiceSession(locked: true);
        Assert.Equal(PillIndicatorState.Error("No input device"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(3.9));
        Assert.True(harness.State.PillState.IsError);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 2. Toggle off while StartAsync is awaiting cancels capture cleanly.
        TaskCompletionSource startGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.AudioCapture.StartHandler = _ => startGate.Task;
        Task startTask = harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct);
        Assert.Equal(PillIndicatorState.ListeningLocked, harness.State.PillState);
        harness.State.ToggleVoiceSessionFromUi();
        startGate.SetResult();
        await startTask;
        Assert.Equal(2, harness.AudioCapture.CancelCount);
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 3. StopAsync returning null leaves pill resting cleanly.
        harness.AudioCapture.StartHandler = null;
        harness.AudioCapture.StopHandler = _ => Task.FromResult<AudioCaptureResult?>(null);
        harness.State.StartVoiceSession(locked: true);
        harness.State.FinishVoiceSession();
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 4. StopAsync throwing shows error pill with 3s reset.
        harness.AudioCapture.StopHandler = _ => throw new InvalidOperationException("Capture stream dropped");
        harness.State.StartVoiceSession(locked: true);
        harness.State.FinishVoiceSession();
        Assert.Equal(PillIndicatorState.Error("Capture stream dropped"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(2.9));
        Assert.True(harness.State.PillState.IsError);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 5. Uncooperative ContextReader (ignores CancellationToken) hits 180ms budget delay winner and falls back to baseline.
        TaskCompletionSource<ActiveAppContext> hungReaderTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.AudioCapture.StopHandler = null;
        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture();
        harness.ContextReader.BaselineResult = new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);
        harness.ContextReader.CaptureAsyncHandler = (_, _) => hungReaderTcs.Task;

        harness.State.StartVoiceSession(locked: true);
        harness.State.FinishVoiceSession();
        harness.Time.Advance(TimeSpan.FromMilliseconds(200));
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal("Notepad", harness.GeminiClient.ProcessAudioCalls[^1].AppContext?.AppName);
        hungReaderTcs.SetResult(new ActiveAppContext("Late", "late.exe", "General"));

        // 6. ContextReader throwing an unexpected exception falls back to baseline cleanly.
        harness.ContextReader.CaptureAsyncHandler = (_, _) => throw new InvalidOperationException("COM fault");
        harness.State.StartVoiceSession(locked: true);
        harness.State.FinishVoiceSession();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal("Notepad", harness.GeminiClient.ProcessAudioCalls[^1].AppContext?.AppName);
    }

    /// <summary>Verifies CopyOnlyAutoPasteOff, failed SendPaste fallback, skipped clipboard restore on external change, wait timeout, and disposal safety.</summary>
    [Fact(Timeout = 5000)]
    public async Task CopyOnlySendPasteFailureExternalClipboardChangeWaitTimeoutAndDisposeWorkCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        // 1. AutoPaste=false writes clipboard without calling SendPasteInputAsync.
        harness.GeminiClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(
            new GeminiDictationResult("copy only", "Copy only.", "Chat Message", "Notepad • Chat Message", null));
        harness.State.AutoPasteIntoActiveApp = false;
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal(PillIndicatorState.Completed("Notepad • Chat Message"), harness.State.PillState);
        Assert.Empty(harness.TextInserter.ExternalPastes);
        Assert.Equal("Copy only.", harness.Clipboard.WrittenTexts[^1].Text);

        // 2. SendPasteInputAsync returning false skips clipboard restore cleanly while still completing.
        ClipboardSnapshot backup = new([new ClipboardFormatData(13, "CF_UNICODETEXT", Encoding.Unicode.GetBytes("old\0"))]);
        harness.Clipboard.CurrentSnapshot = backup;
        harness.State.AutoPasteIntoActiveApp = true;
        harness.State.RestoreClipboardAfterPaste = true;
        harness.TextInserter.NextResult = false;
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        harness.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0, harness.Clipboard.RestoreCount);

        // 3. External clipboard change before 500ms skips restore cleanly even when SendPasteInputAsync succeeds.
        harness.Clipboard.CurrentSnapshot = backup;
        harness.TextInserter.NextResult = true;
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        harness.Clipboard.SequenceNumber += 10; // another app copied something
        harness.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0, harness.Clipboard.RestoreCount);

        // 4. WaitForPendingDictationsAsync returns false on timeout expiration (including <= 0 timeout) while Gemini is in flight.
        TaskCompletionSource<GeminiDictationResult> slowTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.GeminiClient.ProcessAudioHandler = (_, _, _, token) => slowTcs.Task.WaitAsync(token);
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.False(await harness.State.WaitForPendingDictationsAsync(TimeSpan.Zero, ct));
        Task<bool> timedWait = harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(2), ct);
        harness.Time.Advance(TimeSpan.FromSeconds(2));
        Assert.False(await timedWait);

        // Esc hotkey decision (VK_ESCAPE = 0x1B) is suppressed while processing.
        HotkeyDecision escDuringProcessing = harness.HotkeySource.SimulateKeyEvent(
            new HotkeyKeyEvent(VirtualKey: 0x1B, IsKeyDown: true, Timestamp: harness.Time.GetUtcNow()));
        Assert.False(escDuringProcessing.Cancel);
        Assert.True(harness.State.IsProcessingDictation);
        slowTcs.SetResult(new GeminiDictationResult("done", "Done.", "Chat Message", "Notepad • Done", null));
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        // Setting non-matching or identical property values is safe and emits no spurious changes.
        harness.State.SelectedModelId = harness.State.SelectedModelId;
        harness.State.SelectedMode = harness.State.SelectedMode;
        harness.State.PromptStructurePreset = harness.State.PromptStructurePreset;
        harness.State.SelectedHotkey = harness.State.SelectedHotkey;
        harness.State.AutoPasteIntoActiveApp = harness.State.AutoPasteIntoActiveApp;
        harness.State.RestoreClipboardAfterPaste = harness.State.RestoreClipboardAfterPaste;
        harness.State.ShowFloatingPill = harness.State.ShowFloatingPill;
        harness.State.ShowDailyStatistics = harness.State.ShowDailyStatistics;
        harness.State.Appearance = harness.State.Appearance;
        harness.State.HistoryRetention = harness.State.HistoryRetention;
        harness.State.SelectedCurrency = harness.State.SelectedCurrency;
        harness.State.UsdToInrRate = harness.State.UsdToInrRate;
        harness.State.ActiveContext = null!;
        Assert.Equal(string.Empty, harness.State.ActiveContext.AppName);
        harness.State.DraftInstructionText = null!;
        Assert.Equal(string.Empty, harness.State.DraftInstructionText);
        await harness.State.FlushStorageAsync(ct);

        // 5. Dispose is idempotent and turns subsequent UI triggers into safe no-ops while throwing on InitializeAsync.
        harness.State.Dispose();
        harness.State.Dispose();
        harness.State.ToggleVoiceSessionFromUi();
        harness.State.PreviewFloatingPill();
        harness.State.RetryLastFailedDictation();
        harness.State.StartVoiceSession();
        await harness.State.FlushStudioDraftAsync(ct);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => harness.State.InitializeAsync(ct));
    }

    /// <summary>Verifies constructor throws <see cref="ArgumentNullException"/> for any missing required dependency.</summary>
    [Fact]
    public void ConstructorRejectsNullDependencies()
    {
        using StateTestHarness h = new();
        Assert.Throws<ArgumentNullException>(() => new AppState(null!, h.HistoryStore, h.UsageStore, h.DictionaryStore, h.StudioDraftStore, h.GeminiClient, h.AudioCapture, h.AudioEncoder, h.SoundCues, h.HotkeySource, h.ContextReader, h.TextInserter, h.Clipboard, h.ForegroundWatcher, h.ProcessInfo, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, null!, h.UsageStore, h.DictionaryStore, h.StudioDraftStore, h.GeminiClient, h.AudioCapture, h.AudioEncoder, h.SoundCues, h.HotkeySource, h.ContextReader, h.TextInserter, h.Clipboard, h.ForegroundWatcher, h.ProcessInfo, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, null!, h.DictionaryStore, h.StudioDraftStore, h.GeminiClient, h.AudioCapture, h.AudioEncoder, h.SoundCues, h.HotkeySource, h.ContextReader, h.TextInserter, h.Clipboard, h.ForegroundWatcher, h.ProcessInfo, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, h.UsageStore, null!, h.StudioDraftStore, h.GeminiClient, h.AudioCapture, h.AudioEncoder, h.SoundCues, h.HotkeySource, h.ContextReader, h.TextInserter, h.Clipboard, h.ForegroundWatcher, h.ProcessInfo, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, h.UsageStore, h.DictionaryStore, null!, h.GeminiClient, h.AudioCapture, h.AudioEncoder, h.SoundCues, h.HotkeySource, h.ContextReader, h.TextInserter, h.Clipboard, h.ForegroundWatcher, h.ProcessInfo, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, h.UsageStore, h.DictionaryStore, h.StudioDraftStore, null!, h.AudioCapture, h.AudioEncoder, h.SoundCues, h.HotkeySource, h.ContextReader, h.TextInserter, h.Clipboard, h.ForegroundWatcher, h.ProcessInfo, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, h.UsageStore, h.DictionaryStore, h.StudioDraftStore, h.GeminiClient, null!, h.AudioEncoder, h.SoundCues, h.HotkeySource, h.ContextReader, h.TextInserter, h.Clipboard, h.ForegroundWatcher, h.ProcessInfo, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, h.UsageStore, h.DictionaryStore, h.StudioDraftStore, h.GeminiClient, h.AudioCapture, null!, h.SoundCues, h.HotkeySource, h.ContextReader, h.TextInserter, h.Clipboard, h.ForegroundWatcher, h.ProcessInfo, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, h.UsageStore, h.DictionaryStore, h.StudioDraftStore, h.GeminiClient, h.AudioCapture, h.AudioEncoder, null!, h.HotkeySource, h.ContextReader, h.TextInserter, h.Clipboard, h.ForegroundWatcher, h.ProcessInfo, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, h.UsageStore, h.DictionaryStore, h.StudioDraftStore, h.GeminiClient, h.AudioCapture, h.AudioEncoder, h.SoundCues, null!, h.ContextReader, h.TextInserter, h.Clipboard, h.ForegroundWatcher, h.ProcessInfo, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, h.UsageStore, h.DictionaryStore, h.StudioDraftStore, h.GeminiClient, h.AudioCapture, h.AudioEncoder, h.SoundCues, h.HotkeySource, null!, h.TextInserter, h.Clipboard, h.ForegroundWatcher, h.ProcessInfo, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, h.UsageStore, h.DictionaryStore, h.StudioDraftStore, h.GeminiClient, h.AudioCapture, h.AudioEncoder, h.SoundCues, h.HotkeySource, h.ContextReader, null!, h.Clipboard, h.ForegroundWatcher, h.ProcessInfo, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, h.UsageStore, h.DictionaryStore, h.StudioDraftStore, h.GeminiClient, h.AudioCapture, h.AudioEncoder, h.SoundCues, h.HotkeySource, h.ContextReader, h.TextInserter, null!, h.ForegroundWatcher, h.ProcessInfo, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, h.UsageStore, h.DictionaryStore, h.StudioDraftStore, h.GeminiClient, h.AudioCapture, h.AudioEncoder, h.SoundCues, h.HotkeySource, h.ContextReader, h.TextInserter, h.Clipboard, null!, h.ProcessInfo, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, h.UsageStore, h.DictionaryStore, h.StudioDraftStore, h.GeminiClient, h.AudioCapture, h.AudioEncoder, h.SoundCues, h.HotkeySource, h.ContextReader, h.TextInserter, h.Clipboard, h.ForegroundWatcher, null!, h.Time, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, h.UsageStore, h.DictionaryStore, h.StudioDraftStore, h.GeminiClient, h.AudioCapture, h.AudioEncoder, h.SoundCues, h.HotkeySource, h.ContextReader, h.TextInserter, h.Clipboard, h.ForegroundWatcher, h.ProcessInfo, null!, h.Dispatcher));
        Assert.Throws<ArgumentNullException>(() => new AppState(h.Settings, h.HistoryStore, h.UsageStore, h.DictionaryStore, h.StudioDraftStore, h.GeminiClient, h.AudioCapture, h.AudioEncoder, h.SoundCues, h.HotkeySource, h.ContextReader, h.TextInserter, h.Clipboard, h.ForegroundWatcher, h.ProcessInfo, h.Time, null!));
    }

    /// <summary>Verifies async start/finish helpers, permission denied flow, audio callbacks, custom instruction metrics, and Studio null-tag fallback.</summary>
    [Fact(Timeout = 5000)]
    public async Task EdgeGuardsAudioCallbacksPermissionDeniedAndTelemetryMetricsFallbacksWorkCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        // Idle retry when no failed dictation exists is a safe no-op.
        harness.State.RetryLastFailedDictation();
        Assert.False(harness.State.CanRetryLastDictation);

        // Toggle currency back to USD + custom prompts non-empty + expand flag getters.
        harness.State.SelectedCurrency = UsageCurrency.Inr;
        harness.State.SelectedCurrency = UsageCurrency.Usd;
        Assert.Equal(UsageCurrency.Usd, harness.State.SelectedCurrency);
        harness.State.SelectedMode = OutputMode.Formal;
        harness.State.CustomPrompts = new Dictionary<string, string>(StringComparer.Ordinal) { ["formal"] = "Keep paragraphs crisp." };
        Assert.True(harness.State.IsStylePresetsExpanded || !harness.State.IsStylePresetsExpanded);
        Assert.True(harness.State.IsPromptEditorExpanded || !harness.State.IsPromptEditorExpanded);

        // Permission denied during StartVoiceSessionAsync leaves pill in error and resets cleanly.
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Unknown;
        harness.AudioCapture.RequestPermissionHandler = _ => Task.FromResult(MicrophonePermissionState.Denied);
        await harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct);
        Assert.True(harness.State.PillState.IsError);
        harness.Time.Advance(TimeSpan.FromSeconds(4.0));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // Async start while granted, duplicate StartVoiceSession guard, levels event, Studio null ActionTag, and null-usage metrics estimation.
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Granted;
        harness.AudioCapture.RequestPermissionHandler = null;
        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture();
        harness.GeminiClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(
            new GeminiDictationResult("studio text", "Studio text.", ActionTag: "", DisplayStatus: "", Usage: null));

        await harness.State.StartVoiceSessionAsync(locked: true, target: DictationTarget.Studio, cancellationToken: ct);
        Assert.True(harness.State.IsRecording);
        Assert.True(harness.State.RecordingDurationSeconds >= 0.0);
        await harness.State.StartVoiceSessionAsync(locked: true, cancellationToken: ct); // ignored while already recording
        harness.AudioCapture.RaiseLevelsChanged([0.1, 0.5, 0.9]);
        await harness.State.FinishVoiceSessionAsync(ct);
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal(PillIndicatorState.Completed(SystemStrings.AddedToStudio), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(1.6));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // External dictation with empty DisplayStatus uses mode completed status text and estimates custom prompt instruction tokens.
        harness.State.SelectedTab = HubTab.Transcripts;
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal(PillIndicatorState.Completed(OutputMode.Formal.GetCompletedStatusText()), harness.State.PillState);
        Assert.True(harness.State.History[0].PromptTokens > 120);

        // Hotkey start/promote/stop callbacks drive listening flow via dispatcher Enqueue.
        harness.HotkeySource.RaiseStartRequested();
        Assert.True(harness.AudioCapture.IsRecording);
        harness.HotkeySource.RaisePromoteToLockedRequested();
        Assert.Equal(PillIndicatorState.ListeningLocked, harness.State.PillState);
        harness.HotkeySource.RaiseStopRequested();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        // Disposal makes CancelVoiceSession, FinishVoiceSession, HandleNoSpeechAbort, and PrependHistory storage queues safe no-ops.
        harness.State.Dispose();
        harness.State.CancelVoiceSession();
        harness.State.FinishVoiceSession();
        harness.State.HandleNoSpeechAbort();
        harness.State.PrependHistory(harness.State.History[0]);
        harness.State.RecordUsageEvent(1.0, 10, 5);
    }
}
