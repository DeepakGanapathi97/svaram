using Svaram.Models;

namespace Svaram.AI;

/// <summary>Represents the parsed and framed result from a speech dictation compose call.</summary>
public sealed record ComposeDictationResult(
    string OriginalTranscript,
    string StructuredOutput,
    string ActionTag,
    string DisplayStatus,
    GeminiUsageMetadata? Usage,
    string? PromptVersion);
