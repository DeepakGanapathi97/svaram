namespace Svaram.AI;

/// <summary>Represents privacy-safe telemetry metadata emitted by <see cref="ComposeClient"/> without text or keys.</summary>
public sealed record ComposeLogEvent(
    string EventName,
    long DurationMs,
    int? HttpStatusCode = null,
    int? PromptTokens = null,
    int? CandidateTokens = null,
    int? ThoughtsTokens = null,
    int AttemptCount = 1,
    bool FromBackup = false);
