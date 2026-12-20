using System.Text.Json;
using Svaram.Models;

namespace Svaram.Stores;

/// <summary>Replaces macOS UserDefaults with typed and raw key-value settings persistence.</summary>
public interface ISettingsStore : IDisposable, IAsyncDisposable
{
    /// <summary>Loads persisted settings from disk and applies legacy migration and deprecated-key cleanup.</summary>
    Task LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>Immediately writes any pending changes to disk atomically.</summary>
    Task FlushAsync(CancellationToken cancellationToken = default);

    /// <summary>Migrates legacy "svara.*" keys to canonical "svaram.*" keys without overwriting existing canonical values.</summary>
    void MigrateLegacyKeysIfNeeded();

    /// <summary>Removes deprecated settings keys from storage.</summary>
    void PurgeDeprecatedKeys();

    /// <summary>Gets the selected model identifier or the transcription model default.</summary>
    string GetSelectedModelId();

    /// <summary>Sets the selected model identifier.</summary>
    void SetSelectedModelId(string value);

    /// <summary>Gets the selected output mode or Smart Contextual by default.</summary>
    OutputMode GetSelectedMode();

    /// <summary>Sets the selected output mode.</summary>
    void SetSelectedMode(OutputMode value);

    /// <summary>Gets the structured prompt preset or Standard Spec by default.</summary>
    PromptStructurePreset GetPromptStructurePreset();

    /// <summary>Sets the structured prompt preset.</summary>
    void SetPromptStructurePreset(PromptStructurePreset value);

    /// <summary>Gets the active hotkey option or Ctrl + Win by default on Windows.</summary>
    HotkeyOption GetSelectedHotkey();

    /// <summary>Sets the active hotkey option.</summary>
    void SetSelectedHotkey(HotkeyOption value);

    /// <summary>Gets the optional custom hotkey binding recorded by the user, or <c>null</c> when using a preset.</summary>
    CustomHotkeyBinding? GetCustomHotkey();

    /// <summary>Sets or clears (<c>null</c>) the user-recorded custom hotkey binding.</summary>
    void SetCustomHotkey(CustomHotkeyBinding? value);

    /// <summary>Gets whether auto-paste is enabled (defaults to true).</summary>
    bool GetAutoPaste();

    /// <summary>Sets whether auto-paste is enabled.</summary>
    void SetAutoPaste(bool value);

    /// <summary>Gets whether previous clipboard contents are restored after paste (defaults to false).</summary>
    bool GetRestoreClipboard();

    /// <summary>Sets whether previous clipboard contents are restored after paste.</summary>
    void SetRestoreClipboard(bool value);

    /// <summary>Gets whether the floating pill is enabled (defaults to true).</summary>
    bool GetShowFloatingPill();

    /// <summary>Sets whether the floating pill is enabled.</summary>
    void SetShowFloatingPill(bool value);

    /// <summary>Gets whether daily usage statistics appear in the hub header (defaults to true).</summary>
    bool GetShowDailyStatistics();

    /// <summary>Sets whether daily usage statistics appear in the hub header.</summary>
    void SetShowDailyStatistics(bool value);

    /// <summary>Gets the hub appearance preference or System by default.</summary>
    AppearancePreference GetAppearance();

    /// <summary>Sets the hub appearance preference.</summary>
    void SetAppearance(AppearancePreference value);

    /// <summary>Gets whether initial onboarding setup has completed (defaults to false).</summary>
    bool GetHasCompletedSetup();

    /// <summary>Sets whether initial onboarding setup has completed.</summary>
    void SetHasCompletedSetup(bool value);

    /// <summary>Gets whether the user has completed at least one dictation (defaults to false).</summary>
    bool GetHasDictatedOnce();

    /// <summary>Sets whether the user has completed at least one dictation.</summary>
    void SetHasDictatedOnce(bool value);

    /// <summary>Gets the history retention window or 7 days by default.</summary>
    HistoryRetentionOption GetHistoryRetention();

    /// <summary>Sets the history retention window.</summary>
    void SetHistoryRetention(HistoryRetentionOption value);

    /// <summary>Gets custom system instructions keyed by output mode raw value.</summary>
    IReadOnlyDictionary<string, string> GetCustomPrompts();

    /// <summary>Sets custom system instructions keyed by output mode raw value.</summary>
    void SetCustomPrompts(IReadOnlyDictionary<string, string> value);

    /// <summary>Gets selected preset identifiers keyed by output mode raw value.</summary>
    IReadOnlyDictionary<string, string> GetSelectedModePresets();

    /// <summary>Sets selected preset identifiers keyed by output mode raw value.</summary>
    void SetSelectedModePresets(IReadOnlyDictionary<string, string> value);

    /// <summary>Gets the custom dictionary terms or the built-in default terms when absent or empty.</summary>
    IReadOnlyList<string> GetDictionaryTerms();

    /// <summary>Sets the persisted dictionary terms list.</summary>
    void SetDictionaryTerms(IReadOnlyList<string> value);

    /// <summary>Gets the selected display currency or the region default.</summary>
    UsageCurrency GetSelectedCurrency();

    /// <summary>Sets the selected display currency.</summary>
    void SetSelectedCurrency(UsageCurrency value);

    /// <summary>Gets the USD-to-INR conversion rate, falling back to 86.50 when unset, non-positive, or 95.0.</summary>
    double GetUsdToInrRate();

    /// <summary>Sets the cached USD-to-INR conversion rate.</summary>
    void SetUsdToInrRate(double value);

    /// <summary>Gets the Unix epoch seconds timestamp of the last FX refresh, or 0.0 when unset.</summary>
    double GetLastExchangeRateFetchTime();

    /// <summary>Sets the Unix epoch seconds timestamp of the last FX refresh.</summary>
    void SetLastExchangeRateFetchTime(double value);

    /// <summary>Gets whether starter showcase history has already been seeded (defaults to false).</summary>
    bool GetHasSeededStarterHistory();

    /// <summary>Sets whether starter showcase history has already been seeded.</summary>
    void SetHasSeededStarterHistory(bool value);

    /// <summary>Tries to read the explicitly saved transcription source, returning <see langword="false"/> if unset.</summary>
    bool TryGetTranscriptionSource(out TranscriptionSource value);

    /// <summary>Persists the selected transcription source.</summary>
    void SetTranscriptionSource(TranscriptionSource value);

    /// <summary>Tries to read the explicitly saved formatter source, returning <see langword="false"/> if unset.</summary>
    bool TryGetFormatterSource(out FormatterSource value);

    /// <summary>Persists the selected formatter source.</summary>
    void SetFormatterSource(FormatterSource value);

    /// <summary>Gets the selected local open-source speech model identifier.</summary>
    string GetSelectedLocalAsrModelId();

    /// <summary>Sets the selected local open-source speech model identifier.</summary>
    void SetSelectedLocalAsrModelId(string value);

    /// <summary>Gets the selected local open-source formatter model identifier.</summary>
    string GetSelectedLocalLlmModelId();

    /// <summary>Sets the selected local open-source formatter model identifier.</summary>
    void SetSelectedLocalLlmModelId(string value);

    /// <summary>Gets the idle timeout controlling when open-source engine weights unload from memory.</summary>
    EngineUnloadTimeout GetEngineUnloadTimeout();

    /// <summary>Sets the open-source engine memory unload timeout.</summary>
    void SetEngineUnloadTimeout(EngineUnloadTimeout value);

    /// <summary>Gets whether the extended open-source model catalog is shown.</summary>
    bool GetShowAllCatalogModels();

    /// <summary>Sets whether the extended open-source model catalog is shown.</summary>
    void SetShowAllCatalogModels(bool value);

    /// <summary>Gets the configured loopback Ollama base URL.</summary>
    string GetOllamaBaseUrl();

    /// <summary>Sets the loopback Ollama base URL.</summary>
    void SetOllamaBaseUrl(string value);

    /// <summary>Gets the selected Ollama model name.</summary>
    string GetOllamaModelName();

    /// <summary>Sets the selected Ollama model name.</summary>
    void SetOllamaModelName(string value);

    /// <summary>Returns whether a setting key exists in the store.</summary>
    bool ContainsKey(string key);

    /// <summary>Tries to read a raw JSON value for the given key.</summary>
    bool TryGetRawValue(string key, out JsonElement value);

    /// <summary>Tries to read a string value for the given key.</summary>
    bool TryGetString(string key, out string? value);

    /// <summary>Tries to read a boolean value for the given key.</summary>
    bool TryGetBoolean(string key, out bool value);

    /// <summary>Tries to read a finite numeric value for the given key.</summary>
    bool TryGetDouble(string key, out double value);

    /// <summary>Tries to read a string array for the given key.</summary>
    bool TryGetStringArray(string key, out IReadOnlyList<string>? value);

    /// <summary>Tries to read a string-to-string map for the given key.</summary>
    bool TryGetStringMap(string key, out IReadOnlyDictionary<string, string>? value);

    /// <summary>Sets a raw JSON value for the given key.</summary>
    void SetRawValue(string key, JsonElement value);

    /// <summary>Sets a string value for the given key.</summary>
    void SetString(string key, string value);

    /// <summary>Sets a boolean value for the given key.</summary>
    void SetBoolean(string key, bool value);

    /// <summary>Sets a finite numeric value for the given key.</summary>
    void SetDouble(string key, double value);

    /// <summary>Sets a string array value for the given key.</summary>
    void SetStringArray(string key, IReadOnlyList<string> value);

    /// <summary>Sets a string-to-string map value for the given key.</summary>
    void SetStringMap(string key, IReadOnlyDictionary<string, string> value);

    /// <summary>Removes a setting key if present.</summary>
    bool RemoveKey(string key);
}
