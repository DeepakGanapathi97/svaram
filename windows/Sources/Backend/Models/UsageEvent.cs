using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Represents one persisted usage telemetry event for cost and pace tracking.</summary>
[JsonConverter(typeof(UsageEventJsonConverter))]
public sealed record UsageEvent
{
    /// <summary>Initializes a usage telemetry event.</summary>
    public UsageEvent(
        Guid? id = null,
        DateTimeOffset? timestamp = null,
        double audioDurationSeconds = 0,
        int inputTokens = 0,
        int outputTokens = 0,
        int wordCount = 0,
        bool isPolished = false,
        string modelStt = GeminiModelInfo.DefaultModelId,
        string? modelRewriter = null,
        double estimatedCostUsd = 0)
    {
        Id = id ?? Guid.NewGuid();
        Timestamp = timestamp ?? DateTimeOffset.UtcNow;
        AudioDurationSeconds = audioDurationSeconds;
        InputTokens = inputTokens;
        OutputTokens = outputTokens;
        WordCount = wordCount;
        IsPolished = isPolished;
        ModelStt = modelStt ?? GeminiModelInfo.DefaultModelId;
        ModelRewriter = modelRewriter;
        EstimatedCostUsd = estimatedCostUsd;
    }

    /// <summary>Creates a usage telemetry event using an injectable <see cref="TimeProvider"/>.</summary>
    public static UsageEvent Create(
        TimeProvider timeProvider,
        double audioDurationSeconds = 0,
        int inputTokens = 0,
        int outputTokens = 0,
        int wordCount = 0,
        bool isPolished = false,
        string modelStt = GeminiModelInfo.DefaultModelId,
        string? modelRewriter = null,
        double estimatedCostUsd = 0,
        Guid? id = null)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return new UsageEvent(
            id: id,
            timestamp: timeProvider.GetUtcNow(),
            audioDurationSeconds: audioDurationSeconds,
            inputTokens: inputTokens,
            outputTokens: outputTokens,
            wordCount: wordCount,
            isPolished: isPolished,
            modelStt: modelStt,
            modelRewriter: modelRewriter,
            estimatedCostUsd: estimatedCostUsd);
    }

    /// <summary>Gets the unique identifier for the usage event.</summary>
    public Guid Id { get; init; }

    /// <summary>Gets the UTC timestamp when the usage event occurred.</summary>
    public DateTimeOffset Timestamp { get; init; }

    /// <summary>Gets the recorded audio duration in seconds.</summary>
    public double AudioDurationSeconds { get; init; }

    /// <summary>Gets the input token count.</summary>
    public int InputTokens { get; init; }

    /// <summary>Gets the output token count.</summary>
    public int OutputTokens { get; init; }

    /// <summary>Gets the output word count.</summary>
    public int WordCount { get; init; }

    /// <summary>Gets a value indicating whether the session used a rewrite/polish mode.</summary>
    public bool IsPolished { get; init; }

    /// <summary>Gets the transcription model identifier.</summary>
    public string ModelStt { get; init; }

    /// <summary>Gets the optional rewriting model identifier.</summary>
    public string? ModelRewriter { get; init; }

    /// <summary>Gets the estimated cost in USD.</summary>
    public double EstimatedCostUsd { get; init; }
}
