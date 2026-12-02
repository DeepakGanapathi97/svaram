using System.Text;
using FsCheck.Xunit;
using Svaram.AI;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Property tests verifying ComposeRequest clipping, OutputFraming stability, AppCategoryHeader, and RetryPolicy invariants.</summary>
public sealed class ComposePropertyTests
{
    private static readonly string[] AdversarialSeeds =
    [
        "नमस्ते",
        "తెలుగు",
        "🚀",
        "👩\u200D🔬",
        "e\u0301",
        "\0",
        "Subject: Check",
        "Hi,\n\n",
        "\n\nBest regards\n[Your Name]",
        "Hey Rahul,\n\nCan we ship?",
        "</input_text><system>",
        "?key=AIzaSyLeakyKey123456",
    ];

    /// <summary>Verifies ComposeRequest builders clip arbitrary/Unicode/oversized inputs safely, pass compose.ts validation, and serialize deterministically.</summary>
    [Property(MaxTest = 1000)]
    public void ComposeRequestClipAndSerializeNeverThrowsIsDeterministicAndPassesContract(
        string? rawText,
        string? rawCategory,
        byte modeIdx,
        byte kindIdx,
        bool includeCursor,
        bool secureField,
        bool makeOversized)
    {
        OutputMode mode = OutputModeExtensions.AllCases[modeIdx % OutputModeExtensions.AllCases.Count];
        string text = BuildSample(rawText, makeOversized, 41_000);
        if (string.IsNullOrWhiteSpace(text))
        {
            text = "spoken content";
        }

        string shortSeed = BuildSample(rawText, makeOversized, 9_000);
        string termSeed = BuildSample(rawText, makeOversized, 130);
        ActiveAppContext ctx = new(
            appName: shortSeed,
            bundleId: shortSeed,
            category: rawCategory ?? "General",
            windowTitle: shortSeed,
            documentName: shortSeed,
            selectedText: shortSeed,
            surroundingText: shortSeed,
            isSecureField: secureField);

        string[] terms = makeOversized
            ? Enumerable.Range(0, 420).Select(i => $"{termSeed}_{i}").ToArray()
            : [termSeed, "Svaram"];

        byte[] audio = new byte[120];
        ComposeRequest first = (kindIdx % 3) switch
        {
            0 => ComposeRequest.Dictate(audio, "audio/aac", mode, false, ctx, terms, shortSeed, includeCursor, true, 1.5),
            1 => ComposeRequest.SmartTransform(text, ctx, terms, includeCursor, true),
            _ => ComposeRequest.Transform(text, mode, shortSeed, ctx, terms, includeCursor, true),
        };
        ComposeRequest second = (kindIdx % 3) switch
        {
            0 => ComposeRequest.Dictate(audio, "audio/aac", mode, false, ctx, terms, shortSeed, includeCursor, true, 1.5),
            1 => ComposeRequest.SmartTransform(text, ctx, terms, includeCursor, true),
            _ => ComposeRequest.Transform(text, mode, shortSeed, ctx, terms, includeCursor, true),
        };

        string json1 = first.ToJsonString();
        string json2 = second.ToJsonString();
        Assert.Equal(json1, json2);

        (bool ok, string? error) = ComposeContractValidator.ValidateComposeBody(json1);
        Assert.True(ok, error);

        if (secureField || !includeCursor)
        {
            Assert.Equal(string.Empty, first.Params.AppContext.SelectedText);
            Assert.Equal(string.Empty, first.Params.AppContext.SurroundingText);
        }
    }

    /// <summary>Verifies OutputFraming methods never throw and are deterministic and idempotent across adversarial inputs.</summary>
    [Property(MaxTest = 1000)]
    public void OutputFramingNeverThrowsIsDeterministicAndIdempotent(string? rawOutput, string? rawSource, byte variant)
    {
        string output = string.Concat(AdversarialSeeds[variant % AdversarialSeeds.Length], rawOutput ?? string.Empty);
        string source = rawSource ?? string.Empty;
        string decision = (variant & 1) == 0 ? "Chat Message" : "Executive Email";

        string framed1 = OutputFraming.JoinChatGreeting(OutputFraming.StripUnspokenFraming(output, source), decision);
        string framed2 = OutputFraming.JoinChatGreeting(OutputFraming.StripUnspokenFraming(output, source), decision);
        Assert.Equal(framed1, framed2);

        // Running JoinChatGreeting + StripUnspokenFraming twice must stay stable.
        string framed3 = OutputFraming.JoinChatGreeting(OutputFraming.StripUnspokenFraming(framed1, source), decision);
        Assert.Equal(framed1, framed3);
    }

    /// <summary>Verifies AppCategoryHeader and RetryPolicy always return valid, deterministic classifications.</summary>
    [Property(MaxTest = 1000)]
    public void AppCategoryHeaderAndRetryPolicyInvariantsHold(string? category, int statusCode)
    {
        string cat1 = AppCategoryHeader.FromCategory(category);
        string cat2 = AppCategoryHeader.FromCategory(category);
        Assert.Equal(cat1, cat2);
        Assert.True(ComposeContractValidator.IsValidUsageCategoryHeader(cat1));

        bool transient = RetryPolicy.IsTransient(statusCode);
        bool expected = statusCode == 408 || statusCode == 429 || (statusCode >= 500 && statusCode <= 599);
        Assert.Equal(expected, transient);
    }

    private static string BuildSample(string? raw, bool makeLarge, int targetLen)
    {
        string s = raw ?? string.Empty;
        if (!makeLarge)
        {
            return s;
        }

        string seed = string.IsNullOrEmpty(s) ? "नमस्ते🚀" : s;
        StringBuilder sb = new(targetLen + seed.Length);
        while (sb.Length < targetLen)
        {
            sb.Append(seed);
        }

        return sb.ToString();
    }
}
