using Svaram.Models;

namespace Svaram.Stores;

/// <summary>Represents usage events loaded from storage and whether recalibrated or seeded data needs saving.</summary>
public readonly record struct UsageLoadResult(IReadOnlyList<UsageEvent> Events, bool NeedsSave);
