using Svaram.Models;

namespace Svaram.Stores;

/// <summary>Represents the records loaded from history storage and whether disk resaving is needed.</summary>
public readonly record struct HistoryLoadResult(IReadOnlyList<DictationRecord> Records, bool NeedsSave);
