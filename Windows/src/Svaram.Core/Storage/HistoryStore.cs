// Windows/src/Svaram.Core/Storage/HistoryStore.cs
// Encrypted local dictation history store with retention purge.
// Clean Code Rule 1: No file over 400 lines.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Svaram.Core.Storage;

public sealed class HistoryStore
{
    private readonly string _filePath;
    private readonly IDataProtector _protector;
    private readonly object _lock = new();
    private List<HistoryRecord> _records = new();

    public HistoryStore(IDataProtector protector, string? dataDir = null)
    {
        _protector = protector ?? throw new ArgumentNullException(nameof(protector));
        _filePath = StoragePaths.GetHistoryPath(dataDir);
        LoadInternal();
    }

    public IReadOnlyList<HistoryRecord> GetAll()
    {
        lock (_lock)
        {
            return _records.OrderByDescending(r => r.Timestamp).ToList();
        }
    }

    public IReadOnlyList<HistoryRecord> Search(string query, string? category = null)
    {
        lock (_lock)
        {
            var results = _records.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(category) && !category.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                results = results.Where(r => string.Equals(r.AppCategory, category, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(query))
            {
                results = results.Where(r => r.Text.Contains(query, StringComparison.OrdinalIgnoreCase));
            }

            return results.OrderByDescending(r => r.Timestamp).ToList();
        }
    }

    public void Add(HistoryRecord record)
    {
        lock (_lock)
        {
            _records.Insert(0, record);
            SaveInternal();
        }
    }

    public bool Delete(string id)
    {
        lock (_lock)
        {
            int removed = _records.RemoveAll(r => r.Id == id);
            if (removed > 0)
            {
                SaveInternal();
                return true;
            }
            return false;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _records.Clear();
            SaveInternal();
        }
    }

    public int PurgeExpired(string retentionOption, DateTimeOffset? now = null)
    {
        DateTimeOffset current = now ?? DateTimeOffset.UtcNow;
        int countBefore;
        int countAfter;

        lock (_lock)
        {
            countBefore = _records.Count;
            if (countBefore == 0) return 0;

            var normalized = retentionOption.Trim().ToLowerInvariant();
            switch (normalized)
            {
                case "never":
                    _records.Clear();
                    break;

                case "hours24":
                case "24hours":
                case "24h":
                    DateTimeOffset cutoff24h = current.AddHours(-24);
                    _records.RemoveAll(r => r.Timestamp < cutoff24h);
                    break;

                case "days7":
                case "7days":
                case "7d":
                    DateTimeOffset cutoff7d = current.AddDays(-7);
                    _records.RemoveAll(r => r.Timestamp < cutoff7d);
                    break;

                case "days30":
                case "30days":
                case "30d":
                    DateTimeOffset cutoff30d = current.AddDays(-30);
                    _records.RemoveAll(r => r.Timestamp < cutoff30d);
                    break;

                case "forever":
                default:
                    // Retain indefinitely
                    return 0;
            }

            countAfter = _records.Count;
            int purged = countBefore - countAfter;
            if (purged > 0)
            {
                SaveInternal();
            }
            return purged;
        }
    }

    private void LoadInternal()
    {
        lock (_lock)
        {
            if (!File.Exists(_filePath))
            {
                _records = new List<HistoryRecord>();
                return;
            }

            try
            {
                byte[] encrypted = File.ReadAllBytes(_filePath);
                if (encrypted.Length == 0)
                {
                    _records = new List<HistoryRecord>();
                    return;
                }

                byte[] decrypted = _protector.Unprotect(encrypted);
                string json = Encoding.UTF8.GetString(decrypted);
                var loaded = JsonSerializer.Deserialize(json, StorageJsonContext.Default.ListHistoryRecord);
                _records = loaded ?? new List<HistoryRecord>();
            }
            catch
            {
                // In case of corruption or altered machine identity, fail safe to empty list
                _records = new List<HistoryRecord>();
            }
        }
    }

    private void SaveInternal()
    {
        string json = JsonSerializer.Serialize(_records, StorageJsonContext.Default.ListHistoryRecord);
        byte[] plainBytes = Encoding.UTF8.GetBytes(json);
        byte[] encryptedBytes = _protector.Protect(plainBytes);
        AtomicFile.WriteAllBytes(_filePath, encryptedBytes);
    }
}
