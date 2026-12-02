using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Represents token usage metadata returned in Gemini generateContent responses.</summary>
[JsonConverter(typeof(GeminiUsageMetadataJsonConverter))]
public sealed record GeminiUsageMetadata
{
    /// <summary>Initializes Gemini token usage metadata.</summary>
    public GeminiUsageMetadata(
        int promptTokenCount,
        int candidatesTokenCount,
        int totalTokenCount,
        int thoughtsTokenCount = 0)
    {
        PromptTokenCount = promptTokenCount;
        CandidatesTokenCount = candidatesTokenCount;
        TotalTokenCount = totalTokenCount;
        ThoughtsTokenCount = thoughtsTokenCount;
    }

    /// <summary>Gets the prompt input token count.</summary>
    public int PromptTokenCount { get; init; }

    /// <summary>Gets the visible candidate output token count.</summary>
    public int CandidatesTokenCount { get; init; }

    /// <summary>Gets the total token count reported by the API.</summary>
    public int TotalTokenCount { get; init; }

    /// <summary>Gets the thinking token count billed alongside candidate tokens.</summary>
    public int ThoughtsTokenCount { get; init; }

    /// <summary>Gets the total output tokens billed by Google: visible candidates plus thoughts.</summary>
    public int BillableOutputTokenCount => CandidatesTokenCount + ThoughtsTokenCount;
}
