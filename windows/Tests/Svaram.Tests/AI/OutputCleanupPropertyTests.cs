using System.Text;
using FsCheck.Xunit;
using Svaram.AI;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Property tests verifying ResponseParser, MarkdownSanitizer, OutputCleanup, ContentFidelityGuard, and GeminiStreamParser invariants.</summary>
public sealed class OutputCleanupPropertyTests
{
    private static readonly string[] AdversarialFragments =
    [
        "\0",
        "\uD800",
        "\uDC00",
        "नमस्ते",
        "తెలుగు",
        "e\u0301",
        "అప్\u200Cడేట్",
        "🚀",
        "👩\u200D🔬",
        "*",
        "**",
        "***",
        "`",
        "```",
        "/*",
        "*/",
        "- • ",
        ":-\n",
        "[SILENT]",
        "[ORIGINAL: ",
        "[DECISION: ",
        "\"original_transcript\":",
        "\"formatted_text\":",
        "\"decision\":",
        "\\u003c",
        "\\uD800",
        "\\n",
        "\\",
        "\"",
        "{",
        "}",
        "?key=AIzaSyTestSecret99",
    ];

    /// <summary>Verifies ResponseParser.ParseResponse and StripJSONArtifactsIfNeeded never throw and are deterministic on arbitrary, lone-surrogate, NUL, Unicode, and 8k inputs.</summary>
    [Property(MaxTest = 1000)]
    public void ResponseParserPropertyNeverThrowsAndIsDeterministic(string? raw, byte modeIndex, byte variant, bool makeLarge)
    {
        string input = BuildAdversarialString(raw, variant, makeLarge);
        OutputMode mode = OutputModeExtensions.AllCases[modeIndex % OutputModeExtensions.AllCases.Count];
        ActiveAppContext ctx = (variant & 1) == 0 ? ActiveAppContext.Empty : ActiveAppContext.Studio;

        SinglePassResult first = ResponseParser.ParseResponse(input, "TestApp", mode, ctx, input, (variant & 2) == 0 ? null : true);
        SinglePassResult second = ResponseParser.ParseResponse(input, "TestApp", mode, ctx, input, (variant & 2) == 0 ? null : true);

        Assert.Equal(first, second);
        Assert.NotNull(first.OriginalTranscript);
        Assert.NotNull(first.StructuredOutput);
        Assert.NotNull(first.ActionTag);
        Assert.NotNull(first.DisplayStatus);

        if (string.IsNullOrWhiteSpace(input))
        {
            Assert.Equal(string.Empty, first.OriginalTranscript);
            Assert.Equal(string.Empty, first.StructuredOutput);
            Assert.Equal(mode.GetTitle(), first.ActionTag);
            Assert.Equal(mode.GetCompletedStatusText(), first.DisplayStatus);
        }

        string stripped1 = ResponseParser.StripJSONArtifactsIfNeeded(input, allowMarkdownStars: (variant & 4) != 0);
        string stripped2 = ResponseParser.StripJSONArtifactsIfNeeded(input, allowMarkdownStars: (variant & 4) != 0);
        Assert.Equal(stripped1, stripped2);
    }

    /// <summary>Verifies MarkdownSanitizer never throws, is deterministic, and preserves identity when stars are allowed or absent.</summary>
    [Property(MaxTest = 1000)]
    public void MarkdownSanitizerPropertyNeverThrowsIsDeterministicAndPreservesInvariants(string? raw, byte variant, bool makeLarge)
    {
        string input = BuildAdversarialString(raw, variant, makeLarge);
        bool explicitCustom = (variant & 1) != 0;

        bool allow1 = MarkdownSanitizer.ShouldAllowMarkdownStars(ActiveAppContext.Empty, input, input, explicitCustom);
        bool allow2 = MarkdownSanitizer.ShouldAllowMarkdownStars(ActiveAppContext.Empty, input, input, explicitCustom);
        Assert.Equal(allow1, allow2);

        // AllowStars=true or inputs without '*' are exact identity for StripUnauthorizedMarkdownStars.
        Assert.Equal(input, MarkdownSanitizer.StripUnauthorizedMarkdownStars(input, allowMarkdownStars: true));
        if (!input.Contains('*', StringComparison.Ordinal))
        {
            Assert.Equal(input, MarkdownSanitizer.StripUnauthorizedMarkdownStars(input, allowMarkdownStars: false));
        }

        string stripped1 = MarkdownSanitizer.StripUnauthorizedMarkdownStars(input, allowMarkdownStars: false);
        string stripped2 = MarkdownSanitizer.StripUnauthorizedMarkdownStars(input, allowMarkdownStars: false);
        Assert.Equal(stripped1, stripped2);

        string norm1 = MarkdownSanitizer.NormalizeListMarkers(input);
        string norm2 = MarkdownSanitizer.NormalizeListMarkers(input);
        Assert.Equal(norm1, norm2);

        string clean1 = MarkdownSanitizer.SanitizeOutput(input, allowMarkdownStars: allow1);
        string clean2 = MarkdownSanitizer.SanitizeOutput(input, allowMarkdownStars: allow1);
        Assert.Equal(clean1, clean2);
        Assert.Equal(clean1.Trim(), clean1);

        // On inputs with no nested stars/artifacts/repeated bullets/silent tokens, SanitizeOutput is idempotent.
        if (!input.Contains('*')
            && !input.Contains("[ORIGINAL:", StringComparison.Ordinal)
            && !input.Contains("[DECISION:", StringComparison.Ordinal)
            && !input.Contains('•')
            && !input.Contains('·'))
        {
            Assert.Equal(clean1, MarkdownSanitizer.SanitizeOutput(clean1, allowMarkdownStars: allow1));
        }
    }

    /// <summary>Verifies OutputCleanup and ContentFidelityGuard never throw, are deterministic, and preserve Direct and trim invariants.</summary>
    [Property(MaxTest = 1000)]
    public void OutputCleanupAndFidelityGuardPropertiesNeverThrowAndAreDeterministic(string? raw, byte modeIndex, byte variant, bool makeLarge)
    {
        string input = BuildAdversarialString(raw, variant, makeLarge);
        OutputMode mode = OutputModeExtensions.AllCases[modeIndex % OutputModeExtensions.AllCases.Count];

        string final1 = OutputCleanup.SanitizeFinalOutput(input, mode, ActiveAppContext.Empty, string.Empty, null, input);
        string final2 = OutputCleanup.SanitizeFinalOutput(input, mode, ActiveAppContext.Empty, string.Empty, null, input);

        Assert.Equal(final1, final2);
        Assert.Equal(final1.Trim(), final1);

        // Plain Direct outputs without JSON artifact prefixes or [SILENT] are idempotent.
        if (mode == OutputMode.Direct
            && !final1.Contains('{', StringComparison.Ordinal)
            && !final1.Equals("[SILENT]", StringComparison.OrdinalIgnoreCase)
            && !final1.Equals("`[SILENT]`", StringComparison.Ordinal))
        {
            Assert.Equal(final1, OutputCleanup.SanitizeFinalOutput(final1, OutputMode.Direct, ActiveAppContext.Empty, string.Empty, null, input));
        }

        bool fallback1 = ContentFidelityGuard.ShouldFallBack(input, final1, mode);
        bool fallback2 = ContentFidelityGuard.ShouldFallBack(input, final1, mode);
        Assert.Equal(fallback1, fallback2);
        if (mode != OutputMode.SmartContextual)
        {
            Assert.False(fallback1);
        }
    }

    /// <summary>Verifies GeminiStreamParser never throws on arbitrary inputs, is deterministic, and RedactSecrets is idempotent.</summary>
    [Property(MaxTest = 1000)]
    public void StreamParserPropertyNeverThrowsAndRedactSecretsIsIdempotent(string? raw, byte variant, bool makeLarge)
    {
        string input = BuildAdversarialString(raw, variant, makeLarge);

        (string Text, string RawJoined, GeminiUsageMetadata? Usage) chunk1 = GeminiStreamParser.ParseCandidatesAndUsage(input);
        (string Text, string RawJoined, GeminiUsageMetadata? Usage) chunk2 = GeminiStreamParser.ParseCandidatesAndUsage(input);
        Assert.Equal(chunk1, chunk2);

        string? tag1 = GeminiStreamParser.ExtractCompletedDecisionTag(input);
        string? tag2 = GeminiStreamParser.ExtractCompletedDecisionTag(input);
        Assert.Equal(tag1, tag2);

        string? err1 = GeminiStreamParser.ExtractErrorMessage(input);
        string? err2 = GeminiStreamParser.ExtractErrorMessage(input);
        Assert.Equal(err1, err2);

        string redacted1 = GeminiStreamParser.RedactSecrets(input);
        string redacted2 = GeminiStreamParser.RedactSecrets(redacted1);
        Assert.Equal(redacted1, redacted2);
    }

    private static string BuildAdversarialString(string? raw, byte variant, bool makeLarge)
    {
        string baseText = raw ?? string.Empty;
        string fragA = AdversarialFragments[variant % AdversarialFragments.Length];
        string fragB = AdversarialFragments[(variant * 7 + 3) % AdversarialFragments.Length];
        string combined = (variant & 8) == 0 ? baseText : string.Concat(fragA, baseText, fragB);

        if (!makeLarge || combined.Length == 0)
        {
            return combined;
        }

        int targetLen = 8200;
        StringBuilder sb = new(targetLen + combined.Length);
        while (sb.Length < targetLen)
        {
            sb.Append(combined);
            sb.Append(fragB);
        }

        return sb.ToString();
    }
}
