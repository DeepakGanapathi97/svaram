using FsCheck.Xunit;
using Svaram.Models;
using Svaram.State;
using Svaram.Stores;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Property tests verifying random setting sequences never throw, persist, and reload equal across restarts.</summary>
public sealed class AppStateSettingsPropertyTests
{
    private enum SettingMutationKind : byte
    {
        SetMode,
        SetStructurePreset,
        SetHotkey,
        SetAutoPaste,
        SetRestoreClipboard,
        SetShowPill,
        SetShowDailyStats,
        SetAppearance,
        SetRetention,
        SetCurrency,
        SetUsdToInrRate,
        SetCustomInstruction,
        ResetInstruction,
        AddDictionaryTerm,
        RemoveDictionaryTerm,
        CompleteSetup,
    }

    /// <summary>Verifies random sequences of settings changes never throw and reload with identical persisted state.</summary>
    [Property(MaxTest = 1000)]
    public async Task RandomSettingsSequencesNeverThrowAndReloadEqual(
        byte[] rawOps,
        byte[] rawArgs,
        string?[]? customTexts)
    {
        byte[] ops = rawOps is { Length: > 0 } ? rawOps : [0, 2, 11, 15];
        if (ops.Length > 24)
        {
            ops = ops[..24];
        }

        byte[] args = rawArgs is { Length: > 0 } ? rawArgs : [0, 1, 2, 3];
        string[] samples =
        [
            "Keep sentences clear.",
            "नमस्ते తెలుగు 🚀 e\u0301",
            "  trimmed instruction  ",
            "   ",
            "CustomTerm_A",
            "Gemini 3.8 Flash",
        ];
        string?[] extra = customTexts ?? [];

        using StateTestHarness harness = new();
        await harness.State.InitializeAsync();

        for (int i = 0; i < ops.Length; i++)
        {
            SettingMutationKind op = (SettingMutationKind)(ops[i] % 16);
            byte arg = args[i % args.Length];
            string text = extra.Length > 0 && extra[i % extra.Length] is { } s
                ? s
                : samples[i % samples.Length];

            switch (op)
            {
                case SettingMutationKind.SetMode:
                    harness.State.SelectedMode = OutputModeExtensions.AllCases[arg % OutputModeExtensions.AllCases.Count];
                    break;

                case SettingMutationKind.SetStructurePreset:
                    PromptStructurePreset preset = PromptStructurePresetExtensions.AllCases[arg % PromptStructurePresetExtensions.AllCases.Count];
                    harness.State.SetPreset(preset.ToRawValue(), OutputMode.StructuredPrompt);
                    break;

                case SettingMutationKind.SetHotkey:
                    harness.State.SelectedHotkey = HotkeyOptionExtensions.AllCases[arg % HotkeyOptionExtensions.AllCases.Count];
                    break;

                case SettingMutationKind.SetAutoPaste:
                    harness.State.AutoPasteIntoActiveApp = (arg & 1) == 0;
                    break;

                case SettingMutationKind.SetRestoreClipboard:
                    harness.State.RestoreClipboardAfterPaste = (arg & 1) == 0;
                    break;

                case SettingMutationKind.SetShowPill:
                    harness.State.ShowFloatingPill = (arg & 1) == 0;
                    break;

                case SettingMutationKind.SetShowDailyStats:
                    harness.State.ShowDailyStatistics = (arg & 1) == 0;
                    break;

                case SettingMutationKind.SetAppearance:
                    harness.State.Appearance = AppearancePreferenceExtensions.AllCases[arg % AppearancePreferenceExtensions.AllCases.Count];
                    break;

                case SettingMutationKind.SetRetention:
                    harness.State.HistoryRetention = HistoryRetentionOptionExtensions.AllCases[arg % HistoryRetentionOptionExtensions.AllCases.Count];
                    break;

                case SettingMutationKind.SetCurrency:
                    harness.State.SelectedCurrency = UsageCurrencyExtensions.AllCases[arg % UsageCurrencyExtensions.AllCases.Count];
                    break;

                case SettingMutationKind.SetUsdToInrRate:
                    double rate = 70.0 + (arg % 40) + 0.25;
                    harness.State.UsdToInrRate = rate;
                    break;

                case SettingMutationKind.SetCustomInstruction:
                    OutputMode targetMode = OutputModeExtensions.AllCases[arg % OutputModeExtensions.AllCases.Count];
                    harness.State.SetInstruction(text, targetMode);
                    break;

                case SettingMutationKind.ResetInstruction:
                    harness.State.ResetInstruction(OutputModeExtensions.AllCases[arg % OutputModeExtensions.AllCases.Count]);
                    break;

                case SettingMutationKind.AddDictionaryTerm:
                    _ = harness.State.AddDictionaryTerm(text);
                    break;

                case SettingMutationKind.RemoveDictionaryTerm:
                    if (harness.State.DictionaryTerms.Count > 0)
                    {
                        harness.State.RemoveDictionaryTerm(harness.State.DictionaryTerms[arg % harness.State.DictionaryTerms.Count]);
                    }

                    break;

                case SettingMutationKind.CompleteSetup:
                    harness.State.CompleteSetup();
                    break;
            }
        }

        await harness.State.FlushStorageAsync();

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
        await reloaded.InitializeAsync();

        Assert.Equal(harness.State.SelectedModelId, reloaded.SelectedModelId);
        Assert.Equal(harness.State.SelectedMode, reloaded.SelectedMode);
        Assert.Equal(harness.State.PromptStructurePreset, reloaded.PromptStructurePreset);
        Assert.Equal(harness.State.SelectedHotkey, reloaded.SelectedHotkey);
        Assert.Equal(harness.State.AutoPasteIntoActiveApp, reloaded.AutoPasteIntoActiveApp);
        Assert.Equal(harness.State.RestoreClipboardAfterPaste, reloaded.RestoreClipboardAfterPaste);
        Assert.Equal(harness.State.ShowFloatingPill, reloaded.ShowFloatingPill);
        Assert.Equal(harness.State.ShowDailyStatistics, reloaded.ShowDailyStatistics);
        Assert.Equal(harness.State.Appearance, reloaded.Appearance);
        Assert.Equal(harness.State.HistoryRetention, reloaded.HistoryRetention);
        Assert.Equal(harness.State.SelectedCurrency, reloaded.SelectedCurrency);
        Assert.Equal(harness.State.UsdToInrRate, reloaded.UsdToInrRate);
        Assert.Equal(harness.State.HasCompletedSetup, reloaded.HasCompletedSetup);
        Assert.Equal(harness.State.CustomPrompts, reloaded.CustomPrompts);
        Assert.Equal(harness.State.SelectedModePresets, reloaded.SelectedModePresets);
        if (harness.State.DictionaryTerms.Count > 0)
        {
            IReadOnlyList<string> expectedTerms = DictionaryStore.Sanitize(
                harness.State.DictionaryTerms.Concat(DictionaryStore.DefaultTerms));
            Assert.Equal(expectedTerms, reloaded.DictionaryTerms);
        }
        else
        {
            Assert.Equal(DictionaryStore.DefaultTerms, reloaded.DictionaryTerms);
        }
    }

    /// <summary>Verifies ComputeDelayUntilNextMidnightRefresh never throws and stays bounded between 1s and 25h across arbitrary instants and offsets.</summary>
    [Property(MaxTest = 1000)]
    public void MidnightDelayCalculationIsAlwaysValidAndAtLeastOneSecond(long unixSeconds, sbyte offsetHalfHours)
    {
        long clampedSeconds = Math.Clamp(unixSeconds, 0L, 4_102_444_800L);
        int clampedHalfHours = Math.Clamp((int)offsetHalfHours, -24, 28);
        DateTimeOffset utcNow = DateTimeOffset.FromUnixTimeSeconds(clampedSeconds);
        TimeZoneInfo tz = TimeZoneInfo.CreateCustomTimeZone(
            "TestZone",
            TimeSpan.FromMinutes(clampedHalfHours * 30),
            "Test",
            "Test");

        TimeSpan delay1 = AppState.ComputeDelayUntilNextMidnightRefresh(utcNow, tz);
        TimeSpan delay2 = AppState.ComputeDelayUntilNextMidnightRefresh(utcNow, tz);

        Assert.Equal(delay1, delay2);
        Assert.True(delay1 >= TimeSpan.FromSeconds(1));
        Assert.True(delay1 <= TimeSpan.FromHours(24) + TimeSpan.FromSeconds(2));
    }
}
