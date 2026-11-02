// Windows/tests/Svaram.Core.Tests/StorageTests.cs
// Unit tests for SettingsStore, UsageStore, and HistoryStore with retention policies.
// Clean Code Rule 1: No file over 400 lines.

using System;
using System.IO;
using System.Linq;
using System.Text;
using Svaram.Core.Storage;
using Xunit;

namespace Svaram.Core.Tests;

public class StorageTests : IDisposable
{
    private readonly string _tempDir;

    private sealed class MockDataProtector : IDataProtector
    {
        public byte[] Protect(byte[] unencryptedBytes)
        {
            // Simple XOR mask for deterministic testing
            byte[] output = new byte[unencryptedBytes.Length];
            for (int i = 0; i < unencryptedBytes.Length; i++)
            {
                output[i] = (byte)(unencryptedBytes[i] ^ 0x5A);
            }
            return output;
        }

        public byte[] Unprotect(byte[] encryptedBytes)
        {
            return Protect(encryptedBytes);
        }
    }

    public StorageTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "svaram_core_storage_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            try { Directory.Delete(_tempDir, true); } catch { }
        }
    }

    [Fact]
    public void SettingsStore_LoadDefault_And_SaveUpdate()
    {
        var store = new SettingsStore(_tempDir);
        var initial = store.Current;
        Assert.Equal("RightAlt", initial.Hotkey);
        Assert.Equal("days30", initial.RetentionOption);

        store.Update(s =>
        {
            s.Hotkey = "RightCtrl";
            s.LaunchAtLogin = true;
            s.OutputMode = "verbatim";
        });

        // Reload fresh from disk to verify persistence
        var reloadedStore = new SettingsStore(_tempDir);
        var loaded = reloadedStore.Current;
        Assert.Equal("RightCtrl", loaded.Hotkey);
        Assert.True(loaded.LaunchAtLogin);
        Assert.Equal("verbatim", loaded.OutputMode);
    }

    [Fact]
    public void HistoryStore_AddSearchDelete_And_DiskIsEncrypted()
    {
        var protector = new MockDataProtector();
        var store = new HistoryStore(protector, _tempDir);

        var item1 = new HistoryRecord
        {
            Text = "Design review for new dashboard",
            DurationSeconds = 12.5,
            WordCount = 28,
            AppCategory = "Notes / Docs"
        };
        var item2 = new HistoryRecord
        {
            Text = "git commit -m 'feat: add telemetry'",
            DurationSeconds = 4.2,
            WordCount = 7,
            AppCategory = "Code / IDE"
        };

        store.Add(item1);
        store.Add(item2);

        var all = store.GetAll();
        Assert.Equal(2, all.Count);

        // Verify disk file is encrypted (XORed, not plaintext)
        string historyPath = StoragePaths.GetHistoryPath(_tempDir);
        Assert.True(File.Exists(historyPath));
        string rawFileContent = File.ReadAllText(historyPath);
        Assert.DoesNotContain("Design review for new dashboard", rawFileContent);

        // Search
        var codeItems = store.Search("commit", "Code / IDE");
        Assert.Single(codeItems);
        Assert.Equal(item2.Id, codeItems[0].Id);

        // Delete
        bool deleted = store.Delete(item1.Id);
        Assert.True(deleted);
        Assert.Single(store.GetAll());
    }

    [Fact]
    public void HistoryStore_PurgeExpired_EnforcesRetentionWindows()
    {
        var protector = new MockDataProtector();
        var store = new HistoryStore(protector, _tempDir);
        var now = DateTimeOffset.UtcNow;

        var fresh = new HistoryRecord
        {
            Text = "Recorded 2 hours ago",
            Timestamp = now.AddHours(-2)
        };
        var yesterday = new HistoryRecord
        {
            Text = "Recorded 2 days ago",
            Timestamp = now.AddDays(-2)
        };
        var twoWeeksAgo = new HistoryRecord
        {
            Text = "Recorded 14 days ago",
            Timestamp = now.AddDays(-14)
        };
        var old = new HistoryRecord
        {
            Text = "Recorded 40 days ago",
            Timestamp = now.AddDays(-40)
        };

        store.Add(fresh);
        store.Add(yesterday);
        store.Add(twoWeeksAgo);
        store.Add(old);
        Assert.Equal(4, store.GetAll().Count);

        // Purge with 30-day retention -> only `old` (40 days) is removed
        int purged30d = store.PurgeExpired("days30", now);
        Assert.Equal(1, purged30d);
        Assert.Equal(3, store.GetAll().Count);

        // Purge with 7-day retention -> `twoWeeksAgo` is removed
        int purged7d = store.PurgeExpired("days7", now);
        Assert.Equal(1, purged7d);
        Assert.Equal(2, store.GetAll().Count);

        // Purge with 24-hour retention -> `yesterday` is removed
        int purged24h = store.PurgeExpired("hours24", now);
        Assert.Equal(1, purged24h);
        Assert.Single(store.GetAll());
        Assert.Equal(fresh.Id, store.GetAll()[0].Id);

        // Purge with "never" -> all remaining records are wiped
        int purgedNever = store.PurgeExpired("never", now);
        Assert.Equal(1, purgedNever);
        Assert.Empty(store.GetAll());
    }

    [Fact]
    public void UsageStore_RecordsAndAggregatesDailyUsage()
    {
        var store = new UsageStore(_tempDir);
        var now = DateTimeOffset.UtcNow;

        store.RecordUsage(15.4, 30, now);
        store.RecordUsage(10.2, 20, now);

        var today = store.GetTodayRecord();
        Assert.Equal(25, today.SecondsUsed); // 15 + 10 rounded
        Assert.Equal(50, today.WordsCount);
        Assert.Equal(2, today.DictationCount);

        // Record for another day
        var yesterday = now.AddDays(-1);
        store.RecordUsage(45.0, 90, yesterday);

        var recent = store.GetRecentRecords(7);
        Assert.Equal(2, recent.Count);
    }
}
