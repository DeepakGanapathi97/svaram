using System.Text.Json;
using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Svaram.State;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Verifies core AppState initialization, dictation lifecycle, pill transitions, timings, Studio target, and Swift test parity.</summary>
public sealed class AppStateLifecycleTests
{
    /// <summary>Ports PipelineReliabilityTests.escIgnoredWhileProcessing.</summary>
    [Fact]
    [Trait("Parity", "PipelineReliabilityTests.escIgnoredWhileProcessing")]
    public void EscIgnoredWhileProcessingButCancelsWhileListening()
    {
        using StateTestHarness harness = new();
        AppState state = harness.State;

        state.PillState = PillIndicatorState.Processing("Formatting for Claude");
        harness.HotkeySource.SimulateKeyEvent(new HotkeyKeyEvent(VirtualKeys.Escape, 1, IsKeyDown: true, IsExtended: false, IsInjected: false, Timestamp: harness.Time.GetUtcNow()));
        Assert.Equal(PillIndicatorState.Processing("Formatting for Claude"), state.PillState);

        state.PillState = PillIndicatorState.ListeningLocked;
        harness.HotkeySource.SimulateKeyEvent(new HotkeyKeyEvent(VirtualKeys.Escape, 1, IsKeyDown: true, IsExtended: false, IsInjected: false, Timestamp: harness.Time.GetUtcNow()));
        Assert.Equal(PillIndicatorState.Resting, state.PillState);
    }

    /// <summary>Ports PipelineReliabilityTests.failedDictationRetry including thinking tokens billed as output tokens.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "PipelineReliabilityTests.failedDictationRetry")]
    public async Task FailedDictationCanBeRetriedThenClearedAndBillsThinkingTokens()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);
        harness.State.AutoPasteIntoActiveApp = false;
        int seeded = harness.State.History.Count;

        int attempt = 0;
        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) =>
        {
            attempt++;
            if (attempt == 1)
            {
                throw ComposeServiceException.ApiError(503, "overloaded");
            }

            return Task.FromResult(new ComposeDictationResult(
                OriginalTranscript: "send the deck",
                StructuredOutput: "Send the deck.",
                ActionTag: "Chat Message",
                DisplayStatus: "Notepad • Chat Message",
                Usage: new GeminiUsageMetadata(900, 120, 1050, thoughtsTokenCount: 30),
                PromptVersion: "2026-11-30.1"));
        };

        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.True(harness.State.CanRetryLastDictation);
        Assert.True(harness.State.PillState.IsError);
        Assert.Equal(seeded, harness.State.History.Count);

        harness.State.RetryLastFailedDictation();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(seeded + 1, harness.State.History.Count);
        Assert.Equal("Send the deck.", harness.State.History[0].DisplayedText);
        Assert.False(harness.State.CanRetryLastDictation);
        Assert.Equal(150, harness.State.History[0].CandidateTokens);
        Assert.True(harness.State.HasDictatedOnce);
        Assert.True(harness.Settings.GetHasDictatedOnce());
    }

    /// <summary>Ports PipelineReliabilityTests.dictationRecordsStageTimings.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "PipelineReliabilityTests.dictationRecordsStageTimings")]
    public async Task DictationStoresPerStageTimingsEncodeContextModelPasteAndTotal()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);
        harness.State.AutoPasteIntoActiveApp = false;
        int seeded = harness.State.History.Count;

        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) =>
        {
            harness.Time.Advance(TimeSpan.FromMilliseconds(25));
            return Task.FromResult(new ComposeDictationResult(
                OriginalTranscript: "ship it",
                StructuredOutput: "Ship it.",
                ActionTag: "Chat Message",
                DisplayStatus: "Notepad • Chat Message",
                Usage: new GeminiUsageMetadata(900, 120, 1020),
                PromptVersion: "2026-11-30.1"));
        };

        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(seeded + 1, harness.State.History.Count);
        IReadOnlyDictionary<string, int>? timings = harness.State.History[0].StageTimings;
        Assert.NotNull(timings);
        foreach (string stage in new[] { "encode", "context", "model", "paste", "total" })
        {
            Assert.True(timings.ContainsKey(stage), $"Missing stage timing '{stage}'.");
        }

        Assert.True(timings["total"] >= timings["model"]);
    }

    /// <summary>Ports PipelineReliabilityTests.newDictationDoesNotCancelInFlight.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "PipelineReliabilityTests.newDictationDoesNotCancelInFlight")]
    public async Task NewDictationLeavesInFlightRunningAndFinishesBoth()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);
        harness.State.AutoPasteIntoActiveApp = false;
        int seeded = harness.State.History.Count;
        int calls = 0;

        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) =>
        {
            int n = Interlocked.Increment(ref calls);
            return Task.FromResult(new ComposeDictationResult(
                OriginalTranscript: $"note {n}",
                StructuredOutput: $"Note {n}.",
                ActionTag: "Chat Message",
                DisplayStatus: "Notepad • Chat Message",
                Usage: new GeminiUsageMetadata(900, 120, 1020),
                PromptVersion: "2026-11-30.1"));
        };

        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(seeded + 2, harness.State.History.Count);
        Assert.False(harness.State.IsProcessingDictation);
    }

    /// <summary>Ports PipelineReliabilityTests.tailPaddingAndQuitDeferral.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "PipelineReliabilityTests.tailPaddingAndQuitDeferral")]
    public async Task TailPaddingConstantsAndQuitDeferralWaitBehaviorMatchMacOS()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Assert.Equal(0.4, AppState.DefaultStopTailPaddingSeconds);
        Assert.Equal(10.0, AppState.QuitDeferralTimeoutSeconds);

        using StateTestHarness testHarness = new(enableSystemMonitors: false);
        Assert.Equal(0.0, testHarness.State.StopTailPaddingSeconds);
        Assert.False(testHarness.State.IsProcessingDictation);
        Assert.True(await testHarness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(0.2), ct));

        using StateTestHarness prodHarness = new(enableSystemMonitors: true);
        Assert.Equal(0.4, prodHarness.State.StopTailPaddingSeconds);

        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        prodHarness.ComposeClient.ProcessAudioHandler = async (_, _, _, token) =>
        {
            await gate.Task.WaitAsync(token);
            return new ComposeDictationResult("ok", "Ok.", "Chat Message", "Notepad • Chat Message", null, null);
        };

        prodHarness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Task<bool> waitTask = prodHarness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(AppState.QuitDeferralTimeoutSeconds), ct);
        Assert.False(waitTask.IsCompleted);

        // Waiting hits false when 10s quit deferral expires while still processing.
        prodHarness.Time.Advance(TimeSpan.FromSeconds(10));
        Assert.False(await waitTask);

        // Waiting returns true immediately once in-flight run settles before timeout.
        Task<bool> wait2 = prodHarness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(AppState.QuitDeferralTimeoutSeconds), ct);
        gate.SetResult();
        Assert.True(await wait2);
    }

    /// <summary>Ports StudioWritingSurfaceTests.studioDictationRouting.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "StudioWritingSurfaceTests.studioDictationRouting")]
    public async Task StudioDictationInsertsIntoDraftHidesPillNeverPastesAndSavesHistory()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        harness.State.ShowFloatingPill = true;
        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(new ComposeDictationResult(
            OriginalTranscript: "raw words",
            StructuredOutput: "Ship the deck today.",
            ActionTag: "Polished Speech",
            DisplayStatus: "Svaram Studio • Polished Speech",
            Usage: new GeminiUsageMetadata(250, 48, 298),
            PromptVersion: "2026-11-30.1"));

        int seeded = harness.State.History.Count;
        harness.State.StudioDraft = "Plan:";
        harness.State.StudioSelection = null;

        harness.State.ActiveDictationTarget = DictationTarget.Studio;
        harness.State.PillState = PillIndicatorState.ListeningLocked;
        Assert.False(harness.State.ShouldShowFloatingPill);

        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(), DictationTarget.Studio);
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal("Plan:\n\nShip the deck today.", harness.State.StudioDraft);
        Assert.Equal("Ship the deck today.", harness.State.History[0].DisplayedText);
        Assert.Equal(seeded + 1, harness.State.History.Count);
        Assert.Empty(harness.TextInserter.ExternalPastes);
        Assert.Empty(harness.TextInserter.OwnFieldPastes);
        Assert.Empty(harness.Clipboard.WrittenTexts);
        Assert.False(harness.State.ShouldShowFloatingPill);

        // Studio completion resets after 1.6s.
        harness.Time.Advance(TimeSpan.FromSeconds(1.5));
        Assert.True(harness.State.PillState.IsCompleted);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        harness.State.ActiveDictationTarget = DictationTarget.External;
        harness.State.PillState = PillIndicatorState.ListeningLocked;
        Assert.True(harness.State.ShouldShowFloatingPill);
        harness.State.ShowFloatingPill = false;
        Assert.False(harness.State.ShouldShowFloatingPill);
    }

    /// <summary>Ports StudioWritingSurfaceTests.studioDictationUsesStudioContext.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "StudioWritingSurfaceTests.studioDictationUsesStudioContext")]
    public async Task StudioDictationUsesStudioContextAndReportsSmartActionTagStatus()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        Assert.Equal(OutputMode.SmartContextual, harness.State.SelectedMode);
        harness.State.ActiveContext = new ActiveAppContext("Slack", "slack.exe", "Messaging / Chat");
        harness.ComposeClient.ProcessAudioHandler = (_, _, _, _) => Task.FromResult(new ComposeDictationResult(
            OriginalTranscript: "write an email to priya saying the deck is ready",
            StructuredOutput: "Hi Priya, the deck is ready.",
            ActionTag: "Executive Email",
            DisplayStatus: "Svaram Studio • Executive Email",
            Usage: new GeminiUsageMetadata(250, 48, 298),
            PromptVersion: "2026-11-30.1"));

        int seeded = harness.State.History.Count;
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(), DictationTarget.Studio);
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Equal(seeded + 1, harness.State.History.Count);
        Assert.Equal("Svaram Studio", harness.State.History[0].TargetAppName);
        Assert.Equal(PillIndicatorState.Completed("Added as Executive Email"), harness.State.PillState);
        Assert.Equal(ActiveAppContext.Studio, harness.ComposeClient.ProcessAudioCalls[^1].AppContext);

        // Non-Smart mode or empty action tag uses "Added to Studio".
        harness.State.SelectedMode = OutputMode.Polish;
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture(), DictationTarget.Studio);
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal(PillIndicatorState.Completed("Added to Studio"), harness.State.PillState);
    }

    /// <summary>Ports AppStateAndStoresTests.isolatedSettingsAndPersistence (P1-6a settings hydration and hotkey sync) and cancelVoiceSession.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "AppStateAndStoresTests.isolatedSettingsAndPersistence")]
    [Trait("Parity", "AppStateAndStoresTests.historyLifecycleQuickComposeAndCloudCopy")]
    public async Task AppStateHydratesPersistedSettingsSyncsHotkeyAndCancelWhenIdleLeavesHistoryIntact()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        harness.Settings.SetSelectedMode(OutputMode.Polish);
        harness.Settings.SetSelectedHotkey(HotkeyOption.RightAlt);
        harness.Settings.SetAutoPaste(false);
        harness.Settings.SetRestoreClipboard(true);
        harness.Settings.SetShowFloatingPill(false);
        harness.Settings.SetShowDailyStatistics(false);
        harness.Settings.SetHistoryRetention(HistoryRetentionOption.ThirtyDays);
        harness.Settings.SetSelectedCurrency(UsageCurrency.Usd);
        harness.Settings.SetUsdToInrRate(88.25);
        harness.Settings.SetCustomPrompts(new Dictionary<string, string> { ["formal"] = "Custom CEO instruction" });
        harness.Settings.SetSelectedModePresets(new Dictionary<string, string> { ["formal"] = "custom_template" });
        await harness.Settings.FlushAsync(ct);

        await harness.State.InitializeAsync(ct);

        Assert.Equal(OutputMode.Polish, harness.State.SelectedMode);
        Assert.Equal(HotkeyOption.RightAlt, harness.State.SelectedHotkey);
        Assert.Equal(HotkeyOption.RightAlt, harness.HotkeySource.SelectedHotkey);
        Assert.False(harness.State.AutoPasteIntoActiveApp);
        Assert.True(harness.State.RestoreClipboardAfterPaste);
        Assert.False(harness.State.ShowFloatingPill);
        Assert.False(harness.State.ShowDailyStatistics);
        Assert.Equal(HistoryRetentionOption.ThirtyDays, harness.State.HistoryRetention);
        Assert.Equal(UsageCurrency.Usd, harness.State.SelectedCurrency);
        Assert.Equal(88.25, harness.State.UsdToInrRate);
        Assert.Equal("Custom CEO instruction", harness.State.Instruction(OutputMode.Formal));
        Assert.Equal(5, harness.State.History.Count);

        int countBefore = harness.State.History.Count;
        harness.State.CancelVoiceSession();
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
        Assert.Equal(countBefore, harness.State.History.Count);
        Assert.Equal(0, harness.SoundCues.AbortCount);
    }

    /// <summary>Verifies full end-to-end voice dictation lifecycle: pill sequence, 0.4s tail padding, prewarm every 20s, context capture, WAV duration to compose, AAC encode, paste, usage, and 2.2s pill reset.</summary>
    [Fact(Timeout = 5000)]
    public async Task FullDictationLifecycleExecutesExactPillSequenceTimingsCuesAndComposePayload()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new(enableSystemMonitors: true);
        await harness.State.InitializeAsync(ct);

        Assert.False(harness.State.HasDictatedOnce);
        harness.State.SelectedMode = OutputMode.SmartContextual;
        harness.ContextReader.BaselineResult = new ActiveAppContext("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);
        harness.ContextReader.EnrichedResult = new ActiveAppContext(
            "Notepad",
            "notepad.exe",
            "Notes / Docs",
            windowTitle: "notes.txt",
            documentName: "notes.txt",
            selectedText: "cursor",
            surroundingText: "before cursor after",
            processIdentifier: 2000);

        byte[] wav = StateTestHarness.MakeSpeechWav(seconds: 2.5);
        harness.AudioCapture.NextStopResult = new AudioCaptureResult(wav, Duration: 2.1, HasDetectedSpeech: true, PeakPower: -5, AveragePower: -18);

        harness.ComposeClient.ProcessAudioHandler = (_, _, onStatus, _) =>
        {
            onStatus?.Invoke("Formatting for Notepad");
            onStatus?.Invoke("Notepad • Chat Message");
            return Task.FromResult(new ComposeDictationResult(
                OriginalTranscript: "deploy tonight at 9",
                StructuredOutput: "Deploy tonight at 9:00 PM.",
                ActionTag: "Chat Message",
                DisplayStatus: "Notepad • Chat Message",
                Usage: new GeminiUsageMetadata(450, 30, 490, thoughtsTokenCount: 10),
                PromptVersion: "2026-11-30.1"));
        };

        // 1. Start recording via UI toggle.
        harness.State.ToggleVoiceSessionFromUi();
        Assert.True(harness.AudioCapture.IsRecording);
        Assert.Equal(PillIndicatorState.ListeningLocked, harness.State.PillState);
        Assert.Equal(1, harness.SoundCues.StartCount);
        Assert.Equal(1, harness.ComposeClient.PrewarmCount);
        Assert.Equal(TimeSpan.FromMilliseconds(180), harness.ContextReader.LastBudget);
        Assert.Equal("notes.txt", harness.State.ActiveContext.WindowTitle);
        Assert.True(harness.State.ShouldShowFloatingPill);

        // Prewarm repeats every 20s while recording.
        harness.Time.Advance(TimeSpan.FromSeconds(19));
        Assert.Equal(1, harness.ComposeClient.PrewarmCount);
        harness.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(2, harness.ComposeClient.PrewarmCount);
        harness.Time.Advance(TimeSpan.FromSeconds(20));
        Assert.Equal(3, harness.ComposeClient.PrewarmCount);

        // 2. Finish recording: 0.4s tail padding keeps mic open before stopping.
        harness.State.ToggleVoiceSessionFromUi();
        Assert.True(harness.AudioCapture.IsRecording);
        Assert.Equal(PillIndicatorState.Processing("Formatting for Notepad"), harness.State.PillState);

        harness.Time.Advance(TimeSpan.FromSeconds(0.39));
        Assert.True(harness.AudioCapture.IsRecording);
        Assert.Empty(harness.ComposeClient.ProcessAudioCalls);

        harness.Time.Advance(TimeSpan.FromSeconds(0.01));
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        // Recording stopped, completion sound played.
        Assert.False(harness.AudioCapture.IsRecording);
        Assert.Equal(1, harness.SoundCues.CompletionCount);

        // Verify exact compose call arguments: Ogg Opus payload, WAV measured duration (2.5s), enriched context.
        RecordedComposeAudioCall sent = Assert.Single(harness.ComposeClient.ProcessAudioCalls);
        Assert.Equal("audio/ogg", sent.MimeType);
        Assert.Equal(harness.AudioEncoder.OutputToReturn!.Bytes.ToArray(), sent.AudioData);
        Assert.Equal(2.5, sent.AudioDurationSeconds, 3);
        Assert.Equal(2.1, sent.SpeechDurationSeconds!.Value, 3);
        Assert.Equal(OutputMode.SmartContextual, sent.Mode);
        Assert.False(sent.SkipPolishing);
        Assert.Equal("notes.txt", sent.AppContext?.WindowTitle);
        Assert.Equal(harness.State.DictionaryTerms, sent.DictionaryTerms);

        // Verify paste + output + history + usage + HasDictatedOnce.
        Assert.Equal("Deploy tonight at 9:00 PM.", harness.State.LastOutputText);
        Assert.True(harness.State.HasDictatedOnce);
        Assert.Single(harness.TextInserter.ExternalPastes);
        Assert.Single(harness.Clipboard.WrittenTexts);
        Assert.True(harness.Clipboard.WrittenTexts[0].ExcludeFromHistory);
        Assert.Equal("Deploy tonight at 9:00 PM.", harness.Clipboard.WrittenTexts[0].Text);
        Assert.Equal("Deploy tonight at 9:00 PM.", harness.State.History[0].DisplayedText);
        Assert.Equal(40, harness.State.History[0].CandidateTokens);
        Assert.Equal(3, harness.State.UsageHistory.Count); // 2 starter + 1 new
        Assert.Equal(5, harness.State.UsageHistory[^1].WordCount);

        // Verify exact pill state sequence.
        Assert.Contains(PillIndicatorState.ListeningLocked, harness.PillTransitions);
        Assert.Contains(PillIndicatorState.Processing("Formatting for Notepad"), harness.PillTransitions);
        Assert.Contains(PillIndicatorState.Processing("Notepad • Chat Message"), harness.PillTransitions);
        Assert.Contains(PillIndicatorState.Processing("Pasting into Notepad"), harness.PillTransitions);
        Assert.Contains(PillIndicatorState.Completed("Notepad • Chat Message"), harness.PillTransitions);

        // Verify 2.2s pill reset after paste and confirm prewarm keepalive stays stopped over 30s.
        harness.Time.Advance(TimeSpan.FromSeconds(2.1));
        Assert.Equal(PillIndicatorState.Completed("Notepad • Chat Message"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
        Assert.False(harness.State.ShouldShowFloatingPill);
        harness.Time.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(3, harness.ComposeClient.PrewarmCount);

        // Logs must never contain transcript, output, window title, nearby text, or keys.
        string serializedLogs = JsonSerializer.Serialize(harness.Logs);
        Assert.DoesNotContain("deploy tonight", serializedLogs, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("notes.txt", serializedLogs, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("before cursor after", serializedLogs, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Verifies mode-specific processing status texts ("Transcribing speech", mode texts) and Windows fallback app name when active context app name is empty.</summary>
    [Fact(Timeout = 5000)]
    public async Task ModeStatusTextsAndEmptyAppNameSendsWindowsInsteadOfMac()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        harness.ContextReader.BaselineResult = new ActiveAppContext(appName: string.Empty, bundleId: "unknown.exe", category: "General", processIdentifier: 2000);
        harness.ContextReader.EnrichedResult = new ActiveAppContext(appName: "   ", bundleId: "unknown.exe", category: "General", processIdentifier: 2000);
        harness.State.SelectedMode = OutputMode.Direct;
        harness.State.StartVoiceSession(locked: false);
        Assert.Equal(PillIndicatorState.ListeningPtt, harness.State.PillState);

        harness.State.FinishVoiceSession();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Contains(PillIndicatorState.Processing("Transcribing speech"), harness.PillTransitions);
        Assert.True(harness.ComposeClient.ProcessAudioCalls[^1].SkipPolishing);
        Assert.Equal("Windows", harness.ComposeClient.ProcessAudioCalls[^1].AppContext?.AppName);

        // SmartContextual with empty app name shows "Formatting for Active App" on pill while sending "Windows" to compose.
        harness.PillTransitions.Clear();
        harness.State.SelectedMode = OutputMode.SmartContextual;
        harness.State.ActiveContext = ActiveAppContext.Empty;
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal("Windows", harness.ComposeClient.ProcessAudioCalls[^1].AppContext?.AppName);

        harness.State.SelectedMode = OutputMode.Formal;
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Contains(PillIndicatorState.Processing("Formalizing tone"), harness.PillTransitions);
    }

    /// <summary>Verifies short-tap (&lt;0.8s), no-speech PCM/VAD check, SilenceTimedOut event, Interrupted event, mic permission flow, and PreviewFloatingPill timings.</summary>
    [Fact(Timeout = 5000)]
    public async Task ShortTapNoSpeechSilenceTimeoutInterruptionMicPermissionAndPreviewPillMatchMacOSTimings()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        // 1. Short tap < 0.8s aborts silently to Resting with abort cue, without calling compose.
        harness.AudioCapture.NextStopResult = new AudioCaptureResult(StateTestHarness.MakeSpeechWav(0.5), Duration: 0.79, HasDetectedSpeech: true, PeakPower: -6, AveragePower: -18);
        harness.State.StartVoiceSession(locked: true);
        harness.State.FinishVoiceSession();
        await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(1), ct);
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
        Assert.Equal(1, harness.SoundCues.AbortCount);
        Assert.Empty(harness.ComposeClient.ProcessAudioCalls);

        // 2. Audible PCM fallback saves recording when live VAD missed speech.
        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSpeechCapture(seconds: 1.5, hasDetectedSpeech: false);
        harness.State.StartVoiceSession(locked: true);
        harness.State.FinishVoiceSession();
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Single(harness.ComposeClient.ProcessAudioCalls);
        harness.Time.Advance(TimeSpan.FromSeconds(2.3));

        // 3. No live VAD and silent PCM -> "Didn't catch that" with 1.8s reset.
        harness.AudioCapture.NextStopResult = StateTestHarness.MakeSilentCapture(seconds: 1.5);
        harness.State.StartVoiceSession(locked: true);
        harness.State.FinishVoiceSession();
        Assert.Equal(PillIndicatorState.Error("Didn't catch that"), harness.State.PillState);
        Assert.Equal(2, harness.SoundCues.AbortCount);
        harness.Time.Advance(TimeSpan.FromSeconds(1.7));
        Assert.Equal(PillIndicatorState.Error("Didn't catch that"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 4. SilenceTimedOut event while recording -> "Didn't catch that" + 1.8s reset.
        harness.State.StartVoiceSession(locked: true);
        harness.AudioCapture.RaiseSilenceTimedOut();
        Assert.False(harness.AudioCapture.IsRecording);
        Assert.Equal(PillIndicatorState.Error("Didn't catch that"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(1.8));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 5. Interrupted event -> "Microphone stream interrupted" + 3.0s reset.
        harness.State.StartVoiceSession(locked: true);
        harness.AudioCapture.RaiseInterrupted();
        Assert.Equal(PillIndicatorState.Error("Microphone stream interrupted"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(2.9));
        Assert.True(harness.State.PillState.IsError);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 6. Denied mic permission -> "Microphone permission required" + 4.0s reset.
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Denied;
        harness.State.StartVoiceSession(locked: true);
        Assert.Equal(PillIndicatorState.Error("Microphone permission required"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(3.9));
        Assert.True(harness.State.PillState.IsError);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // 7. StartAsync throwing exception -> error message + 4.0s reset.
        harness.AudioCapture.PermissionState = MicrophonePermissionState.Granted;
        harness.AudioCapture.StartHandler = _ => throw new InvalidOperationException("No microphone device");
        harness.State.StartVoiceSession(locked: true);
        Assert.Equal(PillIndicatorState.Error("No microphone device"), harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(4.0));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);
        harness.AudioCapture.StartHandler = null;

        // 8. PreviewFloatingPill resets after 5.0s default duration (unless recording started).
        harness.State.PreviewFloatingPill();
        Assert.Equal(PillIndicatorState.ListeningLocked, harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(4.9));
        Assert.Equal(PillIndicatorState.ListeningLocked, harness.State.PillState);
        harness.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(PillIndicatorState.Resting, harness.State.PillState);

        // Preview timer must not clobber an active recording.
        harness.State.PreviewFloatingPill(durationSeconds: 1.0);
        harness.State.StartVoiceSession(locked: true);
        harness.Time.Advance(TimeSpan.FromSeconds(1.5));
        Assert.True(harness.AudioCapture.IsRecording);
        Assert.Equal(PillIndicatorState.ListeningLocked, harness.State.PillState);
        harness.State.CancelVoiceSession();

        // 9. StartVoiceSession resolved Studio target automatically when own app frontmost and Studio tab selected.
        harness.ForegroundWatcher.IsOwnAppFrontmost = true;
        harness.State.SelectedTab = HubTab.Studio;
        harness.State.StartVoiceSession(locked: true);
        Assert.Equal(DictationTarget.Studio, harness.State.ActiveDictationTarget);
        Assert.Equal(ActiveAppContext.Studio, harness.State.ActiveContext);
        Assert.False(harness.State.ShouldShowFloatingPill);
        harness.State.CancelVoiceSession();
    }
}
