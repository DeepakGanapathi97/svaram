// Windows/src/Svaram.Core/Storage/UsageStore.cs
// Daily usage and stats tracking store with atomic persistence.
// Clean Code Rule 1: No file over 400 lines.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Svaram.Core.Storage;

public sealed class UsageStore
{
    private readonly string _filePath;
    private readonly object _lock = new();
    private List<DailyUsageRecord> _records = new();

    public UsageStore(string? dataDir = null)
    {
        _filePath = StoragePaths.GetUsagePath(dataDir);
        LoadInternal();
    }

    public void RecordUsage(double durationSeconds, int wordCount, DateTimeOffset? timestamp = null)
    {
        DateTimeOffset current = timestamp ?? DateTimeOffset.UtcNow;
        string dateKey = current.ToString("yyyy-MM-dd");

        lock (_lock)
        {
            var existing = _records.FirstOrDefault(r => r.Date == dateKey);
            if (existing != null)
            {
                existing.SecondsUsed += (int)Math.Round(durationSeconds);
                existing.WordsCount += wordCount;
                existing.DictationCount += 1;
            }
            else
            {
                _records.Add(new DailyUsageRecord
                {
                    Date = dateKey,
                    SecondsUsed = (int)Math.Round(durationSeconds),
                    WordsCount = wordCount,
                    DictationCount = 1
                });
            }

            SaveInternal();
        }
    }

    public DailyUsageRecord GetTodayRecord()
    {
        string todayKey = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd");
        lock (_lock)
        {
            var existing = _records.FirstOrDefault(r => r.Date == todayKey);
            return existing ?? new DailyUsageRecord { Date = todayKey };
        }
    }

    public IReadOnlyList<DailyUsageRecord> GetRecentRecords(int days = 7)
    {
        lock (_lock)
        {
            return _records
                .OrderByDescending(r => r.Date)
                .Take(days)
                .ToList();
        }
    }

    private void LoadInternal()
    {
        lock (_lock)
        {
            if (!File.Exists(_filePath))
            {
                _records = new List<DailyUsageRecord>();
                return;
            }

            try
            {
                string json = File.ReadAllText(_filePath);
                var loaded = JsonSerializer.Deserialize(json, StorageJsonContext.Default.ListDailyUsageRecord);
                _records = loaded ?? new List<DailyUsageRecord>();
            }
            catch
            {
                _records = new List<DailyUsageRecord>();
            }
        }
    }

    private void SaveInternal()
    {
        string json = JsonSerializer.Serialize(_records, StorageJsonContext.Default.ListDailyUsageRecord);
        AtomicFile.WriteAllText(_filePath, json);
    }
}
