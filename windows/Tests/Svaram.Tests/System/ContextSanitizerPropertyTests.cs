using FsCheck.Xunit;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.SystemServices;

/// <summary>Property tests verifying ContextSanitizer never throws, is deterministic, and enforces core invariants.</summary>
public sealed class ContextSanitizerPropertyTests
{
    private static readonly string[] AdversarialTokens =
    [
        "\0",
        "\uD800",
        "नमस्ते",
        "తెలుగు",
        "क्ष",
        "e\u0301",
        "👩‍🔬",
        "🇮🇳",
        "\r\n\t  ",
        "https://example.com/a/b?token=1#frag",
        "file:///Users/dev/my%20app/Main.cs",
        @"C:\Users\Dev\App.cs",
    ];

    /// <summary>Verifies all ContextSanitizer functions never throw, return non-null, and are deterministic across arbitrary inputs.</summary>
    [Property(MaxTest = 1000)]
    public void SanitizersNeverThrowAreDeterministicAndHoldInvariants(
        string? raw,
        byte variant,
        int intA,
        int intB,
        bool useNullLocation)
    {
        string frag = AdversarialTokens[variant % AdversarialTokens.Length];
        string input = (variant & 16) == 0 ? (raw ?? string.Empty) : string.Concat(frag, raw ?? string.Empty, frag);
        int maxLen = Math.Clamp(Math.Abs(intA == int.MinValue ? 0 : intA) % 300, 1, 300);

        string title1 = ContextSanitizer.SanitizeWindowTitle(input, maxLen);
        string title2 = ContextSanitizer.SanitizeWindowTitle(input, maxLen);
        Assert.Equal(title1, title2);
        Assert.Equal(title1.Trim(), title1);
        Assert.DoesNotContain('\n', title1);
        Assert.DoesNotContain('\r', title1);
        Assert.DoesNotContain('\t', title1);

        string doc1 = ContextSanitizer.SanitizeDocumentName(input);
        string doc2 = ContextSanitizer.SanitizeDocumentName(input);
        Assert.Equal(doc1, doc2);
        Assert.Equal(doc1.Trim(), doc1);

        string sel1 = ContextSanitizer.CapSelectedText(input, maxLen);
        string sel2 = ContextSanitizer.CapSelectedText(input, maxLen);
        Assert.Equal(sel1, sel2);
        Assert.Equal(sel1.Trim(), sel1);

        int? loc = useNullLocation ? null : intA;
        int? len = useNullLocation ? null : intB;
        string sur1 = ContextSanitizer.ExtractBalancedSurroundingText(input, loc, len, 40, 30, 100);
        string sur2 = ContextSanitizer.ExtractBalancedSurroundingText(input, loc, len, 40, 30, 100);
        Assert.Equal(sur1, sur2);

        bool sec1 = ContextSanitizer.IsSecureSubrole(input, raw);
        bool sec2 = ContextSanitizer.IsSecureSubrole(input, raw);
        Assert.Equal(sec1, sec2);
    }
}
