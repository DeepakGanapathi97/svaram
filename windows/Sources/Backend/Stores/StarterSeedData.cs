using Svaram.Models;

namespace Svaram.Stores;

/// <summary>Produces showcase starter history and usage events seeded once on fresh installations.</summary>
public static class StarterSeedData
{
    /// <summary>Creates the five showcase starter history records anchored to the supplied clock.</summary>
    // macOS: StarterSeedData.defaultStarterHistory
    public static IReadOnlyList<DictationRecord> CreateDefaultStarterHistory(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        DateTimeOffset now = timeProvider.GetUtcNow();

        DictationRecord item1 = DictationRecord.Create(
            durationSeconds: 18.5,
            activeMode: OutputMode.StructuredPrompt,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "Antigravity",
            actionTag: "Agent Spec",
            targetBundleId: "com.google.antigravity",
            targetAppCategory: "AI Assistant",
            originalTranscript: "in svaram ensure that the hands free shortcut quick dictation feature works seamlessly across macos and uses the single model gemini 3.5 flash lite pipeline",
            structuredOutput: NormalizeLf("""
                Role: Work as a Senior macOS Swift Engineer specializing in Accessibility and low-latency audio pipelines.

                Objective: Ensure Svaram's hands-free shortcut and Quick Dictation pipeline operate reliably across macOS on the single-model Gemini 3.5 Flash-Lite architecture.

                Requirements & Constraints:
                - Verify single-tap shortcut activation, cursor context capture, and direct ⌘V paste behavior without skipping rewrite modes.
                - Maintain low-latency speech formatting (`thinkingLevel: minimal`) and phonetic dictionary accuracy.

                Verification: Run `swift test` and validate live end-to-end dictation in an external IDE window.
                """),
            latencyMs: 720,
            timestamp: now.AddSeconds(-180))
            .WithVariant(
                OutputMode.Polish,
                "In Svaram, ensure that the hands-free shortcut Quick Dictation feature works seamlessly across macOS and uses the single-model Gemini 3.5 Flash-Lite pipeline.")
            .WithVariant(
                OutputMode.KeyPoints,
                NormalizeLf("""
                    • Verify Svaram hands-free Quick Dictation shortcut on macOS.
                    • Enforce single-model Gemini 3.5 Flash-Lite processing pipeline.
                    • Guarantee low-latency direct auto-paste at the cursor.
                    """));

        DictationRecord item2 = DictationRecord.Create(
            durationSeconds: 9.2,
            activeMode: OutputMode.SmartContextual,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "Slack",
            actionTag: "Chat Message",
            targetBundleId: "com.tinyspeck.slackmacgap",
            targetAppCategory: "Messaging / Chat",
            originalTranscript: "hey team i just tested svaram on macos with quick dictation and the gemini 3.5 flash lite response is super fast",
            structuredOutput: "Hey team, I just tested Svaram on macOS with Quick Dictation. The Gemini 3.5 Flash-Lite response is fast.",
            latencyMs: 510,
            timestamp: now.AddSeconds(-900))
            .WithVariant(
                OutputMode.Polish,
                "Hey team, I just tested Svaram on macOS with Quick Dictation, and the Gemini 3.5 Flash-Lite response is super fast.");

        DictationRecord item3 = DictationRecord.Create(
            durationSeconds: 22.0,
            activeMode: OutputMode.Formal,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "Mail",
            actionTag: "Executive Email",
            targetBundleId: "com.apple.mail",
            targetAppCategory: "Email",
            originalTranscript: "hi team please find the update on svaram we have enabled smart contextual dictation on macos using gemini 3.5 flash lite everything is running smoothly and ready for deployment best regards",
            structuredOutput: NormalizeLf("""
                Hi Team,

                Please find below the latest update regarding Svaram. We have successfully enabled Smart Contextual dictation across macOS using the Gemini 3.5 Flash-Lite pipeline.

                Everything is operating smoothly and is fully prepared for deployment.

                Best regards,
                """),
            latencyMs: 640,
            timestamp: now.AddSeconds(-3600))
            .WithVariant(
                OutputMode.KeyPoints,
                NormalizeLf("""
                    • Svaram update: Smart Contextual dictation successfully enabled on macOS.
                    • Powered by the Gemini 3.5 Flash-Lite pipeline with high accuracy.
                    • System is validated and ready for production deployment.
                    """));

        DictationRecord item4 = DictationRecord.Create(
            durationSeconds: 6.5,
            activeMode: OutputMode.Direct,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "Cursor",
            actionTag: "Direct Transcript",
            targetBundleId: "com.anysphere.cursor",
            targetAppCategory: "Code / IDE",
            originalTranscript: "swift test && ./build_app.sh",
            structuredOutput: "swift test && ./build_app.sh",
            latencyMs: 380,
            timestamp: now.AddSeconds(-7200));

        DictationRecord item5 = DictationRecord.Create(
            durationSeconds: 14.0,
            activeMode: OutputMode.Polish,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "Notes",
            actionTag: "Polish",
            targetBundleId: "com.apple.Notes",
            targetAppCategory: "Notes / Docs",
            originalTranscript: "svaram transforms everyday speech into structured prompts using gemini 3.5 flash lite with zero local battery drain on macos",
            structuredOutput: "Svaram transforms everyday speech into structured prompts using Gemini 3.5 Flash-Lite, with zero local battery drain on macOS.",
            latencyMs: 590,
            timestamp: now.AddSeconds(-14400))
            .WithVariant(
                OutputMode.StructuredPrompt,
                NormalizeLf("""
                    Objective: Explain how Svaram converts everyday speech into intent-adapted prompts on Gemini 3.5 Flash-Lite with zero local battery drain.

                    Requirements & Constraints:
                    - High-speed single-pass multimodal speech transcription and selective context formatting.
                    - Ground prompts safely in active window and cursor context with zero local battery drain.
                    """));

        return [item1, item2, item3, item4, item5];
    }

    /// <summary>Creates the two showcase starter usage events anchored to the supplied clock.</summary>
    // macOS: StarterSeedData.defaultStarterUsageEvents
    public static IReadOnlyList<UsageEvent> CreateDefaultStarterUsageEvents(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        DateTimeOffset now = timeProvider.GetUtcNow();

        UsageEvent sampleEvent1 = new(
            timestamp: now.AddSeconds(-120),
            audioDurationSeconds: 82,
            inputTokens: 160,
            outputTokens: 110,
            wordCount: 205,
            isPolished: true,
            modelStt: GeminiModelInfo.TranscriptionModelId,
            modelRewriter: GeminiModelInfo.RewritingModelId,
            estimatedCostUsd: GeminiPricingEstimator.CalculateCost(
                audioDurationSeconds: 82,
                inputTokens: 160,
                outputTokens: 110));

        UsageEvent sampleEvent2 = new(
            timestamp: now.AddSeconds(-600),
            audioDurationSeconds: 126,
            inputTokens: 140,
            outputTokens: 90,
            wordCount: 315,
            isPolished: true,
            modelStt: GeminiModelInfo.TranscriptionModelId,
            modelRewriter: GeminiModelInfo.RewritingModelId,
            estimatedCostUsd: GeminiPricingEstimator.CalculateCost(
                audioDurationSeconds: 126,
                inputTokens: 140,
                outputTokens: 90));

        return [sampleEvent1, sampleEvent2];
    }

    private static string NormalizeLf(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal);
}
