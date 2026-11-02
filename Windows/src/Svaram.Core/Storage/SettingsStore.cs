// Windows/src/Svaram.Core/Storage/SettingsStore.cs
// Manages local settings.json persistence with atomic saves.
// Clean Code Rule 1: No file over 400 lines.

using System;
using System.IO;
using System.Text.Json;

namespace Svaram.Core.Storage;

public sealed class SettingsStore
{
    private readonly string _filePath;
    private readonly object _lock = new();
    private UserSettings _currentSettings;

    public event EventHandler<UserSettings>? SettingsChanged;

    public SettingsStore(string? dataDir = null)
    {
        _filePath = StoragePaths.GetSettingsPath(dataDir);
        _currentSettings = LoadInternal();
    }

    public UserSettings Current
    {
        get
        {
            lock (_lock)
            {
                return _currentSettings;
            }
        }
    }

    public UserSettings Load()
    {
        lock (_lock)
        {
            _currentSettings = LoadInternal();
            return _currentSettings;
        }
    }

    public void Save(UserSettings settings)
    {
        lock (_lock)
        {
            _currentSettings = settings;
            string json = JsonSerializer.Serialize(settings, StorageJsonContext.Default.UserSettings);
            AtomicFile.WriteAllText(_filePath, json);
        }

        SettingsChanged?.Invoke(this, settings);
    }

    public void Update(Action<UserSettings> updateAction)
    {
        UserSettings copy;
        lock (_lock)
        {
            updateAction(_currentSettings);
            copy = _currentSettings;
            string json = JsonSerializer.Serialize(_currentSettings, StorageJsonContext.Default.UserSettings);
            AtomicFile.WriteAllText(_filePath, json);
        }

        SettingsChanged?.Invoke(this, copy);
    }

    private UserSettings LoadInternal()
    {
        if (!File.Exists(_filePath))
        {
            return new UserSettings();
        }

        try
        {
            string json = File.ReadAllText(_filePath);
            var loaded = JsonSerializer.Deserialize(json, StorageJsonContext.Default.UserSettings);
            return loaded ?? new UserSettings();
        }
        catch
        {
            return new UserSettings();
        }
    }
}
