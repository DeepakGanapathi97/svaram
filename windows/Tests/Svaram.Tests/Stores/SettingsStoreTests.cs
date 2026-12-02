using System.Globalization;
using System.Text;
using System.Text.Json;
using FsCheck.Xunit;
using Svaram.Models;
using Svaram.Stores;
using Svaram.Tests.Fixtures;
using Xunit;

namespace Svaram.Tests.Stores;

/// <summary>Verifies JsonSettingsStore, SettingsResolver, legacy migration, debounce, concurrency, and golden defaults.</summary>
public sealed class SettingsStoreTests
{
    /// <summary>Ports Swift legacy svara.* to svaram.* migration: preserves values, removes old keys, and keeps existing canonical values.</summary>
    [Fact]
    [Trait("Parity", "AppStateAndStoresTests.legacyPreferencesMigration")]
    public async Task LegacyPreferencesMigrationPreservesValuesAndRemovesOldKeys()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        string legacyJson = """
            {
              "svara.selectedModelId": "legacy-model",
              "svara.selectedMode": "polish",
              "svara.promptStructurePreset": null,
              "svara.selectedHotkey": "right_ctrl",
              "svara.autoPaste": false,
              "svara.restoreClipboard": true,
              "svara.showFloatingPill": false,
              "svaram.showFloatingPill": true,
              "svara.showDailyStatistics": false,
              "svara.historyRetention": "30_days",
              "svara.customPrompts": {"formal": "Legacy formal"},
              "svara.selectedModePresets": {"formal": "custom_template"},
              "svara.dictionaryTerms": ["Svaram", "CustomTerm"],
              "svara.selectedCurrency": "INR",
              "svara.usdToInrRate": 84.25,
              "svara.lastExchangeRateFetchTime": 1700000000.0,
              "svara.hasSeededStarterHistory": true
            }
            """;
        await File.WriteAllTextAsync(scope.Paths.SettingsFilePath, legacyJson, Encoding.UTF8, ct);

        await using JsonSettingsStore store = new(scope.Paths, scope.Time, new RegionInfo("US"));
        await store.LoadAsync(ct);

        Assert.Equal("legacy-model", store.GetSelectedModelId());
        Assert.Equal(OutputMode.Polish, store.GetSelectedMode());
        Assert.Equal(HotkeyOption.RightCtrl, store.GetSelectedHotkey());
        Assert.False(store.GetAutoPaste());
        Assert.True(store.GetRestoreClipboard());
        // Existing canonical value must not be overwritten by legacy key.
        Assert.True(store.GetShowFloatingPill());
        Assert.False(store.GetShowDailyStatistics());
        Assert.Equal(HistoryRetentionOption.ThirtyDays, store.GetHistoryRetention());
        Assert.Equal("Legacy formal", store.GetCustomPrompts()["formal"]);
        Assert.Equal("custom_template", store.GetSelectedModePresets()["formal"]);
        Assert.Equal(["Svaram", "CustomTerm"], store.GetDictionaryTerms());
        Assert.Equal(UsageCurrency.Inr, store.GetSelectedCurrency());
        Assert.Equal(84.25, store.GetUsdToInrRate());
        Assert.Equal(1700000000.0, store.GetLastExchangeRateFetchTime());
        Assert.True(store.GetHasSeededStarterHistory());
        // JSON null legacy values are removed without creating null canonical entries.
        Assert.False(store.ContainsKey(PreferencesKeys.PromptStructurePreset));

        foreach ((string legacyKey, _) in PreferencesKeys.LegacyMigrations)
        {
            Assert.False(store.ContainsKey(legacyKey));
        }

        await store.FlushAsync(ct);
        string persisted = await File.ReadAllTextAsync(scope.Paths.SettingsFilePath, ct);
        using JsonDocument doc = JsonDocument.Parse(persisted);
        Assert.False(doc.RootElement.TryGetProperty("svara.selectedMode", out _));
        Assert.Equal("polish", doc.RootElement.GetProperty(PreferencesKeys.SelectedMode).GetString());
    }

    /// <summary>Ports Swift isolatedSettingsAndPersistence: deprecated purge, defaults, presets, custom prompts, and reload.</summary>
    [Fact]
    [Trait("Parity", "AppStateAndStoresTests.isolatedSettingsAndPersistence")]
    public async Task SettingsPersistenceDeprecatedPurgePresetsAndReloadMatchMacOS()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        string preseeded = """
            {
              "svara.apiKey": "AIzaLegacyKey",
              "svaram.apiKey": "AIzaLegacy2",
              "geminiflow.apiKey": "AIzaLegacy3",
              "svara.skipPolishing": true,
              "svara.enableDynamicPersona": false,
              "svara.includeCursorContext": false,
              "svara.customModelId": "custom",
              "svara.useCustomModelId": true,
              "svara.isSmartContextualPolishingEnabled": false,
              "unknownFutureFlag": { "enabled": true, "count": 42 }
            }
            """;
        await File.WriteAllTextAsync(scope.Paths.SettingsFilePath, preseeded, Encoding.UTF8, ct);

        await using (JsonSettingsStore store = new(scope.Paths, scope.Time, new RegionInfo("US")))
        {
            await store.LoadAsync(ct);

            string[] deprecatedKeys =
            [
                "svara.apiKey",
                "svaram.apiKey",
                "geminiflow.apiKey",
                "svara.skipPolishing",
                "svara.enableDynamicPersona",
                "svara.includeCursorContext",
                "svara.customModelId",
                "svara.useCustomModelId",
                "svara.isSmartContextualPolishingEnabled",
            ];
            foreach (string key in deprecatedKeys)
            {
                Assert.False(store.ContainsKey(key));
            }

            Assert.Equal(GeminiModelInfo.TranscriptionModelId, store.GetSelectedModelId());
            Assert.Equal(OutputMode.SmartContextual, store.GetSelectedMode());
            Assert.Equal(PromptStructurePreset.StandardSpec, store.GetPromptStructurePreset());
            Assert.Equal(HotkeyOption.CtrlWin, store.GetSelectedHotkey());
            Assert.True(store.GetAutoPaste());
            Assert.False(store.GetRestoreClipboard());
            Assert.True(store.GetShowFloatingPill());
            Assert.True(store.GetShowDailyStatistics());
            Assert.Equal(AppearancePreference.System, store.GetAppearance());
            Assert.False(store.GetHasCompletedSetup());
            Assert.False(store.GetHasDictatedOnce());
            Assert.Equal(HistoryRetentionOption.SevenDays, store.GetHistoryRetention());
            Assert.Empty(store.GetCustomPrompts());
            Assert.Empty(store.GetSelectedModePresets());
            Assert.Equal(DictionaryStore.DefaultTerms, store.GetDictionaryTerms());
            Assert.Equal(UsageCurrency.Usd, store.GetSelectedCurrency());
            Assert.Equal(86.50, store.GetUsdToInrRate());
            Assert.Equal(0.0, store.GetLastExchangeRateFetchTime());
            Assert.False(store.GetHasSeededStarterHistory());

            // SettingsResolver: structured prompt preset & custom prompt resolution
            Assert.Equal(
                PromptStructurePreset.FullTechnicalSpec.ToRawValue(),
                SettingsResolver.SelectedPresetId(
                    OutputMode.StructuredPrompt,
                    new Dictionary<string, string>(),
                    PromptStructurePreset.FullTechnicalSpec));

            Dictionary<string, string> customPrompts = new() { ["formal"] = "  Custom CEO instruction  " };
            Dictionary<string, string> modePresets = new() { ["formal"] = "custom_template" };
            Assert.Equal(
                "custom_template",
                SettingsResolver.SelectedPresetId(OutputMode.Formal, modePresets, PromptStructurePreset.StandardSpec));
            Assert.Equal(
                "Custom CEO instruction",
                SettingsResolver.ResolvedInstruction(OutputMode.Formal, modePresets, PromptStructurePreset.StandardSpec, customPrompts));

            // Persist all mutations
            store.SetSelectedHotkey(HotkeyOption.RightAlt);
            store.SetAutoPaste(false);
            store.SetRestoreClipboard(true);
            store.SetShowFloatingPill(false);
            store.SetShowDailyStatistics(false);
            store.SetAppearance(AppearancePreference.Dark);
            store.SetHasCompletedSetup(true);
            store.SetHasDictatedOnce(true);
            store.SetHistoryRetention(HistoryRetentionOption.ThirtyDays);
            store.SetSelectedCurrency(UsageCurrency.Inr);
            store.SetUsdToInrRate(88.25);
            store.SetLastExchangeRateFetchTime(1750000000.5);
            store.SetPromptStructurePreset(PromptStructurePreset.FullTechnicalSpec);
            store.SetSelectedModePresets(modePresets);
            store.SetCustomPrompts(new Dictionary<string, string> { ["formal"] = "Persisted custom formal instruction" });
            store.SetSelectedMode(OutputMode.Polish);
            store.SetDictionaryTerms([.. DictionaryStore.DefaultTerms, "TestBrandX", "नमस्ते 🚀"]);

            await store.FlushAsync(ct);
        }

        await using JsonSettingsStore reloaded = new(scope.Paths, scope.Time, new RegionInfo("US"));
        await reloaded.LoadAsync(ct);

        Assert.Equal(OutputMode.Polish, reloaded.GetSelectedMode());
        Assert.Equal(HotkeyOption.RightAlt, reloaded.GetSelectedHotkey());
        Assert.False(reloaded.GetAutoPaste());
        Assert.True(reloaded.GetRestoreClipboard());
        Assert.False(reloaded.GetShowFloatingPill());
        Assert.False(reloaded.GetShowDailyStatistics());
        Assert.Equal(AppearancePreference.Dark, reloaded.GetAppearance());
        Assert.True(reloaded.GetHasCompletedSetup());
        Assert.True(reloaded.GetHasDictatedOnce());
        Assert.Equal(HistoryRetentionOption.ThirtyDays, reloaded.GetHistoryRetention());
        Assert.Equal(UsageCurrency.Inr, reloaded.GetSelectedCurrency());
        Assert.Equal(88.25, reloaded.GetUsdToInrRate());
        Assert.Equal(1750000000.5, reloaded.GetLastExchangeRateFetchTime());
        Assert.Equal(PromptStructurePreset.FullTechnicalSpec, reloaded.GetPromptStructurePreset());
        Assert.Equal(
            "Persisted custom formal instruction",
            SettingsResolver.ResolvedInstruction(
                OutputMode.Formal,
                reloaded.GetSelectedModePresets(),
                reloaded.GetPromptStructurePreset(),
                reloaded.GetCustomPrompts()));
        Assert.Contains("TestBrandX", reloaded.GetDictionaryTerms());
        Assert.Contains("नमस्ते 🚀", reloaded.GetDictionaryTerms());

        // Unknown keys are preserved across load and save.
        Assert.True(reloaded.TryGetRawValue("unknownFutureFlag", out JsonElement preserved));
        Assert.True(preserved.GetProperty("enabled").GetBoolean());
        Assert.Equal(42, preserved.GetProperty("count").GetInt32());
    }

    /// <summary>Verifies preferencesKeys in models.json golden match JsonSettingsStore defaults and keys.</summary>
    [Fact]
    public async Task GoldenPreferencesKeysAndDefaultsMatchModelsFixture()
    {
        using JsonDocument doc = FixtureLoader.LoadDocument("models.json.gz");
        JsonElement[] prefEntries = doc.RootElement.GetProperty("preferencesKeys").EnumerateArray().ToArray();
        Assert.Equal(19, prefEntries.Length);

        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using JsonSettingsStore inStore = new(scope.Paths, scope.Time, new RegionInfo("IN"));
        await inStore.LoadAsync(ct);

        await using JsonSettingsStore usStore = new(new StoragePaths(Path.Combine(scope.RootDirectory, "us")), scope.Time, new RegionInfo("US"));
        await usStore.LoadAsync(ct);
        Assert.Equal(UsageCurrency.Usd, usStore.GetSelectedCurrency());

        foreach (JsonElement entry in prefEntries)
        {
            string name = entry.GetProperty("name").GetString()!;
            string canonical = entry.GetProperty("canonicalKey").GetString()!;
            string? expectedLegacy = entry.GetProperty("legacyKey").ValueKind == JsonValueKind.Null
                ? null
                : entry.GetProperty("legacyKey").GetString();
            Assert.Equal(PreferencesKeys.AllCanonicalKeys[name], canonical);
            if (expectedLegacy is not null)
            {
                Assert.Contains((expectedLegacy, canonical), PreferencesKeys.LegacyMigrations);
            }

            switch (name)
            {
                case "selectedModelId":
                    Assert.Equal(entry.GetProperty("defaultString").GetString(), inStore.GetSelectedModelId());
                    break;
                case "selectedMode":
                    Assert.Equal(entry.GetProperty("defaultString").GetString(), inStore.GetSelectedMode().ToRawValue());
                    break;
                case "promptStructurePreset":
                    Assert.Equal(entry.GetProperty("defaultString").GetString(), inStore.GetPromptStructurePreset().ToRawValue());
                    break;
                case "selectedHotkey":
                    // Windows: default hotkey is ctrl_win instead of macOS right_option.
                    Assert.Equal("ctrl_win", inStore.GetSelectedHotkey().ToRawValue());
                    break;
                case "autoPaste":
                    Assert.Equal(entry.GetProperty("defaultBool").GetBoolean(), inStore.GetAutoPaste());
                    break;
                case "restoreClipboard":
                    Assert.Equal(entry.GetProperty("defaultBool").GetBoolean(), inStore.GetRestoreClipboard());
                    break;
                case "showFloatingPill":
                    Assert.Equal(entry.GetProperty("defaultBool").GetBoolean(), inStore.GetShowFloatingPill());
                    break;
                case "showDailyStatistics":
                    Assert.Equal(entry.GetProperty("defaultBool").GetBoolean(), inStore.GetShowDailyStatistics());
                    break;
                case "appearance":
                    Assert.Equal(entry.GetProperty("defaultString").GetString(), inStore.GetAppearance().ToRawValue());
                    break;
                case "hasCompletedSetup":
                    Assert.Equal(entry.GetProperty("defaultBool").GetBoolean(), inStore.GetHasCompletedSetup());
                    break;
                case "hasDictatedOnce":
                    Assert.Equal(entry.GetProperty("defaultBool").GetBoolean(), inStore.GetHasDictatedOnce());
                    break;
                case "historyRetention":
                    Assert.Equal(entry.GetProperty("defaultString").GetString(), inStore.GetHistoryRetention().ToRawValue());
                    break;
                case "customPrompts":
                    Assert.Empty(inStore.GetCustomPrompts());
                    break;
                case "selectedModePresets":
                    Assert.Empty(inStore.GetSelectedModePresets());
                    break;
                case "dictionaryTerms":
                    string[] expectedTerms = entry.GetProperty("defaultStringArray").EnumerateArray().Select(e => e.GetString()!).ToArray();
                    Assert.Equal(expectedTerms, inStore.GetDictionaryTerms());
                    break;
                case "selectedCurrency":
                    Assert.Equal(UsageCurrency.Inr, inStore.GetSelectedCurrency());
                    break;
                case "usdToInrRate":
                    Assert.Equal(entry.GetProperty("defaultDouble").GetDouble(), inStore.GetUsdToInrRate());
                    break;
                case "lastExchangeRateFetchTime":
                    Assert.Equal(entry.GetProperty("defaultDouble").GetDouble(), inStore.GetLastExchangeRateFetchTime());
                    break;
                case "hasSeededStarterHistory":
                    Assert.Equal(entry.GetProperty("defaultBool").GetBoolean(), inStore.GetHasSeededStarterHistory());
                    break;
                default:
                    Assert.Fail($"Unexpected preference key '{name}' in models.json.");
                    break;
            }
        }
    }

    /// <summary>Verifies macOS "95.0 means unset" USD-to-INR rule and non-positive/non-finite fallbacks.</summary>
    [Theory]
    [InlineData(95.0, 86.50)]
    [InlineData(0.0, 86.50)]
    [InlineData(-12.5, 86.50)]
    [InlineData(88.25, 88.25)]
    public async Task UsdToInrRateFollowsMacOSUnsetAnd95Rule(double persisted, double expected)
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        await using JsonSettingsStore store = new(scope.Paths, scope.Time);
        store.SetUsdToInrRate(persisted);
        await store.FlushAsync(ct);

        await using JsonSettingsStore reloaded = new(scope.Paths, scope.Time);
        await reloaded.LoadAsync(ct);
        Assert.Equal(expected, reloaded.GetUsdToInrRate());
    }

    /// <summary>Verifies 300ms FakeTimeProvider debouncing, timer reset on rapid updates, FlushAsync, and Dispose flushing.</summary>
    [Fact]
    public async Task DebouncedSaveUses300MsFakeTimeProviderAndFlushesOnDispose()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        using (JsonSettingsStore store = new(scope.Paths, scope.Time))
        {
            await store.LoadAsync(ct);
            store.SetAutoPaste(false);

            scope.Time.Advance(TimeSpan.FromMilliseconds(200));
            await store.WaitForScheduledSaveAsync();
            Assert.False(File.Exists(scope.Paths.SettingsFilePath));

            // Mutate again at 200ms -> resets 300ms timer to 500ms.
            store.SetShowFloatingPill(false);
            scope.Time.Advance(TimeSpan.FromMilliseconds(299));
            await store.WaitForScheduledSaveAsync();
            Assert.False(File.Exists(scope.Paths.SettingsFilePath));

            scope.Time.Advance(TimeSpan.FromMilliseconds(1));
            await store.WaitForScheduledSaveAsync();
            Assert.True(File.Exists(scope.Paths.SettingsFilePath));

            // Synchronous Dispose flushes pending un-flushed changes immediately.
            store.SetAppearance(AppearancePreference.Light);
        }

        await using JsonSettingsStore verify = new(scope.Paths, scope.Time);
        await verify.LoadAsync(ct);
        Assert.False(verify.GetAutoPaste());
        Assert.False(verify.GetShowFloatingPill());
        Assert.Equal(AppearancePreference.Light, verify.GetAppearance());
    }

    /// <summary>Verifies 1,000 parallel settings writes followed by FlushAsync produce valid JSON with the final value per key.</summary>
    [Fact]
    public async Task ThousandParallelWritesThenFlushProducesValidFileWithLastValuePerKey()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        await using JsonSettingsStore store = new(scope.Paths, scope.Time);
        await store.LoadAsync(ct);
        store.SetString("preservedUnknown", "keep-me-हिन्दी-🚀");

        const int workerCount = 20;
        const int writesPerWorker = 50;
        Task[] workers = Enumerable.Range(0, workerCount).Select(w => Task.Run(() =>
        {
            for (int step = 0; step < writesPerWorker; step++)
            {
                store.SetString($"parallel.worker.{w}", $"val-{w}-{step}");
                if (w == 0 && step % 10 == 0)
                {
                    _ = store.TryGetString($"parallel.worker.{w}", out _);
                }
            }

            if (w == workerCount - 1)
            {
                store.SetAutoPaste(false);
            }
        }, ct)).ToArray();

        await Task.WhenAll(workers);
        await store.FlushAsync(ct);

        await using JsonSettingsStore reloaded = new(scope.Paths, scope.Time);
        await reloaded.LoadAsync(ct);
        Assert.False(reloaded.GetAutoPaste());
        Assert.True(reloaded.TryGetString("preservedUnknown", out string? unknown));
        Assert.Equal("keep-me-हिन्दी-🚀", unknown);
        for (int w = 0; w < workerCount; w++)
        {
            Assert.True(reloaded.TryGetString($"parallel.worker.{w}", out string? v));
            Assert.Equal($"val-{w}-{writesPerWorker - 1}", v);
        }
    }

    /// <summary>Verifies corrupt settings.json is quarantined once and falls back to defaults without losing unknown-safe recovery.</summary>
    [Fact]
    public async Task CorruptSettingsJsonQuarantinesOnceAndLoadsDefaults()
    {
        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 10, 20, 30, TimeSpan.Zero));
        CancellationToken ct = TestContext.Current.CancellationToken;

        await File.WriteAllTextAsync(scope.Paths.SettingsFilePath, "[1, 2, 3]", Encoding.UTF8, ct);

        await using JsonSettingsStore store = new(scope.Paths, scope.Time);
        await store.LoadAsync(ct);

        Assert.True(store.GetAutoPaste());
        Assert.Equal(OutputMode.SmartContextual, store.GetSelectedMode());
        Assert.True(File.Exists(scope.Paths.SettingsFilePath + ".corrupt-20261130102030"));
    }

    /// <summary>Verifies SettingsResolver edge cases: built-in preset, missing custom prompt fallback, and unknown preset IDs.</summary>
    [Fact]
    public void SettingsResolverHandlesAllPresetAndFallbackBranches()
    {
        Dictionary<string, string> empty = new();
        Assert.Equal("smart_auto", SettingsResolver.SelectedPresetId(OutputMode.SmartContextual, empty, PromptStructurePreset.StandardSpec));
        Assert.Equal("verbatim", SettingsResolver.SelectedPresetId(OutputMode.Direct, empty, PromptStructurePreset.StandardSpec));

        ModeStylePreset diplomatic = SettingsResolver.ActivePreset(
            OutputMode.Formal,
            new Dictionary<string, string> { ["formal"] = "diplomatic" },
            PromptStructurePreset.StandardSpec);
        Assert.Equal("diplomatic", diplomatic.Id);
        Assert.Equal(
            diplomatic.SystemInstruction,
            SettingsResolver.ResolvedInstruction(
                OutputMode.Formal,
                new Dictionary<string, string> { ["formal"] = "diplomatic" },
                PromptStructurePreset.StandardSpec,
                empty));

        ModeStylePreset fallback = SettingsResolver.ActivePreset(
            OutputMode.Polish,
            new Dictionary<string, string> { ["polish"] = "nonexistent" },
            PromptStructurePreset.StandardSpec);
        Assert.Equal("balanced", fallback.Id);

        // Unknown preset ID with non-empty custom prompt uses custom prompt; empty custom prompt falls back to mode default.
        string withCustom = SettingsResolver.ResolvedInstruction(
            OutputMode.Direct,
            new Dictionary<string, string> { ["direct"] = "unknown_preset" },
            PromptStructurePreset.StandardSpec,
            new Dictionary<string, string> { ["direct"] = "  Speak strictly verbatim  " });
        Assert.Equal("Speak strictly verbatim", withCustom);

        string withoutCustom = SettingsResolver.ResolvedInstruction(
            OutputMode.Direct,
            new Dictionary<string, string> { ["direct"] = "unknown_preset" },
            PromptStructurePreset.StandardSpec,
            new Dictionary<string, string> { ["direct"] = "   " });
        Assert.Equal(OutputMode.Direct.GetDefaultSystemInstruction(), withoutCustom);
    }

    /// <summary>Verifies pre-load edits, invalid JSON value types, guards, RemoveKey, DisposeAsync, and cancellation recovery.</summary>
    [Fact]
    public async Task PreLoadMergeTypeFallbacksRemoveKeyDisposeAsyncAndGuardsWorkCorrectly()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        string malformedValues = """
            {
              "svaram.selectedMode": "invalid_mode",
              "svaram.selectedHotkey": "right_option",
              "svaram.autoPaste": "not_a_bool",
              "svaram.usdToInrRate": "not_a_number",
              "svaram.dictionaryTerms": ["ok", 123],
              "svaram.customPrompts": {"formal": 99},
              "removeMe": "bye",
              "keepMe": "stillHere"
            }
            """;
        await File.WriteAllTextAsync(scope.Paths.SettingsFilePath, malformedValues, ct);

        await using (JsonSettingsStore store = new(scope.Paths, scope.Time, new RegionInfo("US")))
        {
            store.SetAutoPaste(false);
            store.RemoveKey("removeMe");
            await store.LoadAsync(ct);

            Assert.False(store.GetAutoPaste());
            Assert.False(store.ContainsKey("removeMe"));
            Assert.True(store.ContainsKey("keepMe"));
            Assert.Equal(OutputMode.SmartContextual, store.GetSelectedMode());
            Assert.Equal(HotkeyOption.CtrlWin, store.GetSelectedHotkey());
            Assert.Equal(86.50, store.GetUsdToInrRate());
            Assert.Equal(DictionaryStore.DefaultTerms, store.GetDictionaryTerms());
            Assert.Empty(store.GetCustomPrompts());

            Assert.Throws<ArgumentException>(() => store.SetSelectedModelId("  "));
            Assert.Throws<ArgumentOutOfRangeException>(() => store.SetDouble("bad", double.NaN));

            using CancellationTokenSource cts = new();
            await cts.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.FlushAsync(cts.Token));

            store.SetSelectedModelId("gemini-3.5-flash-lite");
        }

        // DisposeAsync flushed the pending changes; double Dispose/DisposeAsync is a no-op.
        await using JsonSettingsStore reloaded = new(scope.Paths, scope.Time, new RegionInfo("US"));
        await reloaded.LoadAsync(ct);
        Assert.Equal("gemini-3.5-flash-lite", reloaded.GetSelectedModelId());
        Assert.False(reloaded.GetAutoPaste());
        reloaded.Dispose();
        reloaded.Dispose();
        await reloaded.DisposeAsync();
    }

    /// <summary>Property test verifying SettingsResolver.ResolvedInstruction never throws and is deterministic.</summary>
    [Property(MaxTest = 1000)]
    public void SettingsResolverPropertyNeverThrowsAndIsStable(
        byte modeIndex,
        byte presetIndex,
        string? explicitPreset,
        string? customPrompt)
    {
        OutputMode mode = OutputModeExtensions.AllCases[modeIndex % OutputModeExtensions.AllCases.Count];
        PromptStructurePreset structurePreset = PromptStructurePresetExtensions.AllCases[presetIndex % PromptStructurePresetExtensions.AllCases.Count];

        Dictionary<string, string> modePresets = explicitPreset is null
            ? new Dictionary<string, string>()
            : new Dictionary<string, string> { [mode.ToRawValue()] = explicitPreset };
        Dictionary<string, string> customPrompts = customPrompt is null
            ? new Dictionary<string, string>()
            : new Dictionary<string, string> { [mode.ToRawValue()] = customPrompt };

        string first = SettingsResolver.ResolvedInstruction(mode, modePresets, structurePreset, customPrompts);
        string second = SettingsResolver.ResolvedInstruction(mode, modePresets, structurePreset, customPrompts);

        Assert.Equal(first, second);
        Assert.False(string.IsNullOrWhiteSpace(first));
    }

    /// <summary>Verifies out-of-order flush and load completions never overwrite newer in-memory mutations.</summary>
    [Fact]
    public async Task OutOfOrderFlushAndLoadNeverOverwriteNewerInMemoryEdits()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        // 1. Out-of-order flush: v1 pauses before write, v2 mutates concurrently, final file must hold v2.
        TaskCompletionSource enteredWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int writeCount = 0;
        TestFileSystemHooks writeHooks = new(
            beforeWrite: async _ =>
            {
                if (Interlocked.Increment(ref writeCount) == 1)
                {
                    enteredWrite.TrySetResult();
                    await releaseWrite.Task;
                }
            });

        await using (JsonSettingsStore store = new(scope.Paths, scope.Time, defaultRegion: null, writeHooks))
        {
            store.SetAutoPaste(false);
            store.SetSelectedMode(OutputMode.Polish);
            Task firstFlush = store.FlushAsync(ct);
            await enteredWrite.Task;

            store.SetAutoPaste(true);
            store.SetSelectedMode(OutputMode.Formal);
            Task secondFlush = store.FlushAsync(ct);
            releaseWrite.TrySetResult();

            await Task.WhenAll(firstFlush, secondFlush);
        }

        await using (JsonSettingsStore verifyFlush = new(scope.Paths, scope.Time))
        {
            await verifyFlush.LoadAsync(ct);
            Assert.True(verifyFlush.GetAutoPaste());
            Assert.Equal(OutputMode.Formal, verifyFlush.GetSelectedMode());
        }

        // 2. Out-of-order load: stale disk read pauses while in-memory mutation happens; in-memory value wins.
        await File.WriteAllTextAsync(
            scope.Paths.SettingsFilePath,
            """{"svaram.selectedMode":"direct","diskOnly":"preserved"}""",
            Encoding.UTF8,
            ct);

        TaskCompletionSource enteredRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TestFileSystemHooks readHooks = new(
            afterRead: async _ =>
            {
                enteredRead.TrySetResult();
                await releaseRead.Task;
            });

        await using (JsonSettingsStore store = new(scope.Paths, scope.Time, defaultRegion: null, readHooks))
        {
            Task loadTask = store.LoadAsync(ct);
            await enteredRead.Task;

            store.SetSelectedMode(OutputMode.LongForm);
            releaseRead.TrySetResult();
            await loadTask;

            Assert.Equal(OutputMode.LongForm, store.GetSelectedMode());
            Assert.True(store.TryGetString("diskOnly", out string? preserved));
            Assert.Equal("preserved", preserved);
        }
    }

    /// <summary>Verifies FakeTimeProvider timeout cancellation while waiting on an in-progress flush.</summary>
    [Fact]
    public async Task MidOperationTimeoutWithFakeTimeProviderCancelsWaitingFlushCleanly()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        TaskCompletionSource enteredWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TestFileSystemHooks hooks = new(
            beforeWrite: async _ =>
            {
                enteredWrite.TrySetResult();
                await releaseWrite.Task;
            });

        await using JsonSettingsStore store = new(scope.Paths, scope.Time, defaultRegion: null, hooks);
        store.SetAutoPaste(false);
        Task holdingFlush = store.FlushAsync(ct);
        await enteredWrite.Task;

        using CancellationTokenSource timeoutCts = new(TimeSpan.FromMilliseconds(50), scope.Time);
        Task waitingFlush = store.FlushAsync(timeoutCts.Token);
        scope.Time.Advance(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waitingFlush);
        releaseWrite.TrySetResult();
        await holdingFlush;
    }

    /// <summary>Verifies internal constructor rejects null IFileSystemHooks and NoOpFileSystemHooks completes immediately.</summary>
    [Fact]
    public async Task InternalHooksConstructorValidatesNullAndNoOpHooksCompleteSynchronously()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        Assert.Throws<ArgumentNullException>(() => new JsonSettingsStore(scope.Paths, scope.Time, defaultRegion: null, fileSystemHooks: null!));
        Assert.True(NoOpFileSystemHooks.Instance.OnAfterDiskReadAsync(ct).IsCompletedSuccessfully);
        Assert.True(NoOpFileSystemHooks.Instance.OnBeforeAtomicWriteAsync(ct).IsCompletedSuccessfully);
        await NoOpFileSystemHooks.Instance.OnAfterDiskReadAsync(ct);
        await NoOpFileSystemHooks.Instance.OnBeforeAtomicWriteAsync(ct);
    }

    /// <summary>Verifies direct MigrateLegacyKeysIfNeeded, PurgeDeprecatedKeys, missing RemoveKey, empty FlushAsync, and concurrent DisposeAsync.</summary>
    [Fact]
    public async Task DirectMigrationPurgeMissingRemoveAndConcurrentDisposeAsyncWorkCorrectly()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        JsonSettingsStore store = new(scope.Paths, scope.Time);
        // Clean FlushAsync writes nothing.
        await store.FlushAsync(ct);
        Assert.False(File.Exists(scope.Paths.SettingsFilePath));
        Assert.False(store.RemoveKey("missing.key"));

        // Direct migration and deprecated purge on in-memory values.
        store.SetString("svara.selectedMode", "formal");
        store.SetString("svara.apiKey", "secret");
        store.MigrateLegacyKeysIfNeeded();
        store.PurgeDeprecatedKeys();
        store.MigrateLegacyKeysIfNeeded();
        store.PurgeDeprecatedKeys();

        Assert.Equal(OutputMode.Formal, store.GetSelectedMode());
        Assert.False(store.ContainsKey("svara.selectedMode"));
        Assert.False(store.ContainsKey("svara.apiKey"));

        // Concurrent DisposeAsync calls share the same flush without error.
        await Task.WhenAll(store.DisposeAsync().AsTask(), store.DisposeAsync().AsTask());
        Assert.True(File.Exists(scope.Paths.SettingsFilePath));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => store.FlushAsync(ct));
    }

    /// <summary>Verifies Hindi, Telugu, emoji, and combining marks round-trip through every JsonSettingsStore collection and scalar.</summary>
    [Fact]
    public async Task UnicodeHindiTeluguEmojiCombiningMarksRoundTripThroughSettingsStore()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        const string unicodeA = "नमस्ते తెలుగు 🚀👩‍🔬🇮🇳";
        const string unicodeB = "e\u0301 a\u0300\u0323 తెలుగు हिन्दी";

        await using (JsonSettingsStore store = new(scope.Paths, scope.Time))
        {
            store.SetCustomPrompts(new Dictionary<string, string> { ["formal"] = unicodeA, ["polish"] = unicodeB });
            store.SetSelectedModePresets(new Dictionary<string, string> { ["formal"] = "custom_template" });
            store.SetDictionaryTerms([unicodeA, unicodeB]);
            store.SetString("custom.unicode", unicodeA + " " + unicodeB);
            await store.FlushAsync(ct);
        }

        await using (JsonSettingsStore reloaded = new(scope.Paths, scope.Time))
        {
            await reloaded.LoadAsync(ct);
            Assert.Equal(unicodeA, reloaded.GetCustomPrompts()["formal"]);
            Assert.Equal(unicodeB, reloaded.GetCustomPrompts()["polish"]);
            Assert.Equal([unicodeA, unicodeB], reloaded.GetDictionaryTerms());
            Assert.True(reloaded.TryGetString("custom.unicode", out string? scalar));
            Assert.Equal(unicodeA + " " + unicodeB, scalar);
        }
    }

    private sealed class TestFileSystemHooks(
        Func<CancellationToken, Task>? afterRead = null,
        Func<CancellationToken, Task>? beforeWrite = null) : IFileSystemHooks
    {
        public Task OnAfterDiskReadAsync(CancellationToken cancellationToken) =>
            afterRead is not null ? afterRead(cancellationToken) : Task.CompletedTask;

        public Task OnBeforeAtomicWriteAsync(CancellationToken cancellationToken) =>
            beforeWrite is not null ? beforeWrite(cancellationToken) : Task.CompletedTask;
    }
}
