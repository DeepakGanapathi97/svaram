using Svaram.AI;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Verifies OutputCleanup.SanitizeFinalOutput parity across modes, explicit custom instructions, and edge inputs.</summary>
public sealed class OutputCleanupTests
{
    /// <summary>Verifies Direct mode preserves markdown stars while still stripping [SILENT] and truncated JSON artifacts.</summary>
    [Fact]
    public void DirectModePreservesStarsAndStripsSilentOrJsonArtifacts()
    {
        ActiveAppContext ctx = new("Cursor", "com.anysphere.cursor", "Code / IDE");

        Assert.Equal("**bold** and *italic*", OutputCleanup.SanitizeFinalOutput("  **bold** and *italic*  ", OutputMode.Direct, ctx));
        Assert.Equal(string.Empty, OutputCleanup.SanitizeFinalOutput("[SILENT]", OutputMode.Direct, ctx));
        Assert.Equal(string.Empty, OutputCleanup.SanitizeFinalOutput("  `[SILENT]`  ", OutputMode.Direct, ctx));
        Assert.Equal(
            "Recovered **bold**",
            OutputCleanup.SanitizeFinalOutput(
                "{\"original_transcript\":\"hi\",\"formatted_text\":\"Recovered **bold**",
                OutputMode.Direct,
                ctx));
    }

    /// <summary>Verifies explicit vs built-in custom instruction resolution and spoken markdown requests.</summary>
    [Fact]
    public void CustomInstructionExplicitOverrideAndSpokenMarkdownAreRespected()
    {
        ActiveAppContext ctx = new("Slack", "com.tinyspeck.slackmacgap", "Messaging / Chat");

        // Built-in default instruction does not authorize stars even if overridden to explicit=false.
        Assert.Equal(
            "Title: Body",
            OutputCleanup.SanitizeFinalOutput(
                "**Title:** Body",
                mode: OutputMode.Polish,
                appContext: ctx,
                customInstruction: OutputMode.Polish.GetDefaultSystemInstruction(),
                isCustomInstructionExplicit: null,
                spokenOrSourceText: "plain speech"));

        // Custom bold instruction with explicit=null detects non-built-in instruction as explicit.
        Assert.Equal(
            "**Title:** Body",
            OutputCleanup.SanitizeFinalOutput(
                "**Title:** Body",
                mode: OutputMode.Polish,
                appContext: ctx,
                customInstruction: "Always format section headers using **Title:** bold syntax.",
                isCustomInstructionExplicit: null,
                spokenOrSourceText: "plain speech"));

        // Explicit override false suppresses bold instruction.
        Assert.Equal(
            "Title: Body",
            OutputCleanup.SanitizeFinalOutput(
                "**Title:** Body",
                mode: OutputMode.Polish,
                appContext: ctx,
                customInstruction: "Always format section headers using **Title:** bold syntax.",
                isCustomInstructionExplicit: false,
                spokenOrSourceText: "plain speech"));

        // Explicit spoken request allows stars when custom instruction is empty.
        Assert.Equal(
            "**Summary:** Hello",
            OutputCleanup.SanitizeFinalOutput(
                "**Summary:** Hello",
                mode: OutputMode.SmartContextual,
                appContext: ctx,
                customInstruction: string.Empty,
                isCustomInstructionExplicit: false,
                spokenOrSourceText: "format it in markdown please"));
    }

    /// <summary>Verifies empty, Unicode, and 16k-character inputs in OutputCleanup.</summary>
    [Fact]
    public void EmptyUnicodeAndLargeInputsAreHandledCleanly()
    {
        Assert.Equal(string.Empty, OutputCleanup.SanitizeFinalOutput(string.Empty, OutputMode.SmartContextual));
        Assert.Equal(string.Empty, OutputCleanup.SanitizeFinalOutput(null!, OutputMode.SmartContextual, null, null!, null, null!));
        Assert.Equal(string.Empty, OutputCleanup.SanitizeFinalOutput(" \r\n\t ", OutputMode.SmartContextual));

        string unicodeLong = string.Concat(Enumerable.Repeat("नमस्ते తెలుగు **मुख्य** 🚀 e\u0301\n", 400));
        string expected = string.Concat(Enumerable.Repeat("नमस्ते తెలుగు मुख्य 🚀 e\u0301\n", 400)).Trim();
        Assert.Equal(expected, OutputCleanup.SanitizeFinalOutput(unicodeLong, OutputMode.SmartContextual));
    }
}
