using Svaram.AI;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Verifies ContentFidelityGuard thresholds, mode gating, and Unicode word counting.</summary>
public sealed class ContentFidelityGuardTests
{
    /// <summary>Ports Swift fidelity guard behavior for Smart Contextual collapse vs short and non-Smart modes.</summary>
    [Fact]
    [Trait("Parity", "PipelineReliabilityTests.fidelityGuard")]
    public void FidelityGuardMatchesMacOS()
    {
        string eightyWords = MakeWords(80);

        Assert.True(ContentFidelityGuard.ShouldFallBack(eightyWords, "Is point1 ready?", OutputMode.SmartContextual));
        Assert.False(ContentFidelityGuard.ShouldFallBack(eightyWords, "Is point1 ready?", OutputMode.ShortForm));
        Assert.False(ContentFidelityGuard.ShouldFallBack(MakeWords(30), "Short", OutputMode.SmartContextual));
        Assert.False(ContentFidelityGuard.ShouldFallBack(eightyWords, MakeWords(45), OutputMode.SmartContextual));
    }

    /// <summary>Verifies exact word-count and ratio boundaries plus Unicode and empty inputs.</summary>
    [Fact]
    public void FidelityGuardBoundaryConditionsAndUnicode()
    {
        Assert.Equal(40, ContentFidelityGuard.MinimumTranscriptWords);
        Assert.Equal(0.5, ContentFidelityGuard.MinimumRetainedRatio);

        // 39 spoken words never falls back even if formatted is empty.
        Assert.False(ContentFidelityGuard.ShouldFallBack(null!, null!, OutputMode.SmartContextual));
        Assert.False(ContentFidelityGuard.ShouldFallBack(MakeWords(39), string.Empty, OutputMode.SmartContextual));

        // 40 spoken words: 20 words is exact 0.5 (kept), 19 words is 0.475 < 0.5 (falls back).
        string fortyWords = MakeWords(40);
        Assert.False(ContentFidelityGuard.ShouldFallBack(fortyWords, MakeWords(20), OutputMode.SmartContextual));
        Assert.True(ContentFidelityGuard.ShouldFallBack(fortyWords, MakeWords(19), OutputMode.SmartContextual));

        // Non-Smart modes never fall back.
        foreach (OutputMode mode in OutputModeExtensions.AllCases)
        {
            if (mode == OutputMode.SmartContextual)
            {
                continue;
            }

            Assert.False(ContentFidelityGuard.ShouldFallBack(fortyWords, string.Empty, mode));
        }

        // Hindi, Telugu, emoji, and combining marks count by whitespace separation.
        string fortyUnicodeWords = string.Join(" ", Enumerable.Repeat("नमस्ते తెలుగు 🚀 e\u0301", 10));
        Assert.False(ContentFidelityGuard.ShouldFallBack(fortyUnicodeWords, string.Join(" ", Enumerable.Repeat("शब्द", 20)), OutputMode.SmartContextual));
        Assert.True(ContentFidelityGuard.ShouldFallBack(fortyUnicodeWords, string.Join(" ", Enumerable.Repeat("शब्द", 19)), OutputMode.SmartContextual));
    }

    private static string MakeWords(int count) =>
        string.Join(" ", Enumerable.Range(1, count).Select(i => $"point{i}"));
}
