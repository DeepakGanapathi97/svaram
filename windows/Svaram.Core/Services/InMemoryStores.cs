using System.Collections.Generic;
using System.Linq;
using Svaram.Core.Models;

namespace Svaram.Core.Services;

public sealed class InMemorySettingsStore : ISettingsStore
{
    private SettingsSnapshot _snapshot;

    public InMemorySettingsStore(SettingsSnapshot? initial = null)
    {
        _snapshot = initial ?? new SettingsSnapshot();
    }

    public SettingsSnapshot Load() => _snapshot;
    public void Save(SettingsSnapshot snapshot) => _snapshot = snapshot;
}

public sealed class InMemorySecureKeyStore : ISecureKeyStore
{
    private string? _key;

    public InMemorySecureKeyStore(string? initialKey = null)
    {
        _key = initialKey;
    }

    public string? LoadApiKey() => _key;
    public void SaveApiKey(string apiKey) => _key = apiKey;
    public void DeleteApiKey() => _key = null;
}

public sealed class InMemoryHistoryStore : IHistoryStore
{
    private List<DictationRecord> _records;

    public InMemoryHistoryStore(IEnumerable<DictationRecord>? initial = null)
    {
        _records = initial?.ToList() ?? [];
    }

    public List<DictationRecord> Load() => [.. _records];
    public void Save(IReadOnlyList<DictationRecord> records) => _records = [.. records];
    public void Flush() { }
}

public sealed class InMemoryUsageStore : IUsageStore
{
    private List<UsageEvent> _events;

    public InMemoryUsageStore(IEnumerable<UsageEvent>? initial = null)
    {
        _events = initial?.ToList() ?? [];
    }

    public List<UsageEvent> Load() => [.. _events];
    public void Save(IReadOnlyList<UsageEvent> events) => _events = [.. events];
    public void Flush() { }
}
