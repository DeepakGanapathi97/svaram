import Foundation

/// Canonical `UserDefaults` keys (`svaram.*`) and one-time migration from legacy `svara.*` keys.
public enum PreferencesKeys {
    public static let selectedModelId = "svaram.selectedModelId"
    public static let selectedMode = "svaram.selectedMode"
    public static let promptStructurePreset = "svaram.promptStructurePreset"
    public static let selectedHotkey = "svaram.selectedHotkey"
    public static let customHotkey = "svaram.customHotkey"
    public static let autoPaste = "svaram.autoPaste"
    public static let restoreClipboard = "svaram.restoreClipboard"
    public static let showFloatingPill = "svaram.showFloatingPill"
    public static let showDailyStatistics = "svaram.showDailyStatistics"
    public static let appearance = "svaram.appearance"
    public static let hasCompletedSetup = "svaram.hasCompletedSetup"
    public static let hasDictatedOnce = "svaram.hasDictatedOnce"
    public static let historyRetention = "svaram.historyRetention"
    public static let customPrompts = "svaram.customPrompts"
    public static let selectedModePresets = "svaram.selectedModePresets"
    public static let dictionaryTerms = "svaram.dictionaryTerms"
    public static let selectedCurrency = "svaram.selectedCurrency"
    public static let usdToInrRate = "svaram.usdToInrRate"
    public static let lastExchangeRateFetchTime = "svaram.lastExchangeRateFetchTime"
    public static let hasSeededStarterHistory = "svaram.hasSeededStarterHistory"
    public static let transcriptionSource = "svaram.transcriptionSource"
    public static let formatterSource = "svaram.formatterSource"
    public static let appleSpeechLocale = "svaram.appleSpeechLocale"
    public static let selectedLocalAsrModelId = "svaram.selectedLocalAsrModelId"
    public static let selectedLocalLlmModelId = "svaram.selectedLocalLlmModelId"
    public static let engineUnloadTimeout = "svaram.engineUnloadTimeout"
    public static let showAllCatalogModels = "svaram.showAllCatalogModels"
    public static let ollamaBaseURL = "svaram.ollamaBaseURL"
    public static let ollamaModelName = "svaram.ollamaModelName"

    private static let legacyMigrations: [(legacy: String, canonical: String)] = [
        ("svara.selectedModelId", selectedModelId),
        ("svara.selectedMode", selectedMode),
        ("svara.promptStructurePreset", promptStructurePreset),
        ("svara.selectedHotkey", selectedHotkey),
        ("svara.autoPaste", autoPaste),
        ("svara.restoreClipboard", restoreClipboard),
        ("svara.showFloatingPill", showFloatingPill),
        ("svara.showDailyStatistics", showDailyStatistics),
        ("svara.historyRetention", historyRetention),
        ("svara.customPrompts", customPrompts),
        ("svara.selectedModePresets", selectedModePresets),
        ("svara.dictionaryTerms", dictionaryTerms),
        ("svara.selectedCurrency", selectedCurrency),
        ("svara.usdToInrRate", usdToInrRate),
        ("svara.lastExchangeRateFetchTime", lastExchangeRateFetchTime),
        ("svara.hasSeededStarterHistory", hasSeededStarterHistory)
    ]

    public static func migrateLegacyKeysIfNeeded(in defaults: UserDefaults) {
        for (legacy, canonical) in legacyMigrations {
            if defaults.object(forKey: canonical) == nil, let legacyValue = defaults.object(forKey: legacy) {
                defaults.set(legacyValue, forKey: canonical)
            }
            defaults.removeObject(forKey: legacy)
        }
    }
}
