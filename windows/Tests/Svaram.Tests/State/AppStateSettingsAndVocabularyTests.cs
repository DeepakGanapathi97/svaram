using System.Text;
using Svaram.Models;
using Svaram.State;
using Svaram.Stores;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Verifies settings persistence, mode/preset/instruction editing, vocabulary rules, and navigation triggers.</summary>
public sealed class AppStateSettingsAndVocabularyTests
{
    /// <summary>Ports AppStateAndStoresTests.isolatedSettingsAndPersistence across every setting, preset, instruction, dictionary, navigation trigger, and reload.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "AppStateAndStoresTests.isolatedSettingsAndPersistence")]
    public async Task IsolatedSettingsPersistencePresetsDictionaryAndNavigationTriggersMatchMacOS()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();

        // Preseed legacy and deprecated keys on disk before InitializeAsync.
        string preseededJson = """
            {
              "svara.skipPolishing": true,
              "svara.apiKey": "AIzaLegacyKey",
              "svara.enableDynamicPersona": false,
              "svara.includeCursorContext": false
            }
            """;
        await File.WriteAllTextAsync(harness.Paths.SettingsFilePath, preseededJson, Encoding.UTF8, ct);
        await harness.State.InitializeAsync(ct);

        // Deprecated keys purged; defaults match macOS (except Windows default hotkey CtrlWin).
        Assert.False(harness.Settings.ContainsKey("svara.skipPolishing"));
        Assert.False(harness.Settings.ContainsKey("svaram.isSmartContextualPolishingEnabled"));
        Assert.False(harness.Settings.ContainsKey("svaram.useCustomModelId"));
        Assert.False(harness.Settings.ContainsKey("svara.apiKey"));
        Assert.False(harness.Settings.ContainsKey("svara.enableDynamicPersona"));
        Assert.False(harness.Settings.ContainsKey("svara.includeCursorContext"));

        Assert.Equal(OutputMode.SmartContextual, harness.State.SelectedMode);
        Assert.Equal(OutputMode.SmartContextual, harness.State.EditingMode);
        Assert.Equal(GeminiModelInfo.TranscriptionModelId, harness.State.EffectiveModelId);
        Assert.Equal(HotkeyOptionExtensions.Default, harness.HotkeySource.SelectedHotkey);

        // Mode changes reset expanders on Direct / SmartContextual and update EditingMode + DraftInstructionText.
        harness.State.IsStylePresetsExpanded = true;
        harness.State.IsPromptEditorExpanded = true;
        foreach (OutputMode mode in OutputModeExtensions.AllCases)
        {
            harness.State.SelectedMode = mode;
            Assert.Equal(mode, harness.State.EditingMode);
            Assert.Equal(harness.State.Instruction(mode), harness.State.DraftInstructionText);
            if (mode is OutputMode.Direct or OutputMode.SmartContextual)
            {
                Assert.False(harness.State.IsStylePresetsExpanded);
                Assert.False(harness.State.IsPromptEditorExpanded);
            }
        }

        // Structured prompt preset syncs PromptStructurePreset and SelectedPresetId.
        harness.State.SelectedMode = OutputMode.StructuredPrompt;
        harness.State.SetPreset(PromptStructurePreset.FullTechnicalSpec.ToRawValue(), OutputMode.StructuredPrompt);
        Assert.Equal(PromptStructurePreset.FullTechnicalSpec, harness.State.PromptStructurePreset);
        Assert.Equal(
            PromptStructurePreset.FullTechnicalSpec.ToRawValue(),
            harness.State.SelectedPresetId(OutputMode.StructuredPrompt));

        // Custom instruction sets preset to custom_template; reset restores default preset and removes custom prompt.
        harness.State.SetInstruction("Custom CEO instruction", OutputMode.Formal);
        Assert.Equal("custom_template", harness.State.SelectedPresetId(OutputMode.Formal));
        Assert.Equal("Custom CEO instruction", harness.State.Instruction(OutputMode.Formal));
        Assert.Equal("Custom CEO instruction", harness.State.DraftInstructionText);

        harness.State.ResetInstruction(OutputMode.Formal);
        string expectedDefaultFormal = ModeStylePreset.PresetsFor(OutputMode.Formal)[0].Id;
        Assert.Equal(expectedDefaultFormal, harness.State.SelectedPresetId(OutputMode.Formal));
        Assert.False(harness.State.CustomPrompts.ContainsKey(OutputMode.Formal.ToRawValue()));

        // Mutate every preference, verify FX cache status, dictionary, and navigation triggers.
        List<bool> pillVisibilityEvents = [];
        List<AppearancePreference> appearanceEvents = [];
        harness.State.FloatingPillVisibilityChanged += pillVisibilityEvents.Add;
        harness.State.AppearanceChanged += appearanceEvents.Add;

        harness.State.SelectedHotkey = HotkeyOption.RightCtrl;
        Assert.Equal(HotkeyOption.RightCtrl, harness.HotkeySource.SelectedHotkey);
        harness.State.AutoPasteIntoActiveApp = false;
        harness.State.RestoreClipboardAfterPaste = true;
        harness.State.ShowFloatingPill = false;
        harness.State.ShowDailyStatistics = false;
        harness.State.Appearance = AppearancePreference.Dark;
        Assert.Equal([AppearancePreference.Dark], appearanceEvents);
        harness.State.HistoryRetention = HistoryRetentionOption.ThirtyDays;
        harness.State.SelectedCurrency = UsageCurrency.Usd;
        harness.State.UsdToInrRate = 88.25;
        harness.Settings.SetLastExchangeRateFetchTime((harness.Time.GetUtcNow() - DateTimeOffset.UnixEpoch).TotalSeconds);
        harness.State.RefreshExchangeRate(force: false);
        Assert.False(harness.State.IsFetchingExchangeRate);
        Assert.Contains("Updated today", harness.State.ExchangeRateFetchStatus, StringComparison.Ordinal);

        harness.State.SetInstruction("Persisted custom formal instruction", OutputMode.Formal);
        Assert.True(harness.State.AddDictionaryTerm("TestBrandX"));
        harness.State.SelectedMode = OutputMode.Polish;

        harness.State.NavigateToShortcutSettings();
        Assert.Equal(HubTab.Preferences, harness.State.SelectedTab);
        Assert.Equal(1, harness.State.ScrollToShortcutSettingsTrigger);
        harness.State.NavigateToUsageSettings();
        Assert.Equal(1, harness.State.ScrollToUsageSettingsTrigger);

        await harness.State.FlushStorageAsync(ct);

        // Reload into a fresh AppState using the same paths and verify every persisted setting survives.
        using JsonSettingsStore reloadedSettings = new(harness.Paths, harness.Time);
        using HistoryStore reloadedHistory = new(harness.Paths, reloadedSettings, harness.Time);
        using UsageStore reloadedUsage = new(harness.Paths, harness.Time);
        DictionaryStore reloadedDict = new(reloadedSettings);
        using StudioDraftStore reloadedDraft = new(harness.Paths, harness.Time);
        using AppState state2 = new(
            reloadedSettings,
            reloadedHistory,
            reloadedUsage,
            reloadedDict,
            reloadedDraft,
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
        await state2.InitializeAsync(ct);

        Assert.Equal(OutputMode.Polish, state2.SelectedMode);
        Assert.Equal(HotkeyOption.RightCtrl, state2.SelectedHotkey);
        Assert.Equal(HotkeyOption.RightCtrl, harness.HotkeySource.SelectedHotkey);
        Assert.False(state2.AutoPasteIntoActiveApp);
        Assert.True(state2.RestoreClipboardAfterPaste);
        Assert.False(state2.ShowFloatingPill);
        Assert.False(state2.ShowDailyStatistics);
        Assert.Equal(AppearancePreference.Dark, state2.Appearance);
        Assert.Equal(HistoryRetentionOption.ThirtyDays, state2.HistoryRetention);
        Assert.Equal(UsageCurrency.Usd, state2.SelectedCurrency);
        Assert.Equal(88.25, state2.UsdToInrRate);
        Assert.Equal(PromptStructurePreset.FullTechnicalSpec, state2.PromptStructurePreset);
        Assert.Equal("custom_template", state2.SelectedPresetId(OutputMode.Formal));
        Assert.Equal("Persisted custom formal instruction", state2.Instruction(OutputMode.Formal));
        Assert.Contains("TestBrandX", state2.DictionaryTerms);
    }

    /// <summary>Ports UIContractTests.hubTabAndModePresetDeduplication for AppState.CombinedModePresetTitle.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "UIContractTests.hubTabAndModePresetDeduplication")]
    public async Task CombinedModePresetTitleDeduplicatesSmartAndConciseLabels()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        Assert.Equal("Smart Contextual", harness.State.CombinedModePresetTitle(OutputMode.SmartContextual));
        Assert.Equal("Smart Contextual", harness.State.CombinedModePresetTitle(OutputMode.SmartContextual, concise: true));
        Assert.Equal("Structured Prompt · Adaptive Spec", harness.State.CombinedModePresetTitle(OutputMode.StructuredPrompt));
        Assert.Equal("Prompt · Adaptive Spec", harness.State.CombinedModePresetTitle(OutputMode.StructuredPrompt, concise: true));
        Assert.Equal("Direct Transcript", harness.State.CombinedModePresetTitle(OutputMode.Direct));
    }

    /// <summary>Ports AppStateAndStoresTests.historyLifecycleQuickComposeAndCloudCopy dictionary insertion/removal rules.</summary>
    [Fact(Timeout = 5000)]
    [Trait("Parity", "AppStateAndStoresTests.historyLifecycleQuickComposeAndCloudCopy")]
    public async Task DictionaryAddRemoveAndBannedGuardsMatchMacOS()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        string blockedCompetitor = Encoding.UTF8.GetString(Convert.FromBase64String("V2lzcHIgRmxvdw=="));
        Assert.True(AppState.IsBlacklistedTerm(blockedCompetitor));
        Assert.False(harness.State.AddDictionaryTerm(blockedCompetitor));
        Assert.False(harness.State.AddDictionaryTerm("Gemini 3.8 Flash"));
        Assert.False(harness.State.AddDictionaryTerm("   "));
        Assert.False(harness.State.AddDictionaryTerm("Svaram"));
        Assert.False(harness.State.AddDictionaryTerm("svaram"));
        Assert.Contains("Hinglish", harness.State.DictionaryTerms);
        Assert.Equal(DictionaryStore.DefaultTerms, AppState.DefaultDictionaryTerms);

        Assert.True(harness.State.AddDictionaryTerm("CoreAudio"));
        Assert.Contains("CoreAudio", harness.State.DictionaryTerms);
        harness.State.RemoveDictionaryTerm("CoreAudio");
        Assert.DoesNotContain("CoreAudio", harness.State.DictionaryTerms);

        // UI helper clears NewDictionaryWord when inserted, blacklisted, or blocked 3.8 Flash.
        harness.State.NewDictionaryWord = "  Fastify  ";
        harness.State.AddDictionaryTermFromUi();
        Assert.Equal(string.Empty, harness.State.NewDictionaryWord);
        Assert.Contains("Fastify", harness.State.DictionaryTerms);

        harness.State.NewDictionaryWord = blockedCompetitor;
        harness.State.AddDictionaryTermFromUi();
        Assert.Equal(string.Empty, harness.State.NewDictionaryWord);

        harness.State.NewDictionaryWord = "Gemini 3.8 Flash";
        harness.State.AddDictionaryTermFromUi();
        Assert.Equal(string.Empty, harness.State.NewDictionaryWord);

        harness.State.NewDictionaryWord = "Svaram";
        harness.State.AddDictionaryTermFromUi();
        Assert.Equal("Svaram", harness.State.NewDictionaryWord);

        // Pin macOS DictionaryStore.loadTerms behavior: removing a built-in default term removes it in-memory,
        // while reloading re-merges missing DefaultTerms at the tail.
        harness.State.RemoveDictionaryTerm("prepone");
        Assert.DoesNotContain("prepone", harness.State.DictionaryTerms);
        await harness.State.FlushStorageAsync(ct);

        using JsonSettingsStore reloadedSettings = new(harness.Paths, harness.Time);
        using HistoryStore reloadedHistory = new(harness.Paths, reloadedSettings, harness.Time);
        using UsageStore reloadedUsage = new(harness.Paths, harness.Time);
        DictionaryStore reloadedDict = new(reloadedSettings);
        using StudioDraftStore reloadedDraft = new(harness.Paths, harness.Time);
        using AppState reloaded = new(
            reloadedSettings,
            reloadedHistory,
            reloadedUsage,
            reloadedDict,
            reloadedDraft,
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
        Assert.Contains("prepone", reloaded.DictionaryTerms);
    }

    /// <summary>Verifies SelectModel normalization, matching preset instructions, Unicode terms/prompts, non-finite FX guards, and post-dispose no-ops.</summary>
    [Fact(Timeout = 5000)]
    public async Task SettingsEdgeCasesUnicodePromptsNonFiniteFxGuardsAndDisposeSafetyWorkCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        // SelectModel forces transcriptionModelId regardless of input.
        harness.State.SelectModel("ignored-other-model");
        Assert.Equal(GeminiModelInfo.TranscriptionModelId, harness.State.SelectedModelId);

        // Whitespace SetInstruction is ignored.
        harness.State.SetInstruction("   \t\n ", OutputMode.Formal);
        Assert.NotEqual("custom_template", harness.State.SelectedPresetId(OutputMode.Formal));

        // Setting instruction equal to active preset's SystemInstruction keeps active preset instead of switching to custom_template.
        ModeStylePreset diplomatic = ModeStylePreset.PresetsFor(OutputMode.Formal).First(p => p.Id == "diplomatic");
        harness.State.SetPreset("diplomatic", OutputMode.Formal);
        harness.State.SetInstruction(diplomatic.SystemInstruction, OutputMode.Formal);
        Assert.Equal("diplomatic", harness.State.SelectedPresetId(OutputMode.Formal));
        Assert.Equal(diplomatic.Id, harness.State.ActivePreset(OutputMode.Formal).Id);

        // Unicode (Hindi, Telugu, emoji, combining marks) in instructions and vocabulary.
        const string unicodePrompt = "नमस्ते తెలుగు 🚀 e\u0301 a\u0300\u0323";
        harness.State.SetInstruction(unicodePrompt, OutputMode.Polish);
        Assert.Equal("custom_template", harness.State.SelectedPresetId(OutputMode.Polish));
        Assert.Equal(unicodePrompt, harness.State.Instruction(OutputMode.Polish));
        Assert.True(harness.State.AddDictionaryTerm("  తెలుగు_🚀_e\u0301  "));
        Assert.Contains("తెలుగు_🚀_e\u0301", harness.State.DictionaryTerms);
        harness.State.RemoveDictionaryTerm("does-not-exist");

        // Non-finite / non-positive FX rates never throw from setter.
        double previousRate = harness.State.UsdToInrRate;
        harness.State.UsdToInrRate = double.NaN;
        harness.State.UsdToInrRate = double.PositiveInfinity;
        harness.State.UsdToInrRate = double.NegativeInfinity;
        Assert.Equal(previousRate, harness.State.UsdToInrRate);

        // Commands execute navigation and UI expanders work.
        harness.State.IsModelListExpanded = true;
        harness.State.IsShortcutSettingsExpanded = true;
        harness.State.IsPillHovering = true;
        Assert.True(harness.State.IsModelListExpanded);
        Assert.True(harness.State.IsShortcutSettingsExpanded);
        Assert.True(harness.State.IsPillHovering);
        harness.State.NavigateToShortcutSettingsCommand.Execute(null);
        Assert.Equal(HubTab.Preferences, harness.State.SelectedTab);
        Assert.Equal(1, harness.State.ScrollToShortcutSettingsTrigger);
        harness.State.NavigateToUsageSettingsCommand.Execute(null);
        Assert.Equal(1, harness.State.ScrollToUsageSettingsTrigger);

        // Post-dispose operations are safe no-ops.
        harness.State.Dispose();
        Assert.False(harness.State.AddDictionaryTerm("AfterDispose"));
        harness.State.RemoveDictionaryTerm("Svaram");
        harness.State.SetPreset("balanced", OutputMode.Polish);
        harness.State.SetInstruction("After dispose", OutputMode.Polish);
        harness.State.ResetInstruction(OutputMode.Polish);
        harness.State.NavigateToShortcutSettings();
        harness.State.NavigateToUsageSettings();
        harness.State.AddDictionaryTermFromUi();
        harness.State.SelectModel("ignored");
    }

    /// <summary>Verifies dictionary command execution, blacklisted-term UI clearing, null term guards, and default FX service disposal.</summary>
    [Fact(Timeout = 5000)]
    public async Task VocabularyCommandsBlockedUiEntryAndDefaultExchangeRateServiceWork()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new();
        await harness.State.InitializeAsync(ct);

        Assert.False(harness.State.AddDictionaryTerm(null));
        harness.State.RemoveDictionaryTerm(null);

        // UI add clears NewDictionaryWord on accepted term or blacklisted substring.
        harness.State.NewDictionaryWord = "MyCustomWord";
        harness.State.AddDictionaryTermFromUiCommand.Execute(null);
        Assert.Contains("MyCustomWord", harness.State.DictionaryTerms);
        Assert.Equal(string.Empty, harness.State.NewDictionaryWord);

        harness.State.NewDictionaryWord = "using gemini 3.8 flash here";
        harness.State.AddDictionaryTermFromUi();
        Assert.DoesNotContain("using gemini 3.8 flash here", harness.State.DictionaryTerms);
        Assert.Equal(string.Empty, harness.State.NewDictionaryWord);

        harness.State.RemoveDictionaryTermCommand.Execute("MyCustomWord");
        Assert.DoesNotContain("MyCustomWord", harness.State.DictionaryTerms);

        // Blank preset ID is ignored without altering active preset.
        string beforeBlankPreset = harness.State.SelectedPresetId(OutputMode.Polish);
        harness.State.SetPreset("   ", OutputMode.Polish);
        Assert.Equal(beforeBlankPreset, harness.State.SelectedPresetId(OutputMode.Polish));

        // Constructing AppState with default exchangeRateService (null) uses DefaultExchangeRateService and disposes cleanly.
        using AppState defaultFxState = new(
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
            exchangeRateService: null,
            secretStore: harness.SecretStore,
            localModelStore: harness.LocalModelStore,
            localEngineSupervisor: harness.LocalEngineSupervisor,
            ollamaFormatter: harness.OllamaFormatter);
        Assert.Null(defaultFxState.ExchangeRateFetchStatus);
        Assert.Equal(PipelineDefaults.DefaultUsdToInrRate, defaultFxState.UsdToInrRate);
    }
}
