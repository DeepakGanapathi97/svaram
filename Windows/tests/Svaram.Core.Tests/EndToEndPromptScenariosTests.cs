using Svaram.Core.Models;
using Svaram.Core.Services;
using Xunit;

namespace Svaram.Core.Tests;

public sealed class EndToEndPromptScenariosTests
{
    [Fact]
    public void ModeXAppContextMatrix_48PermutationsGenerateValidGroundedPrompts()
    {
        string[] apps = ["Antigravity", "Cursor", "Slack", "Microsoft Outlook", "Notepad", "Google Chrome"];
        Assert.Equal(8, OutputModeExtensions.AllModes.Count);

        int count = 0;
        foreach (OutputMode mode in OutputModeExtensions.AllModes)
        {
            foreach (string app in apps)
            {
                ActiveAppContext ctx = ActiveAppContext.Create(app, windowTitle: $"{app} Active Window");
                string sysPrompt = mode == OutputMode.SmartContextual
                    ? SmartPromptBuilder.BuildSystemInstruction(OutputMode.SmartContextual, skipPolishing: false, ctx, ["Svaram", "Windows"])
                    : GeminiService.BuildTextTransformSystemInstruction(mode, mode.DefaultPrompt(), ctx, ["Svaram", "Windows"]);

                Assert.False(string.IsNullOrWhiteSpace(sysPrompt));
                if (mode != OutputMode.Transcript)
                {
                    Assert.Contains("<target_context>", sysPrompt, StringComparison.Ordinal);
                }
                count++;
            }
        }

        Assert.Equal(48, count);
    }

    [Fact]
    public void SpeechDynamicsAndSequentialBilling_MatchGemini35FlashLitePricing()
    {
        // 60s fast talker (220 words) vs hesitant talker with gaps (50 words)
        int fastAudioTok = GeminiPricingEstimator.EstimateAudioTokens(60.0);
        Assert.Equal(1920, fastAudioTok); // 60 * 32 tokens/sec

        double fastUsd = GeminiPricingEstimator.CalculateCost(audioDurationSeconds: 60.0, inputTokens: 100, outputTokens: 286, isPolished: true);
        double slowUsd = GeminiPricingEstimator.CalculateCost(audioDurationSeconds: 60.0, inputTokens: 100, outputTokens: 65, isPolished: true);

        Assert.True(fastUsd > slowUsd);
        UsageSummary fastSummary = new() { EstimatedCostUsd = fastUsd };
        UsageSummary slowSummary = new() { EstimatedCostUsd = slowUsd };
        Assert.Equal("₹0.11", fastSummary.FormatCost(UsageCurrency.Inr, 86.50));
        Assert.Equal("₹0.07", slowSummary.FormatCost(UsageCurrency.Inr, 86.50));

        // Direct mode pill ordering vs CardPillOrder parity
        Assert.Equal(OutputMode.Transcript, OutputModeExtensions.AllModes[0]);
        Assert.Equal(OutputMode.SmartContextual, OutputModeExtensions.AllModes[1]);
        Assert.Equal(OutputMode.SmartContextual, OutputModeExtensions.CardPillOrder[0]);
        Assert.Equal(OutputMode.Polish, OutputModeExtensions.CardPillOrder[1]);
        Assert.Equal(OutputMode.Transcript, OutputModeExtensions.CardPillOrder[2]);
    }

    [Fact]
    public void PillStatusProgressionAndMultiAppDecisions_MatchE2ESpec()
    {
        var steps = new[]
        {
            (App: "Antigravity", Raw: "[DECISION: Structured Prompt]\nObjective: Implement audio padding.\nRequirements:\n- Trailing 0.25s tail.", Tag: "Structured Prompt", Icon: "✨"),
            (App: "Slack", Raw: "[DECISION: Chat Message]\nGood morning Ram! The Windows build is ready for QA.", Tag: "Chat Message", Icon: "💬"),
            (App: "Microsoft Outlook", Raw: "[DECISION: Executive Email]\nHi Team,\n\nAll tests are green.\n\nBest,\nDeepak", Tag: "Executive Email", Icon: "✉️"),
            (App: "Cursor", Raw: "[DECISION: Clean Question]\nWhere is CalculateCost located?", Tag: "Clean Question", Icon: "⚡")
        };

        foreach (var step in steps)
        {
            SinglePassResult parsed = SmartPromptBuilder.ParseResponse(step.Raw, step.App, OutputMode.SmartContextual);
            Assert.Equal(step.Tag, parsed.ActionTag);
            Assert.StartsWith(step.Icon, parsed.DisplayStatus, StringComparison.Ordinal);
            Assert.Contains(step.App, parsed.DisplayStatus, StringComparison.Ordinal);
            Assert.DoesNotContain("[DECISION:", parsed.StructuredOutput, StringComparison.Ordinal);
            Assert.DoesNotContain("**", parsed.StructuredOutput, StringComparison.Ordinal);
        }
    }
}
