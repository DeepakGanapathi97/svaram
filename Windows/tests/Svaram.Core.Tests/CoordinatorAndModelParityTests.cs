using System.Net;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Xunit;

namespace Svaram.Core.Tests;

public sealed class CoordinatorAndModelParityTests
{
    [Fact]
    public void SettingsPersistence_PurgesLegacySkipPolishingAndPersistsModePresetsAndRestoreClipboard()
    {
        var store = new InMemoryDataStore
        {
            Settings = new AppSettings
            {
                SelectedOutputModeKey = OutputMode.SmartContextual.ToStorageKey(),
                SkipPolishing = true // Legacy dirty flag must be purged on startup (BUG-01)
            }
        };
        var keyStore = new InMemoryKeyStore("AIzaInitialKey");

        using (SvaramCoordinator coord = TestFixtures.CreateCoordinator(store: store, keyStore: keyStore))
        {
            Assert.Equal(OutputMode.SmartContextual, coord.SelectedOutputMode);
            Assert.False(coord.SkipPolishing);
            Assert.True(coord.RestoreClipboardAfterPaste);

            coord.IsStylePresetsExpanded = true;
            coord.IsPromptEditorExpanded = true;
            foreach (OutputMode mode in OutputModeExtensions.AllModes)
            {
                coord.SelectedOutputMode = mode;
                Assert.Equal(mode, coord.EditingMode);
                Assert.Equal(coord.GetInstruction(mode), coord.DraftInstructionText);
                if (mode is OutputMode.Transcript or OutputMode.SmartContextual)
                {
                    Assert.False(coord.IsStylePresetsExpanded);
                    Assert.False(coord.IsPromptEditorExpanded);
                }
            }

            coord.SelectedOutputMode = OutputMode.PromptStructuring;
            coord.SetPreset("full_technical_spec", OutputMode.PromptStructuring);
            coord.SetPreset("diplomatic", OutputMode.Email);
            coord.SetInstruction("Custom CEO instruction", OutputMode.Summary);
            coord.RestoreClipboardAfterPaste = false;
            coord.AutoPasteEnabled = false;
            coord.SelectedHotkey = HotkeyOption.RightCtrl;
            coord.SelectedCurrency = UsageCurrency.Usd;
            coord.HistoryRetention = HistoryRetentionOption.ThirtyDays;
            coord.SidebarShowsUsage = false;
            Assert.True(coord.AddDictionaryTermValue("WinUI3Context"));
        }

        // Rehydrate from same store and confirm full persistence across relaunch
        using SvaramCoordinator reloaded = TestFixtures.CreateCoordinator(store: store, keyStore: keyStore);
        Assert.Equal(OutputMode.PromptStructuring, reloaded.SelectedOutputMode);
        Assert.Equal("full_technical_spec", reloaded.GetSelectedPresetId(OutputMode.PromptStructuring));
        Assert.Equal("diplomatic", reloaded.GetSelectedPresetId(OutputMode.Email));
        Assert.Equal("custom_template", reloaded.GetSelectedPresetId(OutputMode.Summary));
        Assert.Equal("Custom CEO instruction", reloaded.GetInstruction(OutputMode.Summary));
        Assert.False(reloaded.RestoreClipboardAfterPaste);
        Assert.False(reloaded.AutoPasteEnabled);
        Assert.Equal(HotkeyOption.RightCtrl, reloaded.SelectedHotkey);
        Assert.Equal(UsageCurrency.Usd, reloaded.SelectedCurrency);
        Assert.Equal(HistoryRetentionOption.ThirtyDays, reloaded.HistoryRetention);
        Assert.False(reloaded.SidebarShowsUsage);
        Assert.Contains("WinUI3Context", reloaded.DictionaryTerms);
    }

    [Fact]
    public void StarterHistoryAndClearHistory_NeverResurrectsStartersAcrossRelaunch()
    {
        var store = new InMemoryDataStore();
        using (SvaramCoordinator firstLaunch = TestFixtures.CreateCoordinator(store: store))
        {
            Assert.Equal(5, firstLaunch.HistoryCount);
            Assert.Equal(2, firstLaunch.TotalUsage.SessionCount);
            firstLaunch.ClearHistory();
            Assert.Equal(0, firstLaunch.HistoryCount);
            Assert.True(firstLaunch.HasNoHistory);
        }

        // BUG-08: Second launch after ClearHistory must remain empty
        using SvaramCoordinator secondLaunch = TestFixtures.CreateCoordinator(store: store);
        Assert.Equal(0, secondLaunch.HistoryCount);
        Assert.True(secondLaunch.HasNoHistory);
    }

    [Fact]
    public async Task DictationLifecycle_GuardsMicroTapNoSpeechSelfPasteAndValidPasting()
    {
        var audio = new MockAudioCaptureService();
        var context = new MockContextBridge();
        var inserter = new MockTextInserter();
        var clipboard = new MockClipboardService();
        var handler = MockHttpMessageHandler.Sync((_, _, _) =>
            (HttpStatusCode.OK, "text/event-stream; charset=utf-8",
                MockHttpMessageHandler.MakeGeminiSseStream([
                    ("""{"decision":"Agent Directive","original_transcript":"fix build now","formatted_text":"**Objective:** Fix build now."}""", false)
                ])));

        using SvaramCoordinator coord = TestFixtures.CreateCoordinator(
            audio: audio,
            context: context,
            inserter: inserter,
            clipboard: clipboard,
            httpHandler: handler);

        coord.ClearHistory();

        // 1. Accidental micro-tap (< 0.8s) aborts silently with zero audio/content uploads
        coord.StartVoiceSession();
        audio.NextStopResult = new CapturedAudioData(TestFixtures.GenerateSineWave(440, 0.4, 8000), 16000, 0.4, false);
        await coord.FinishVoiceSessionAsync();
        Assert.True(audio.AbortSoundPlayed);
        Assert.Equal(PillStatusKind.Resting, coord.PillState.Kind);
        Assert.DoesNotContain(handler.Requests, r => r.Method != "HEAD");

        // 2. Recorded silence aborts silently with zero audio/content uploads
        coord.StartVoiceSession();
        audio.NextStopResult = new CapturedAudioData(new short[16000 * 2], 16000, 2.0, false);
        await coord.FinishVoiceSessionAsync();
        Assert.True(audio.AbortSoundPlayed);
        Assert.Equal(PillStatusKind.Resting, coord.PillState.Kind);
        Assert.DoesNotContain(handler.Requests, r => r.Method != "HEAD");

        // 3. Valid speech in external app -> strips unauthorized **, restores clipboard, auto-pastes
        context.NextContext = ActiveAppContext.Create("Cursor", processId: 4242, windowTitle: "Main.cs");
        coord.RestoreClipboardAfterPaste = true;
        coord.StartVoiceSession();
        audio.NextStopResult = new CapturedAudioData(TestFixtures.GenerateSineWave(440, 1.5, 8000), 16000, 1.5, true);
        await coord.FinishVoiceSessionAsync();

        Assert.Single(inserter.Calls);
        Assert.Equal("Objective: Fix build now.", inserter.Calls[0].Text);
        Assert.True(inserter.Calls[0].RestoreClipboard);
        Assert.Equal("Objective: Fix build now.", coord.LastOutputText);
        Assert.Equal(1, coord.HistoryCount);
        Assert.Equal(PillStatusKind.Completed, coord.PillState.Kind);

        DictationRecord recorded = coord.HistoryRecords[0];
        Assert.True(recorded.AudioRecordMs > 0);
        Assert.True(recorded.ApiTotalMs > 0);
        Assert.True(recorded.TextInsertionMs >= 0);
        Assert.True(recorded.TotalTurnaroundMs > 0);
        Assert.Equal("DirectUiaOrSendInput", recorded.InsertionMethod);

        // 4. Target is Svaram itself (self-paste guard) -> copies to clipboard without Ctrl+V auto-paste
        inserter.Calls.Clear();
        context.NextContext = ActiveAppContext.Create("Svaram", processId: 99999);
        coord.StartVoiceSession();
        audio.NextStopResult = new CapturedAudioData(TestFixtures.GenerateSineWave(440, 1.4, 8000), 16000, 1.4, true);
        await coord.FinishVoiceSessionAsync();

        Assert.Empty(inserter.Calls);
        Assert.Equal("Objective: Fix build now.", clipboard.Text);
        Assert.Equal("ClipboardCopy", coord.HistoryRecords[0].InsertionMethod);

        // 5. Inserter fails (simulated UIPI elevation or focus blocked) -> copies to clipboard with fallback toast
        inserter.Calls.Clear();
        inserter.ReturnResult = false;
        context.NextContext = ActiveAppContext.Create("ElevatedAdminApp", processId: 1337);
        coord.StartVoiceSession();
        audio.NextStopResult = new CapturedAudioData(TestFixtures.GenerateSineWave(440, 1.2, 8000), 16000, 1.2, true);
        await coord.FinishVoiceSessionAsync();

        Assert.Single(inserter.Calls);
        Assert.Equal("Objective: Fix build now.", clipboard.Text);
        Assert.Equal("ClipboardFallback", coord.HistoryRecords[0].InsertionMethod);
        Assert.Equal("Copied to clipboard (paste blocked)", coord.PillState.StatusBadgeText);
    }

    [Fact]
    public async Task VariantCancellationRace_LatestWinsAndDirectCancelsInFlightAndQuickComposeDoubleSubmitGuard()
    {
        var handler = new MockHttpMessageHandler(async (idx, req, _, ct) =>
        {
            if (idx == 1)
            {
                await Task.Delay(90, ct);
                return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                {
                    Content = new StringContent("""{"error":{"message":"Stale failure"}}""")
                };
            }
            if (idx == 2)
            {
                await Task.Delay(150, ct);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(MockHttpMessageHandler.MakeGeminiCandidateJson("Ship tomorrow 12 PM."))
                };
            }
            await Task.Delay(60, ct);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(MockHttpMessageHandler.MakeGeminiCandidateJson("Single quick card"))
            };
        });

        using SvaramCoordinator coord = TestFixtures.CreateCoordinator(httpHandler: handler);
        coord.ClearHistory();
        DictationRecord rec = DictationRecord.Create(
            audioDurationSeconds: 8.0,
            mode: OutputMode.Polish,
            modelId: GeminiPricingEstimator.ActiveModelId,
            targetAppName: "Slack",
            targetAppCategory: "Messaging / Chat",
            originalTranscript: "ship release tomorrow at noon",
            structuredOutput: "Ship release tomorrow at noon.",
            latencyMs: 220);
        coord.PrependHistory(rec);
        DictationCardViewModel card = coord.HistoryCards[0];

        // Kick off Formal, quickly supersede with Concise -> canceled task's finally must NOT clear Concise spinner!
        coord.SelectOrGenerateVariant(rec.Id, OutputMode.Email);
        Assert.True(card.IsTransforming);
        await Task.Delay(15);

        coord.SelectOrGenerateVariant(rec.Id, OutputMode.Concise);
        Assert.True(card.IsTransforming);
        await TestFixtures.WaitUntilAsync(() => !card.IsTransforming);

        Assert.Equal(OutputMode.Concise, card.ActiveMode);
        Assert.Equal("Ship tomorrow 12 PM.", card.DisplayedText);
        Assert.NotEqual(PillStatusKind.Error, coord.PillState.Kind);

        // QuickCompose double-submit guard triggers only 1 network request & 1 new history card
        coord.SelectedOutputMode = OutputMode.Email;
        coord.QuickComposeText = "double submit check";
        int countBefore = coord.HistoryCount;

        Task t1 = coord.CreateCardFromQuickTextAsync();
        Task t2 = coord.CreateCardFromQuickTextAsync();
        await Task.WhenAll(t1, t2);

        Assert.Equal(countBefore + 1, coord.HistoryCount);
        Assert.Equal(string.Empty, coord.QuickComposeText);
        Assert.Equal(3, handler.Requests.Count); // only 1 extra request for quick compose
    }

    [Fact]
    public async Task VoiceEnhanceWorkflow_TransitionsListeningToTransformingAndAccumulatesContext()
    {
        var audio = new MockAudioCaptureService();
        int step = 0;
        var handler = MockHttpMessageHandler.Sync((_, req, _) =>
        {
            if (req.Method == HttpMethod.Head)
            {
                return (HttpStatusCode.OK, "application/json", "{}");
            }
            step++;
            if (step == 1)
            {
                return (HttpStatusCode.OK, "text/event-stream; charset=utf-8",
                    MockHttpMessageHandler.MakeGeminiSseStream([("add retry with backoff", false)]));
            }
            return (HttpStatusCode.OK, "application/json",
                MockHttpMessageHandler.MakeGeminiCandidateJson("Build API client and add retry with exponential backoff."));
        });

        using SvaramCoordinator coord = TestFixtures.CreateCoordinator(audio: audio, httpHandler: handler);
        DictationCardViewModel target = coord.HistoryCards[0];
        Guid targetId = target.Id;
        double initialDuration = target.Record.AudioDurationSeconds;

        coord.ToggleEnhancePrompt(targetId);
        Assert.True(audio.IsRecording);
        Assert.True(target.IsEnhancing);
        Assert.False(target.IsTransforming);

        audio.NextStopResult = new CapturedAudioData(TestFixtures.GenerateSineWave(440, 1.2, 8000), 16000, 1.2, true);
        await coord.FinishVoiceSessionAsync();

        Assert.False(target.IsEnhancing);
        Assert.False(target.IsTransforming);
        Assert.Contains("[Additional Context]: add retry with backoff", target.Record.OriginalTranscript, StringComparison.Ordinal);
        Assert.Equal("Build API client and add retry with exponential backoff.", target.DisplayedText);
        Assert.True(target.Record.AudioDurationSeconds > initialDuration);
    }

    [Fact]
    public void DictionarySanitizerAndRetentionHighVolumeStress_AreBoundedAndFast()
    {
        using SvaramCoordinator coord = TestFixtures.CreateCoordinator();
        coord.ClearHistory();
        coord.ResetUsage();

        // Blacklisted competitor terms & legacy model strings must be rejected
        string blockedCompetitor = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String("V2lzcHIgRmxvdw=="));
        Assert.False(coord.AddDictionaryTermValue(blockedCompetitor));
        Assert.False(coord.AddDictionaryTermValue("Gemini 3.8 Flash"));
        Assert.False(coord.AddDictionaryTermValue("   "));
        Assert.False(coord.AddDictionaryTermValue("Svaram")); // already seeded

        // 1,500 records across 4 age buckets -> 200 cap + cascading retention sweeps (Test 48 parity)
        coord.HistoryRetention = HistoryRetentionOption.ThirtyDays;
        DateTimeOffset now = DateTimeOffset.UtcNow;
        for (int i = 0; i < 1500; i++)
        {
            TimeSpan age = (i % 4) switch
            {
                0 => TimeSpan.FromMinutes(10),
                1 => TimeSpan.FromHours(3),
                2 => TimeSpan.FromDays(3),
                _ => TimeSpan.FromDays(15)
            };
            coord.PrependHistory(DictationRecord.Create(
                audioDurationSeconds: 10.0,
                mode: OutputMode.SmartContextual,
                modelId: GeminiPricingEstimator.ActiveModelId,
                targetAppName: i % 2 == 0 ? "Antigravity" : "Slack",
                targetAppCategory: "General",
                originalTranscript: $"stress record {i}",
                structuredOutput: $"Stress Record #{i}",
                latencyMs: 250,
                createdAt: now - age));
        }

        Assert.Equal(200, coord.HistoryCount);
        coord.HistorySearchQuery = "Slack";
        Assert.Equal(100, coord.HistoryCards.Count);
        coord.HistorySearchQuery = string.Empty;

        coord.HistoryRetention = HistoryRetentionOption.SevenDays;
        Assert.Equal(150, coord.HistoryCount);
        coord.HistoryRetention = HistoryRetentionOption.OneDay;
        Assert.Equal(100, coord.HistoryCount);
        coord.HistoryRetention = HistoryRetentionOption.OneHour;
        Assert.Equal(50, coord.HistoryCount);

        // 1,200 usage events -> capped cleanly at 1,000
        for (int i = 0; i < 1200; i++)
        {
            coord.RecordUsageEvent(15.0, 120, 60, wordCount: 35, isPolished: i % 2 == 0, estimatedCostUsd: 0.0003);
        }
        Assert.Equal(1000, coord.TotalUsage.SessionCount);
        Assert.Equal(35000, coord.TotalUsage.TotalWords);
        Assert.Equal(1000, coord.TodayUsage.SessionCount);
    }

    [Fact]
    public void PillBadgeFormattingCurrencyCodeCardTooltipsAndDictionaryReset_MatchMacOsParity()
    {
        // Pill badge cleaning strips leading emoji icons & trailing ellipses
        PillIndicatorState processing = PillIndicatorState.Processing("✨ Antigravity • Agent Directive...");
        Assert.Equal("Antigravity • Agent Directive", processing.StatusBadgeText);

        PillIndicatorState listening = PillIndicatorState.Listening("Right Alt");
        Assert.Equal("Listening • Right Alt", listening.StatusBadgeText);

        PillIndicatorState noSpeech = PillIndicatorState.Completed("✓ No speech detected…");
        Assert.Equal("No speech detected", noSpeech.StatusBadgeText);
        Assert.True(noSpeech.IsNoSpeechCompletion);

        PillIndicatorState okDone = PillIndicatorState.Completed("⚡ Cursor • Debug Brief");
        Assert.Equal("Cursor • Debug Brief", okDone.StatusBadgeText);
        Assert.False(okDone.IsNoSpeechCompletion);

        using SvaramCoordinator coord = TestFixtures.CreateCoordinator();
        coord.SelectedCurrency = UsageCurrency.Inr;
        Assert.Equal("INR", coord.SelectedCurrencyCode);
        coord.SelectedCurrency = UsageCurrency.Usd;
        Assert.Equal("USD", coord.SelectedCurrencyCode);

        DictationCardViewModel card = coord.HistoryCards[0];
        Assert.Contains("Dynamic Billing:", card.FormattedBillingTooltip, StringComparison.Ordinal);
        Assert.Contains("Response Latency:", card.LatencyTooltip, StringComparison.Ordinal);

        // Blocked terms clear the input box just like macOS HubWindowView
        coord.NewDictionaryWord = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String("V2lzcHIgRmxvdw=="));
        coord.AddDictionaryTerm();
        Assert.Equal(string.Empty, coord.NewDictionaryWord);
        Assert.Equal("That term is blocked.", coord.DictionaryStatusMessage);
    }
}
