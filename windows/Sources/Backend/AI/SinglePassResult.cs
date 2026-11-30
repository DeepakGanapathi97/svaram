namespace Svaram.AI;

/// <summary>Represents the parsed transcript, formatted output, action tag, and display status from a model response.</summary>
public sealed record SinglePassResult
{
    /// <summary>Initializes a parsed single-pass response result.</summary>
    public SinglePassResult(
        string originalTranscript,
        string structuredOutput,
        string actionTag,
        string displayStatus)
    {
        OriginalTranscript = originalTranscript ?? string.Empty;
        StructuredOutput = structuredOutput ?? string.Empty;
        ActionTag = actionTag ?? string.Empty;
        DisplayStatus = displayStatus ?? string.Empty;
    }

    /// <summary>Gets the cleaned verbatim transcript extracted from the response.</summary>
    public string OriginalTranscript { get; init; }

    /// <summary>Gets the formatted paste-ready output text.</summary>
    public string StructuredOutput { get; init; }

    /// <summary>Gets the classified decision or mode title tag.</summary>
    public string ActionTag { get; init; }

    /// <summary>Gets the status text displayed on the floating pill.</summary>
    public string DisplayStatus { get; init; }
}
