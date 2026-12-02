namespace Svaram.State;

/// <summary>Represents a privacy-safe structured telemetry event emitted by <see cref="AppState"/>.</summary>
public sealed record StateLogEvent(
    string EventName,
    long? DurationMs = null,
    IReadOnlyDictionary<string, int>? StageTimingsMs = null,
    int? WordCount = null,
    int? StatusCode = null);
