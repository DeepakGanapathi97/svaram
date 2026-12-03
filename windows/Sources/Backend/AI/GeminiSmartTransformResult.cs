using Svaram.Models;

namespace Svaram.AI;

/// <summary>Represents the parsed output of a direct Gemini smart-transform request.</summary>
// macOS: GeminiService.smartTransformText return tuple
public sealed record GeminiSmartTransformResult(
    string TransformedText,
    string ActionTag,
    string DisplayStatus,
    GeminiUsageMetadata? Usage);
