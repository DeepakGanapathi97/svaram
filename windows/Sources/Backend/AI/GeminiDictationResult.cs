using Svaram.Models;

namespace Svaram.AI;

/// <summary>Represents the parsed output of a direct Gemini speech-dictation request.</summary>
// macOS: GeminiService.processAudio return tuple
public sealed record GeminiDictationResult(
    string OriginalTranscript,
    string StructuredOutput,
    string ActionTag,
    string DisplayStatus,
    GeminiUsageMetadata? Usage);
