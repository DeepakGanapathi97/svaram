using System.Collections.Frozen;

namespace Svaram.Models;

/// <summary>Defines canonical settings keys (`svaram.*`) and one-time legacy `svara.*` migrations.</summary>
public static class PreferencesKeys
{
    /// <summary>Key for the selected Gemini model identifier.</summary>
    // macOS: PreferencesKeys.selectedModelId
    public const string SelectedModelId = "svaram.selectedModelId";

    /// <summary>Key for the active output mode raw value.</summary>
    // macOS: PreferencesKeys.selectedMode
    public const string SelectedMode = "svaram.selectedMode";

    /// <summary>Key for the structured prompt preset raw value.</summary>
    // macOS: PreferencesKeys.promptStructurePreset
    public const string PromptStructurePreset = "svaram.promptStructurePreset";

    /// <summary>Key for the selected hotkey option raw value.</summary>
    // macOS: PreferencesKeys.selectedHotkey
    public const string SelectedHotkey = "svaram.selectedHotkey";

    /// <summary>Key for an optional user-recorded custom hotkey binding.</summary>
    // macOS: PreferencesKeys.customHotkey
    public const string CustomHotkey = "svaram.customHotkey";

    /// <summary>Key for whether dictated text pastes automatically into the active app.</summary>
    // macOS: PreferencesKeys.autoPaste
    public const string AutoPaste = "svaram.autoPaste";

    /// <summary>Key for whether the previous clipboard contents restore after pasting.</summary>
    // macOS: PreferencesKeys.restoreClipboard
    public const string RestoreClipboard = "svaram.restoreClipboard";

    /// <summary>Key for floating pill visibility.</summary>
    // macOS: PreferencesKeys.showFloatingPill
    public const string ShowFloatingPill = "svaram.showFloatingPill";

    /// <summary>Key for showing daily usage statistics in the hub.</summary>
    // macOS: PreferencesKeys.showDailyStatistics
    public const string ShowDailyStatistics = "svaram.showDailyStatistics";

    /// <summary>Key for hub theme appearance preference.</summary>
    // macOS: PreferencesKeys.appearance
    public const string Appearance = "svaram.appearance";

    /// <summary>Key tracking whether onboarding setup has been completed.</summary>
    // macOS: PreferencesKeys.hasCompletedSetup
    public const string HasCompletedSetup = "svaram.hasCompletedSetup";

    /// <summary>Key tracking whether the user has completed at least one dictation.</summary>
    // macOS: PreferencesKeys.hasDictatedOnce
    public const string HasDictatedOnce = "svaram.hasDictatedOnce";

    /// <summary>Key for automatic history expiration window.</summary>
    // macOS: PreferencesKeys.historyRetention
    public const string HistoryRetention = "svaram.historyRetention";

    /// <summary>Key for user-customized mode prompt instructions map.</summary>
    // macOS: PreferencesKeys.customPrompts
    public const string CustomPrompts = "svaram.customPrompts";

    /// <summary>Key for per-mode selected preset identifiers map.</summary>
    // macOS: PreferencesKeys.selectedModePresets
    public const string SelectedModePresets = "svaram.selectedModePresets";

    /// <summary>Key for custom vocabulary dictionary terms list.</summary>
    // macOS: PreferencesKeys.dictionaryTerms
    public const string DictionaryTerms = "svaram.dictionaryTerms";

    /// <summary>Key for the preferred display currency code.</summary>
    // macOS: PreferencesKeys.selectedCurrency
    public const string SelectedCurrency = "svaram.selectedCurrency";

    /// <summary>Key for the cached USD-to-INR conversion rate.</summary>
    // macOS: PreferencesKeys.usdToInrRate
    public const string UsdToInrRate = "svaram.usdToInrRate";

    /// <summary>Key for the Unix epoch seconds timestamp of the last FX fetch.</summary>
    // macOS: PreferencesKeys.lastExchangeRateFetchTime
    public const string LastExchangeRateFetchTime = "svaram.lastExchangeRateFetchTime";

    /// <summary>Key tracking whether starter showcase history has been seeded.</summary>
    // macOS: PreferencesKeys.hasSeededStarterHistory
    public const string HasSeededStarterHistory = "svaram.hasSeededStarterHistory";

    /// <summary>Key for the active speech transcription source.</summary>
    // macOS: PreferencesKeys.transcriptionSource
    public const string TranscriptionSource = "svaram.transcriptionSource";

    /// <summary>Key for the active non-direct text formatting engine.</summary>
    // macOS: PreferencesKeys.formatterSource
    public const string FormatterSource = "svaram.formatterSource";

    /// <summary>Key for the selected open-source GGUF speech model identifier.</summary>
    // macOS: PreferencesKeys.selectedLocalAsrModelId
    public const string SelectedLocalAsrModelId = "svaram.selectedLocalAsrModelId";

    /// <summary>Key for the selected open-source GGUF formatter model identifier.</summary>
    // macOS: PreferencesKeys.selectedLocalLlmModelId
    public const string SelectedLocalLlmModelId = "svaram.selectedLocalLlmModelId";

    /// <summary>Key for when the isolated local inference engine unloads weights from memory.</summary>
    // macOS: PreferencesKeys.engineUnloadTimeout
    public const string EngineUnloadTimeout = "svaram.engineUnloadTimeout";

    /// <summary>Key for whether the extended open-source model catalog is displayed.</summary>
    // macOS: PreferencesKeys.showAllCatalogModels
    public const string ShowAllCatalogModels = "svaram.showAllCatalogModels";

    /// <summary>Key for the configured local Ollama server URL.</summary>
    // macOS: PreferencesKeys.ollamaBaseURL
    public const string OllamaBaseURL = "svaram.ollamaBaseURL";

    /// <summary>Key for the selected local Ollama model name.</summary>
    // macOS: PreferencesKeys.ollamaModelName
    public const string OllamaModelName = "svaram.ollamaModelName";

    /// <summary>Gets a lookup of preference logical names to their canonical `svaram.*` keys.</summary>
    public static IReadOnlyDictionary<string, string> AllCanonicalKeys { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["selectedModelId"] = SelectedModelId,
            ["selectedMode"] = SelectedMode,
            ["promptStructurePreset"] = PromptStructurePreset,
            ["selectedHotkey"] = SelectedHotkey,
            ["autoPaste"] = AutoPaste,
            ["restoreClipboard"] = RestoreClipboard,
            ["showFloatingPill"] = ShowFloatingPill,
            ["showDailyStatistics"] = ShowDailyStatistics,
            ["appearance"] = Appearance,
            ["hasCompletedSetup"] = HasCompletedSetup,
            ["hasDictatedOnce"] = HasDictatedOnce,
            ["historyRetention"] = HistoryRetention,
            ["customPrompts"] = CustomPrompts,
            ["selectedModePresets"] = SelectedModePresets,
            ["dictionaryTerms"] = DictionaryTerms,
            ["selectedCurrency"] = SelectedCurrency,
            ["usdToInrRate"] = UsdToInrRate,
            ["lastExchangeRateFetchTime"] = LastExchangeRateFetchTime,
            ["hasSeededStarterHistory"] = HasSeededStarterHistory,
        }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Gets the ordered legacy `svara.*` to canonical `svaram.*` key migration pairs.</summary>
    // macOS: PreferencesKeys.legacyMigrations
    public static IReadOnlyList<(string LegacyKey, string CanonicalKey)> LegacyMigrations { get; } =
    [
        ("svara.selectedModelId", SelectedModelId),
        ("svara.selectedMode", SelectedMode),
        ("svara.promptStructurePreset", PromptStructurePreset),
        ("svara.selectedHotkey", SelectedHotkey),
        ("svara.autoPaste", AutoPaste),
        ("svara.restoreClipboard", RestoreClipboard),
        ("svara.showFloatingPill", ShowFloatingPill),
        ("svara.showDailyStatistics", ShowDailyStatistics),
        ("svara.historyRetention", HistoryRetention),
        ("svara.customPrompts", CustomPrompts),
        ("svara.selectedModePresets", SelectedModePresets),
        ("svara.dictionaryTerms", DictionaryTerms),
        ("svara.selectedCurrency", SelectedCurrency),
        ("svara.usdToInrRate", UsdToInrRate),
        ("svara.lastExchangeRateFetchTime", LastExchangeRateFetchTime),
        ("svara.hasSeededStarterHistory", HasSeededStarterHistory),
    ];
}
