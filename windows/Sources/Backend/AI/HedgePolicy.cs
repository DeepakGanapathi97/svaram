namespace Svaram.AI;

/// <summary>Defines backup hedging delays and upload-scaled stall deadlines for slow cloud responses.</summary>
// macOS: GeminiService.HedgePolicy
public sealed record HedgePolicy
{
    /// <summary>Initializes a hedging policy with token delay, completion grace, token speed, and stall deadline.</summary>
    public HedgePolicy(
        double firstTokenDelaySeconds,
        double completionGraceSeconds,
        double outputTokensPerSecond,
        double stallDeadlineSeconds = 8.0)
    {
        FirstTokenDelaySeconds = firstTokenDelaySeconds;
        CompletionGraceSeconds = completionGraceSeconds;
        OutputTokensPerSecond = outputTokensPerSecond;
        StallDeadlineSeconds = stallDeadlineSeconds;
    }

    /// <summary>Gets the delay in seconds before firing a backup request when no token has arrived.</summary>
    // macOS: GeminiService.HedgePolicy.firstTokenDelaySeconds
    public double FirstTokenDelaySeconds { get; init; }

    /// <summary>Gets the extra grace seconds after expected completion before firing a backup on a stalled stream.</summary>
    // macOS: GeminiService.HedgePolicy.completionGraceSeconds
    public double CompletionGraceSeconds { get; init; }

    /// <summary>Gets the expected output streaming speed in tokens per second.</summary>
    // macOS: GeminiService.HedgePolicy.outputTokensPerSecond
    public double OutputTokensPerSecond { get; init; }

    /// <summary>Gets the base stall deadline in seconds before both stalled requests are cancelled for a fresh retry.</summary>
    // macOS: GeminiService.HedgePolicy.stallDeadlineSeconds
    public double StallDeadlineSeconds { get; init; }

    /// <summary>Gets a value indicating whether hedged backup requests are enabled.</summary>
    // macOS: GeminiService.HedgePolicy.isEnabled
    public bool IsEnabled => FirstTokenDelaySeconds > 0;

    /// <summary>Gets the default hedging policy (2.5s first-token delay, 2.5s grace, 150 tok/s, 8s base stall).</summary>
    // macOS: GeminiService.HedgePolicy.default
    public static HedgePolicy Default { get; } = new(2.5, 2.5, 150.0, 8.0);

    /// <summary>Gets a policy with hedging disabled.</summary>
    // macOS: GeminiService.HedgePolicy.disabled
    public static HedgePolicy Disabled { get; } = new(0.0, 0.0, 150.0, 8.0);

    /// <summary>Computes the stall deadline scaled by upload size at roughly 800 kbps.</summary>
    // macOS: GeminiService.HedgePolicy.stallDeadline(uploadBytes:)
    public TimeSpan GetStallDeadline(int uploadBytes) =>
        TimeSpan.FromSeconds(StallDeadlineSeconds + (Math.Max(0, uploadBytes) / 100_000.0));
}
