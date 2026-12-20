using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using Svaram.Models;

namespace Svaram.Stores;

/// <summary>Thread-safe JSON-backed settings store with 300ms TimeProvider debouncing and macOS-parity defaults.</summary>
public sealed class JsonSettingsStore : ISettingsStore
{
    /// <summary>Debounce interval before coalesced preference writes flush to disk.</summary>
    // Windows: Coalesce rapid setting writes in a background timer before atomic JSON persistence.
    public static readonly TimeSpan SaveDebounceDelay = TimeSpan.FromMilliseconds(300);

    private delegate bool TryParseEnum<TEnum>(string? raw, out TEnum parsed) where TEnum : struct;

    private const double LegacyUnsetUsdToInrRate = 95.0; // macOS: AppState.init treats 95.0 as unset

    private static readonly IReadOnlyDictionary<string, string> EmptyMap =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.Ordinal));

    // macOS: SettingsStore.purgeDeprecatedKeys
    private static readonly string[] DeprecatedKeys =
    [
        "svara.apiKey", "svaram.apiKey", "geminiflow.apiKey",
        "svara.skipPolishing", "svara.enableDynamicPersona", "svara.includeCursorContext",
        "svara.customModelId", "svara.useCustomModelId", "svara.isSmartContextualPolishingEnabled",
    ];

    private readonly IStoragePaths _paths;
    private readonly IFileSystemHooks _fileSystemHooks;
    private readonly TimeProvider _timeProvider;
    private readonly RegionInfo? _defaultRegion;
    private readonly Lock _stateLock = new();
    private readonly IoGate _ioGate = new();
    private readonly ITimer _debounceTimer;
    private readonly Dictionary<string, JsonElement> _values = new(StringComparer.Ordinal);
    private readonly HashSet<string> _modifiedKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> _removedKeys = new(StringComparer.Ordinal);
    private long _currentVersion;
    private long _persistedVersion;
    private bool _backgroundFlushActive;
    private bool _diskIoActive;
    private bool _disposing;
    private bool _disposed;
    private Task? _scheduledSaveTask;
    private Task? _disposeTask;

    /// <summary>Initializes a JSON settings store backed by the given paths and clock.</summary>
    public JsonSettingsStore(
        IStoragePaths paths,
        TimeProvider? timeProvider = null,
        RegionInfo? defaultRegion = null)
        : this(paths, timeProvider, defaultRegion, NoOpFileSystemHooks.Instance)
    {
    }

    internal JsonSettingsStore(
        IStoragePaths paths,
        TimeProvider? timeProvider,
        RegionInfo? defaultRegion,
        IFileSystemHooks fileSystemHooks)
    {
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _fileSystemHooks = fileSystemHooks ?? throw new ArgumentNullException(nameof(fileSystemHooks));
        _timeProvider = timeProvider ?? TimeProvider.System;
        _defaultRegion = defaultRegion;
        _debounceTimer = _timeProvider.CreateTimer(
            static state => ((JsonSettingsStore)state!).OnDebounceTimerElapsed(),
            this,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
    }

    /// <inheritdoc />
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposedOrDisposing();

        await _ioGate.EnterAsync(this, cancellationToken).ConfigureAwait(false);
        try
        {
            lock (_stateLock)
            {
                if (_disposed)
                {
                    return;
                }

                _diskIoActive = true;
            }

            (Dictionary<string, JsonElement>? loaded, _, _) = await AtomicFile.ReadJsonAsync(
                _paths.SettingsFilePath,
                StoresJsonContext.Default.DictionaryStringJsonElement,
                _timeProvider,
                cancellationToken).ConfigureAwait(false);

            await _fileSystemHooks.OnAfterDiskReadAsync(cancellationToken).ConfigureAwait(false);

            lock (_stateLock)
            {
                _diskIoActive = false;
                if (loaded is not null)
                {
                    MergeLoadedValuesLocked(loaded);
                }

                if (MigrateLegacyKeysLocked() | PurgeDeprecatedKeysLocked())
                {
                    MarkDirtyLocked();
                }
            }
        }
        finally
        {
            lock (_stateLock)
            {
                _diskIoActive = false;
            }

            _ioGate.Exit();
        }
    }

    /// <inheritdoc />
    public Task FlushAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposedOrDisposing();
        return FlushCoreAsync(cancellationToken);
    }

    /// <inheritdoc />
    public void MigrateLegacyKeysIfNeeded()
    {
        lock (_stateLock)
        {
            if (MigrateLegacyKeysLocked())
            {
                MarkDirtyLocked();
            }
        }
    }

    /// <inheritdoc />
    public void PurgeDeprecatedKeys()
    {
        lock (_stateLock)
        {
            if (PurgeDeprecatedKeysLocked())
            {
                MarkDirtyLocked();
            }
        }
    }

    /// <inheritdoc />
    public string GetSelectedModelId() =>
        TryGetString(PreferencesKeys.SelectedModelId, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : GeminiModelInfo.TranscriptionModelId;

    /// <inheritdoc />
    public void SetSelectedModelId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        SetString(PreferencesKeys.SelectedModelId, value);
    }

    /// <inheritdoc />
    public OutputMode GetSelectedMode() =>
        GetEnum(PreferencesKeys.SelectedMode, OutputMode.SmartContextual, OutputModeExtensions.TryParseRawValue);

    /// <inheritdoc />
    public void SetSelectedMode(OutputMode value) =>
        SetString(PreferencesKeys.SelectedMode, value.ToRawValue());

    /// <inheritdoc />
    public PromptStructurePreset GetPromptStructurePreset() =>
        GetEnum(PreferencesKeys.PromptStructurePreset, PromptStructurePreset.StandardSpec, PromptStructurePresetExtensions.TryParseRawValue);

    /// <inheritdoc />
    public void SetPromptStructurePreset(PromptStructurePreset value) =>
        SetString(PreferencesKeys.PromptStructurePreset, value.ToRawValue());

    /// <inheritdoc />
    public HotkeyOption GetSelectedHotkey() =>
        GetEnum(PreferencesKeys.SelectedHotkey, HotkeyOptionExtensions.Default, HotkeyOptionExtensions.TryParseRawValue);

    /// <inheritdoc />
    public void SetSelectedHotkey(HotkeyOption value) =>
        SetString(PreferencesKeys.SelectedHotkey, value.ToRawValue());

    /// <inheritdoc />
    public CustomHotkeyBinding? GetCustomHotkey()
    {
        if (!TryGetRawValue(PreferencesKeys.CustomHotkey, out JsonElement element))
        {
            return null;
        }

        try
        {
            if (element.ValueKind == JsonValueKind.String)
            {
                string? raw = element.GetString();
                return string.IsNullOrWhiteSpace(raw)
                    ? null
                    : JsonSerializer.Deserialize(raw, SvaramJsonContext.Default.CustomHotkeyBinding);
            }

            if (element.ValueKind == JsonValueKind.Object)
            {
                return JsonSerializer.Deserialize(element.GetRawText(), SvaramJsonContext.Default.CustomHotkeyBinding);
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }

    /// <inheritdoc />
    public void SetCustomHotkey(CustomHotkeyBinding? value)
    {
        if (value is null)
        {
            RemoveKey(PreferencesKeys.CustomHotkey);
            return;
        }

        SetRawValue(
            PreferencesKeys.CustomHotkey,
            JsonSerializer.SerializeToElement(value, SvaramJsonContext.Default.CustomHotkeyBinding));
    }

    /// <inheritdoc />
    public bool GetAutoPaste() => GetBool(PreferencesKeys.AutoPaste, defaultValue: true);

    /// <inheritdoc />
    public void SetAutoPaste(bool value) => SetBoolean(PreferencesKeys.AutoPaste, value);

    /// <inheritdoc />
    public bool GetRestoreClipboard() => GetBool(PreferencesKeys.RestoreClipboard, defaultValue: false);

    /// <inheritdoc />
    public void SetRestoreClipboard(bool value) => SetBoolean(PreferencesKeys.RestoreClipboard, value);

    /// <inheritdoc />
    public bool GetShowFloatingPill() => GetBool(PreferencesKeys.ShowFloatingPill, defaultValue: true);

    /// <inheritdoc />
    public void SetShowFloatingPill(bool value) => SetBoolean(PreferencesKeys.ShowFloatingPill, value);

    /// <inheritdoc />
    public bool GetShowDailyStatistics() => GetBool(PreferencesKeys.ShowDailyStatistics, defaultValue: true);

    /// <inheritdoc />
    public void SetShowDailyStatistics(bool value) => SetBoolean(PreferencesKeys.ShowDailyStatistics, value);

    /// <inheritdoc />
    public AppearancePreference GetAppearance() =>
        GetEnum(PreferencesKeys.Appearance, AppearancePreference.System, AppearancePreferenceExtensions.TryParseRawValue);

    /// <inheritdoc />
    public void SetAppearance(AppearancePreference value) =>
        SetString(PreferencesKeys.Appearance, value.ToRawValue());

    /// <inheritdoc />
    public bool GetHasCompletedSetup() => GetBool(PreferencesKeys.HasCompletedSetup, defaultValue: false);

    /// <inheritdoc />
    public void SetHasCompletedSetup(bool value) => SetBoolean(PreferencesKeys.HasCompletedSetup, value);

    /// <inheritdoc />
    public bool GetHasDictatedOnce() => GetBool(PreferencesKeys.HasDictatedOnce, defaultValue: false);

    /// <inheritdoc />
    public void SetHasDictatedOnce(bool value) => SetBoolean(PreferencesKeys.HasDictatedOnce, value);

    /// <inheritdoc />
    public HistoryRetentionOption GetHistoryRetention() =>
        GetEnum(PreferencesKeys.HistoryRetention, HistoryRetentionOption.SevenDays, HistoryRetentionOptionExtensions.TryParseRawValue);

    /// <inheritdoc />
    public void SetHistoryRetention(HistoryRetentionOption value) =>
        SetString(PreferencesKeys.HistoryRetention, value.ToRawValue());

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> GetCustomPrompts() => GetMap(PreferencesKeys.CustomPrompts);

    /// <inheritdoc />
    public void SetCustomPrompts(IReadOnlyDictionary<string, string> value) =>
        SetStringMap(PreferencesKeys.CustomPrompts, value);

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> GetSelectedModePresets() => GetMap(PreferencesKeys.SelectedModePresets);

    /// <inheritdoc />
    public void SetSelectedModePresets(IReadOnlyDictionary<string, string> value) =>
        SetStringMap(PreferencesKeys.SelectedModePresets, value);

    /// <inheritdoc />
    public IReadOnlyList<string> GetDictionaryTerms() =>
        TryGetStringArray(PreferencesKeys.DictionaryTerms, out IReadOnlyList<string>? terms) && terms is { Count: > 0 }
            ? terms
            : DictionaryStore.DefaultTerms;

    /// <inheritdoc />
    public void SetDictionaryTerms(IReadOnlyList<string> value) =>
        SetStringArray(PreferencesKeys.DictionaryTerms, value);

    /// <inheritdoc />
    public UsageCurrency GetSelectedCurrency() =>
        GetEnum(PreferencesKeys.SelectedCurrency, UsageCurrencyExtensions.DefaultCurrency(_defaultRegion), UsageCurrencyExtensions.TryParseRawValue);

    /// <inheritdoc />
    public void SetSelectedCurrency(UsageCurrency value) =>
        SetString(PreferencesKeys.SelectedCurrency, value.ToRawValue());

    /// <inheritdoc />
    // macOS: AppState.init treats <= 0 or legacy default 95.0 as unset and falls back to 86.50.
    public double GetUsdToInrRate() =>
        TryGetDouble(PreferencesKeys.UsdToInrRate, out double rate) && rate > 0 && rate != LegacyUnsetUsdToInrRate
            ? rate
            : PipelineDefaults.DefaultUsdToInrRate;

    /// <inheritdoc />
    public void SetUsdToInrRate(double value) => SetDouble(PreferencesKeys.UsdToInrRate, value);

    /// <inheritdoc />
    public double GetLastExchangeRateFetchTime() =>
        TryGetDouble(PreferencesKeys.LastExchangeRateFetchTime, out double ts) ? ts : 0.0;

    /// <inheritdoc />
    public void SetLastExchangeRateFetchTime(double value) => SetDouble(PreferencesKeys.LastExchangeRateFetchTime, value);

    /// <inheritdoc />
    public bool GetHasSeededStarterHistory() => GetBool(PreferencesKeys.HasSeededStarterHistory, defaultValue: false);

    /// <inheritdoc />
    public void SetHasSeededStarterHistory(bool value) => SetBoolean(PreferencesKeys.HasSeededStarterHistory, value);

    /// <inheritdoc />
    public bool TryGetTranscriptionSource(out TranscriptionSource value)
    {
        if (TryGetString(PreferencesKeys.TranscriptionSource, out string? raw)
            && TranscriptionSourceExtensions.TryParseRawValue(raw, out TranscriptionSource parsed))
        {
            value = parsed;
            return true;
        }

        value = default;
        return false;
    }

    /// <inheritdoc />
    public void SetTranscriptionSource(TranscriptionSource value) =>
        SetString(PreferencesKeys.TranscriptionSource, value.ToRawValue());

    /// <inheritdoc />
    public bool TryGetFormatterSource(out FormatterSource value)
    {
        if (TryGetString(PreferencesKeys.FormatterSource, out string? raw)
            && FormatterSourceExtensions.TryParseRawValue(raw, out FormatterSource parsed))
        {
            value = parsed;
            return true;
        }

        value = default;
        return false;
    }

    /// <inheritdoc />
    public void SetFormatterSource(FormatterSource value) =>
        SetString(PreferencesKeys.FormatterSource, value.ToRawValue());

    /// <inheritdoc />
    public string GetSelectedLocalAsrModelId() =>
        TryGetString(PreferencesKeys.SelectedLocalAsrModelId, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : OpenSourceModelCatalog.DefaultSpeechModelId;

    /// <inheritdoc />
    public void SetSelectedLocalAsrModelId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        SetString(PreferencesKeys.SelectedLocalAsrModelId, value.Trim());
    }

    /// <inheritdoc />
    public string GetSelectedLocalLlmModelId() =>
        TryGetString(PreferencesKeys.SelectedLocalLlmModelId, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : OpenSourceModelCatalog.DefaultLlmModelId;

    /// <inheritdoc />
    public void SetSelectedLocalLlmModelId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        SetString(PreferencesKeys.SelectedLocalLlmModelId, value.Trim());
    }

    /// <inheritdoc />
    public EngineUnloadTimeout GetEngineUnloadTimeout() =>
        GetEnum(PreferencesKeys.EngineUnloadTimeout, EngineUnloadTimeout.Minutes5, EngineUnloadTimeoutExtensions.TryParseRawValue);

    /// <inheritdoc />
    public void SetEngineUnloadTimeout(EngineUnloadTimeout value) =>
        SetString(PreferencesKeys.EngineUnloadTimeout, value.ToRawValue());

    /// <inheritdoc />
    public bool GetShowAllCatalogModels() => GetBool(PreferencesKeys.ShowAllCatalogModels, defaultValue: false);

    /// <inheritdoc />
    public void SetShowAllCatalogModels(bool value) => SetBoolean(PreferencesKeys.ShowAllCatalogModels, value);

    /// <inheritdoc />
    public string GetOllamaBaseUrl() =>
        TryGetString(PreferencesKeys.OllamaBaseURL, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : OpenSourceModelCatalog.DefaultOllamaBaseUrl;

    /// <inheritdoc />
    public void SetOllamaBaseUrl(string value) =>
        SetString(PreferencesKeys.OllamaBaseURL, string.IsNullOrWhiteSpace(value) ? OpenSourceModelCatalog.DefaultOllamaBaseUrl : value.Trim());

    /// <inheritdoc />
    public string GetOllamaModelName() =>
        TryGetString(PreferencesKeys.OllamaModelName, out string? value) && value is not null
            ? value.Trim()
            : string.Empty;

    /// <inheritdoc />
    public void SetOllamaModelName(string value) =>
        SetString(PreferencesKeys.OllamaModelName, (value ?? string.Empty).Trim());

    /// <inheritdoc />
    public bool ContainsKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        lock (_stateLock)
        {
            return _values.ContainsKey(key);
        }
    }

    /// <inheritdoc />
    public bool TryGetRawValue(string key, out JsonElement value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        lock (_stateLock)
        {
            if (_values.TryGetValue(key, out JsonElement found))
            {
                value = found.Clone();
                return true;
            }

            value = default;
            return false;
        }
    }

    /// <inheritdoc />
    public bool TryGetString(string key, out string? value)
    {
        if (TryGetRawValue(key, out JsonElement elem) && elem.ValueKind == JsonValueKind.String)
        {
            value = elem.GetString();
            return value is not null;
        }

        value = null;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetBoolean(string key, out bool value)
    {
        if (TryGetRawValue(key, out JsonElement elem) && elem.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            value = elem.ValueKind == JsonValueKind.True;
            return true;
        }

        value = false;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetDouble(string key, out double value)
    {
        if (TryGetRawValue(key, out JsonElement elem)
            && elem.ValueKind == JsonValueKind.Number
            && elem.TryGetDouble(out double parsed)
            && double.IsFinite(parsed))
        {
            value = parsed;
            return true;
        }

        value = 0.0;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetStringArray(string key, out IReadOnlyList<string>? value)
    {
        if (TryGetRawValue(key, out JsonElement elem) && elem.ValueKind == JsonValueKind.Array)
        {
            List<string> items = [];
            foreach (JsonElement item in elem.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String)
                {
                    value = null;
                    return false;
                }

                items.Add(item.GetString()!);
            }

            value = items.AsReadOnly();
            return true;
        }

        value = null;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetStringMap(string key, out IReadOnlyDictionary<string, string>? value)
    {
        if (TryGetRawValue(key, out JsonElement elem) && elem.ValueKind == JsonValueKind.Object)
        {
            Dictionary<string, string> map = new(StringComparer.Ordinal);
            foreach (JsonProperty prop in elem.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.String)
                {
                    value = null;
                    return false;
                }

                map[prop.Name] = prop.Value.GetString()!;
            }

            value = new ReadOnlyDictionary<string, string>(map);
            return true;
        }

        value = null;
        return false;
    }

    /// <inheritdoc />
    public void SetRawValue(string key, JsonElement value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        JsonElement cloned = value.Clone();
        lock (_stateLock)
        {
            SetKeyLocked(key, cloned);
            MarkDirtyLocked();
        }
    }

    /// <inheritdoc />
    public void SetString(string key, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        SetRawValue(key, JsonSerializer.SerializeToElement(value, StoresJsonContext.Default.String));
    }

    /// <inheritdoc />
    public void SetBoolean(string key, bool value) =>
        SetRawValue(key, JsonSerializer.SerializeToElement(value, StoresJsonContext.Default.Boolean));

    /// <inheritdoc />
    public void SetDouble(string key, double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Numeric setting must be finite.");
        }

        SetRawValue(key, JsonSerializer.SerializeToElement(value, StoresJsonContext.Default.Double));
    }

    /// <inheritdoc />
    public void SetStringArray(string key, IReadOnlyList<string> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        SetRawValue(key, JsonSerializer.SerializeToElement<List<string>>([.. value], StoresJsonContext.Default.ListString));
    }

    /// <inheritdoc />
    public void SetStringMap(string key, IReadOnlyDictionary<string, string> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        SetRawValue(key, JsonSerializer.SerializeToElement(new Dictionary<string, string>(value, StringComparer.Ordinal), StoresJsonContext.Default.DictionaryStringString));
    }

    /// <inheritdoc />
    public bool RemoveKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        lock (_stateLock)
        {
            bool removed = RemoveKeyLocked(key);
            if (removed)
            {
                MarkDirtyLocked();
            }

            return removed;
        }
    }

    internal async Task WaitForScheduledSaveAsync()
    {
        while (true)
        {
            Task? pending;
            lock (_stateLock)
            {
                pending = _scheduledSaveTask;
            }

            if (pending is null)
            {
                return;
            }

            await pending.ConfigureAwait(false);
            lock (_stateLock)
            {
                if (ReferenceEquals(_scheduledSaveTask, pending) && !_backgroundFlushActive)
                {
                    return;
                }
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dictionary<string, JsonElement>? syncSnapshot = null;

        lock (_stateLock)
        {
            if (_disposed || _disposing)
            {
                return;
            }

            _disposed = true;
            _debounceTimer.Dispose();
            _ioGate.Dispose();

            if (_currentVersion != _persistedVersion && !_diskIoActive)
            {
                _persistedVersion = _currentVersion;
                syncSnapshot = new Dictionary<string, JsonElement>(_values, StringComparer.Ordinal);
            }
        }

        if (syncSnapshot is not null)
        {
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(syncSnapshot, StoresJsonContext.Default.DictionaryStringJsonElement);
            AtomicFile.WriteBytes(_paths.SettingsFilePath, bytes);
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        Task task;
        lock (_stateLock)
        {
            if (_disposed)
            {
                return ValueTask.CompletedTask;
            }

            if (_disposeTask is null)
            {
                _disposing = true;
                _debounceTimer.Dispose();
                _disposeTask = DisposeCoreAsync();
            }

            task = _disposeTask;
        }

        return new ValueTask(task);
    }

    private async Task DisposeCoreAsync()
    {
        try
        {
            await FlushCoreAsync(CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            lock (_stateLock)
            {
                _disposed = true;
            }

            _ioGate.Dispose();
        }
    }

    private void ThrowIfDisposedOrDisposing()
    {
        bool unavailable;
        lock (_stateLock)
        {
            unavailable = _disposed || _disposing;
        }

        ObjectDisposedException.ThrowIf(unavailable, this);
    }

    private bool GetBool(string key, bool defaultValue) =>
        TryGetBoolean(key, out bool value) ? value : defaultValue;

    private TEnum GetEnum<TEnum>(string key, TEnum defaultValue, TryParseEnum<TEnum> parser) where TEnum : struct =>
        TryGetString(key, out string? raw) && parser(raw, out TEnum parsed) ? parsed : defaultValue;

    private IReadOnlyDictionary<string, string> GetMap(string key) =>
        TryGetStringMap(key, out IReadOnlyDictionary<string, string>? map) && map is not null ? map : EmptyMap;

    private async Task FlushCoreAsync(CancellationToken cancellationToken)
    {
        await _ioGate.EnterAsync(this, cancellationToken).ConfigureAwait(false);
        try
        {
            while (true)
            {
                long versionToWrite;
                Dictionary<string, JsonElement> snapshot;
                lock (_stateLock)
                {
                    if (_currentVersion == _persistedVersion)
                    {
                        _diskIoActive = false;
                        return;
                    }

                    _diskIoActive = true;
                    versionToWrite = _currentVersion;
                    snapshot = new Dictionary<string, JsonElement>(_values, StringComparer.Ordinal);
                    if (!_disposed && !_disposing)
                    {
                        _debounceTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                    }
                }

                await _fileSystemHooks.OnBeforeAtomicWriteAsync(cancellationToken).ConfigureAwait(false);

                byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(snapshot, StoresJsonContext.Default.DictionaryStringJsonElement);
                await AtomicFile.WriteBytesAsync(_paths.SettingsFilePath, bytes, cancellationToken).ConfigureAwait(false);

                lock (_stateLock)
                {
                    _persistedVersion = Math.Max(_persistedVersion, versionToWrite);
                    if (_currentVersion == _persistedVersion)
                    {
                        _diskIoActive = false;
                        return;
                    }
                }
            }
        }
        finally
        {
            lock (_stateLock)
            {
                _diskIoActive = false;
            }

            _ioGate.Exit();
        }
    }

    private void OnDebounceTimerElapsed()
    {
        lock (_stateLock)
        {
            if (_disposed || _disposing || _currentVersion == _persistedVersion || _backgroundFlushActive)
            {
                return;
            }

            _backgroundFlushActive = true;
            _scheduledSaveTask = Task.Run(FlushFromBackgroundAsync);
        }
    }

    private async Task FlushFromBackgroundAsync()
    {
        while (true)
        {
            try
            {
                await FlushCoreAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException)
            {
                // Keep dirty state so the next FlushAsync or Dispose retries.
                lock (_stateLock)
                {
                    _backgroundFlushActive = false;
                }

                return;
            }

            lock (_stateLock)
            {
                if (_disposed || _disposing || _currentVersion == _persistedVersion)
                {
                    _backgroundFlushActive = false;
                    return;
                }
            }
        }
    }

    private void MergeLoadedValuesLocked(Dictionary<string, JsonElement> loaded)
    {
        Dictionary<string, JsonElement> merged = new(StringComparer.Ordinal);
        foreach ((string key, JsonElement value) in loaded)
        {
            merged[key] = value.Clone();
        }

        foreach (string removed in _removedKeys)
        {
            merged.Remove(removed);
        }

        foreach (string modified in _modifiedKeys)
        {
            if (_values.TryGetValue(modified, out JsonElement inMemory))
            {
                merged[modified] = inMemory;
            }
        }

        _values.Clear();
        foreach ((string key, JsonElement value) in merged)
        {
            _values[key] = value;
        }
    }

    private void SetKeyLocked(string key, JsonElement value)
    {
        _values[key] = value;
        _modifiedKeys.Add(key);
        _removedKeys.Remove(key);
    }

    private bool RemoveKeyLocked(string key)
    {
        bool removed = _values.Remove(key);
        _modifiedKeys.Remove(key);
        _removedKeys.Add(key);
        return removed;
    }

    private void MarkDirtyLocked()
    {
        _currentVersion++;
        if (!_disposed && !_disposing)
        {
            _debounceTimer.Change(SaveDebounceDelay, Timeout.InfiniteTimeSpan);
        }
    }

    private bool MigrateLegacyKeysLocked()
    {
        bool changed = false;
        foreach ((string legacyKey, string canonicalKey) in PreferencesKeys.LegacyMigrations)
        {
            bool hasCanonical = _values.TryGetValue(canonicalKey, out JsonElement existing)
                && existing.ValueKind != JsonValueKind.Null;

            if (!hasCanonical
                && _values.TryGetValue(legacyKey, out JsonElement legacyValue)
                && legacyValue.ValueKind != JsonValueKind.Null)
            {
                SetKeyLocked(canonicalKey, legacyValue);
                changed = true;
            }

            if (RemoveKeyLocked(legacyKey))
            {
                changed = true;
            }
        }

        return changed;
    }

    private bool PurgeDeprecatedKeysLocked()
    {
        bool changed = false;
        foreach (string key in DeprecatedKeys)
        {
            if (RemoveKeyLocked(key))
            {
                changed = true;
            }
        }

        return changed;
    }
}
