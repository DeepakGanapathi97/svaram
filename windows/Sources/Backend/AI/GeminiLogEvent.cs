namespace Svaram.AI;

/// <summary>Represents a privacy-safe diagnostic event containing only event names, timings, HTTP statuses, and token counts.</summary>
public sealed record GeminiLogEvent(
    string EventName,
    long DurationMs,
    int? HttpStatusCode = null,
    int? PromptTokens = null,
    int? CandidateTokens = null,
    int? ThoughtsTokens = null,
    int AttemptCount = 1,
    bool FromBackup = false);
