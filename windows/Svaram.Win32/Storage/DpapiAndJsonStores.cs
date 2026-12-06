using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using Microsoft.Win32;
using Svaram.Core.Models;
using Svaram.Core.Services;

namespace Svaram.Win32.Storage;

public static class SvaramPaths
{
    public static string DataDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Svaram");

    public static string LogsDirectory => Path.Combine(DataDirectory, "logs");
    public static string LogFilePath => Path.Combine(LogsDirectory, "svaram.log");
}

public static class AppLogger
{
    private static readonly object Sync = new();
    private const long MaxLogBytes = 512 * 1024;

    public static void Info(string area, string message) => Write("INFO", area, message);
    public static void Warn(string area, string message) => Write("WARN", area, message);
    public static void Error(string area, string message) => Write("ERROR", area, message);

    private static void Write(string level, string area, string message)
    {
        try
        {
            string safe = GeminiService.RedactSecrets(message);
            string path = SvaramPaths.LogFilePath;
            string dir = Path.GetDirectoryName(path)!;
            lock (Sync)
            {
                Directory.CreateDirectory(dir);
                if (File.Exists(path) && new FileInfo(path).Length > MaxLogBytes)
                {
                    string rotated = path + ".prev";
                    File.Move(path, rotated, overwrite: true);
                }
                File.AppendAllText(path, $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss}] [{level}] [{area}] {safe}{Environment.NewLine}");
            }
        }
        catch { }
    }
}

public sealed class DpapiSecureKeyStore : ISecureKeyStore
{
    private readonly string _keyFilePath;
    private readonly string _legacySettingsPath;

    public DpapiSecureKeyStore(string? directory = null)
    {
        string dir = directory ?? SvaramPaths.DataDirectory;
        _keyFilePath = Path.Combine(dir, "api_key.dpapi");
        _legacySettingsPath = Path.Combine(dir, "settings.json");
    }

    public string? LoadApiKey()
    {
        try
        {
            if (File.Exists(_keyFilePath))
            {
                byte[] cipher = File.ReadAllBytes(_keyFilePath);
                byte[] plain = ProtectedData.Unprotect(cipher, null, DataProtectionScope.CurrentUser);
                string key = Encoding.UTF8.GetString(plain).Trim();
                if (!string.IsNullOrEmpty(key)) return key;
            }

            // Migrate legacy apiKeyEncrypted field inside old settings.json if present
            if (File.Exists(_legacySettingsPath))
            {
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(_legacySettingsPath));
                if (doc.RootElement.TryGetProperty("apiKeyEncrypted", out JsonElement encProp)
                    && encProp.ValueKind == JsonValueKind.String)
                {
                    string? b64 = encProp.GetString();
                    if (!string.IsNullOrWhiteSpace(b64))
                    {
                        byte[] cipher = Convert.FromBase64String(b64);
                        byte[] plain = ProtectedData.Unprotect(cipher, null, DataProtectionScope.CurrentUser);
                        string migrated = Encoding.UTF8.GetString(plain).Trim();
                        if (!string.IsNullOrEmpty(migrated))
                        {
                            SaveApiKey(migrated);
                            return migrated;
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warn("KeyStore", $"Unable to decrypt saved API key: {ex.Message}");
        }

        return null;
    }

    public void SaveApiKey(string apiKey)
    {
        try
        {
            string trimmed = apiKey.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                DeleteApiKey();
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(_keyFilePath)!);
            byte[] cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(trimmed), null, DataProtectionScope.CurrentUser);
            string tmp = _keyFilePath + ".tmp";
            File.WriteAllBytes(tmp, cipher);
            File.Move(tmp, _keyFilePath, overwrite: true);
        }
        catch (Exception ex)
        {
            AppLogger.Error("KeyStore", $"DPAPI SaveApiKey failed: {ex.Message}");
        }
    }

    public void DeleteApiKey()
    {
        try
        {
            if (File.Exists(_keyFilePath)) File.Delete(_keyFilePath);
        }
        catch (Exception ex)
        {
            AppLogger.Warn("KeyStore", $"DeleteApiKey failed: {ex.Message}");
        }
    }
}

internal static class AtomicJsonFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static T? Read<T>(string path, string area)
    {
        if (!File.Exists(path)) return default;
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path, Encoding.UTF8), Options);
        }
        catch (Exception ex)
        {
            AppLogger.Warn(area, $"Corrupt JSON at {path}; quarantining: {ex.Message}");
            try
            {
                string backup = $"{path}.corrupt_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
                File.Move(path, backup, overwrite: true);
            }
            catch { }
            return default;
        }
    }

    public static void Write<T>(string path, T value, string area)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options), Encoding.UTF8);
            File.Move(tmp, path, overwrite: true);
        }
        catch (Exception ex)
        {
            AppLogger.Error(area, $"Write failed for {path}: {ex.Message}");
        }
    }
}

public sealed class JsonSettingsStore : ISettingsStore
{
    private readonly string _path;
    private readonly SemaphoreSlim _ioGate = new(1, 1);

    public JsonSettingsStore(string? directory = null)
    {
        _path = Path.Combine(directory ?? SvaramPaths.DataDirectory, "settings.json");
    }

    public SettingsSnapshot Load()
    {
        _ioGate.Wait();
        try
        {
            return AtomicJsonFile.Read<SettingsSnapshot>(_path, "SettingsStore") ?? new SettingsSnapshot();
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public void Save(SettingsSnapshot snapshot)
    {
        _ioGate.Wait();
        try
        {
            AtomicJsonFile.Write(_path, snapshot, "SettingsStore");
        }
        finally
        {
            _ioGate.Release();
        }
    }
}

public sealed class JsonHistoryStore : IHistoryStore
{
    private readonly string _path;
    private readonly SemaphoreSlim _ioGate = new(1, 1);

    public JsonHistoryStore(string? directory = null)
    {
        _path = Path.Combine(directory ?? SvaramPaths.DataDirectory, "history.json");
    }

    public List<DictationRecord> Load()
    {
        _ioGate.Wait();
        try
        {
            return AtomicJsonFile.Read<List<DictationRecord>>(_path, "HistoryStore") ?? [];
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public void Save(IReadOnlyList<DictationRecord> records)
    {
        List<DictationRecord> copy = [.. records];
        _ioGate.Wait();
        try
        {
            AtomicJsonFile.Write(_path, copy, "HistoryStore");
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public void Flush()
    {
        _ioGate.Wait();
        _ioGate.Release();
    }
}

public sealed class JsonUsageStore : IUsageStore
{
    private readonly string _path;
    private readonly SemaphoreSlim _ioGate = new(1, 1);

    public JsonUsageStore(string? directory = null)
    {
        _path = Path.Combine(directory ?? SvaramPaths.DataDirectory, "usage.json");
    }

    public List<UsageEvent> Load()
    {
        _ioGate.Wait();
        try
        {
            return AtomicJsonFile.Read<List<UsageEvent>>(_path, "UsageStore") ?? [];
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public void Save(IReadOnlyList<UsageEvent> events)
    {
        List<UsageEvent> copy = [.. events];
        _ioGate.Wait();
        try
        {
            AtomicJsonFile.Write(_path, copy, "UsageStore");
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public void Flush()
    {
        _ioGate.Wait();
        _ioGate.Release();
    }
}

public static class StartupRegistryManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Svaram";

    public static bool IsEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return key?.GetValue(ValueName) is string s && !string.IsNullOrWhiteSpace(s);
        }
        catch
        {
            return false;
        }
    }

    public static void SetEnabled(bool enable)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key == null) return;
            if (enable)
            {
                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath))
                {
                    key.SetValue(ValueName, $"\"{exePath}\" --minimized");
                }
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warn("StartupRegistry", $"Unable to update Run registry entry: {ex.Message}");
        }
    }
}
