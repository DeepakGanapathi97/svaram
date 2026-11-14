using System.Text.Json;
using Svaram.Core.Models;

namespace Svaram.Core.Services;

public sealed class JsonFileAppStorage : ISvaramDataStore, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _directory;
    private readonly SemaphoreSlim _ioLock = new(1, 1);

    private readonly string _settingsPath;
    private readonly string _historyPath;
    private readonly string _usagePath;
    private readonly string _fxPath;

    public JsonFileAppStorage(string? directory = null)
    {
        _directory = string.IsNullOrWhiteSpace(directory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Svaram")
            : directory;
        Directory.CreateDirectory(_directory);

        _settingsPath = Path.Combine(_directory, "settings.json");
        _historyPath = Path.Combine(_directory, "history.json");
        _usagePath = Path.Combine(_directory, "usage.json");
        _fxPath = Path.Combine(_directory, "fx_cache.json");
    }

    public string StorageDirectory => _directory;

    public AppSettings LoadSettings()
    {
        try
        {
            if (!File.Exists(_settingsPath))
            {
                return new AppSettings();
            }
            string json = File.ReadAllText(_settingsPath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void SaveSettings(AppSettings settings) => WriteJsonAtomic(_settingsPath, settings);

    public IReadOnlyList<DictationRecord>? LoadHistory()
    {
        try
        {
            if (!File.Exists(_historyPath))
            {
                return null;
            }
            string json = File.ReadAllText(_historyPath);
            return JsonSerializer.Deserialize<List<DictationRecord>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return null;
        }
    }

    public void SaveHistory(IReadOnlyList<DictationRecord> records) => WriteJsonAtomic(_historyPath, records);

    public IReadOnlyList<UsageEvent>? LoadUsage()
    {
        try
        {
            if (!File.Exists(_usagePath))
            {
                return null;
            }
            string json = File.ReadAllText(_usagePath);
            return JsonSerializer.Deserialize<List<UsageEvent>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return null;
        }
    }

    public void SaveUsage(IReadOnlyList<UsageEvent> events) => WriteJsonAtomic(_usagePath, events);

    public double LoadCachedRate()
    {
        FxCache? fx = LoadFx();
        return fx?.UsdToInr ?? ExchangeRateService.DefaultFallbackUsdToInrRate;
    }

    public DateTimeOffset? LoadLastUpdatedAt()
    {
        FxCache? fx = LoadFx();
        return fx?.UpdatedAt;
    }

    public void SaveCachedRate(double rate, DateTimeOffset updatedAt) =>
        WriteJsonAtomic(_fxPath, new FxCache(rate, updatedAt));

    public async Task FlushAsync()
    {
        await _ioLock.WaitAsync().ConfigureAwait(false);
        _ioLock.Release();
    }

    private FxCache? LoadFx()
    {
        try
        {
            if (!File.Exists(_fxPath))
            {
                return null;
            }
            string json = File.ReadAllText(_fxPath);
            return JsonSerializer.Deserialize<FxCache>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private void WriteJsonAtomic<T>(string path, T payload)
    {
        _ioLock.Wait();
        try
        {
            Directory.CreateDirectory(_directory);
            string json = JsonSerializer.Serialize(payload, JsonOptions);
            string tmp = $"{path}.{Guid.NewGuid():N}.tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            // Swallow non-fatal background disk persistence errors
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public void Dispose() => _ioLock.Dispose();

    private sealed record FxCache(double UsdToInr, DateTimeOffset UpdatedAt);
}
