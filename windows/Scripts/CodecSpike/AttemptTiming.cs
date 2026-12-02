namespace CodecSpike;

/// <summary>Captures wire-level byte counts and timing metrics for one HTTP compose attempt.</summary>
internal sealed class AttemptTiming
{
    public AttemptTiming(int attemptIndex, long jsonBodyBytes)
    {
        AttemptIndex = attemptIndex;
        JsonBodyBytes = jsonBodyBytes;
    }

    public int AttemptIndex { get; }
    public long JsonBodyBytes { get; }
    public double TtfbMs { get; set; }
    public double? TtftMs { get; set; }
    public double StreamEndMs { get; set; }
    public int HttpStatusCode { get; set; }
    public string? PromptVersion { get; set; }
    public bool SawSseToken { get; set; }
    public bool Completed { get; set; }
}
