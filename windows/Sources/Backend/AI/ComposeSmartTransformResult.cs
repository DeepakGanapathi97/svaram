using Svaram.Models;

namespace Svaram.AI;

/// <summary>Represents the parsed and framed result from a Smart Contextual text transform compose call.</summary>
public sealed record ComposeSmartTransformResult(
    string TransformedText,
    string ActionTag,
    string DisplayStatus,
    GeminiUsageMetadata? Usage,
    string? PromptVersion);
