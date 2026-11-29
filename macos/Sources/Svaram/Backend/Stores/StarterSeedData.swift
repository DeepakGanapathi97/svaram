import Foundation
import SvaramModels

/// Showcase starter fixtures seeded once on fresh installations.
public enum StarterSeedData {
    public static var defaultStarterHistory: [DictationRecord] {
        let now = Date()

        var item1 = DictationRecord(
            timestamp: now.addingTimeInterval(-180),
            durationSeconds: 18.5,
            activeMode: .structuredPrompt,
            modelId: GeminiModelInfo.transcriptionModelId,
            targetAppName: "Antigravity",
            actionTag: "Agent Spec",
            targetBundleId: "com.google.antigravity",
            targetAppCategory: "AI Assistant",
            originalTranscript: "in svaram ensure that the hands free shortcut quick dictation feature works seamlessly across macos and uses the single model gemini 3.5 flash lite pipeline",
            structuredOutput: """
            Role: Work as a Senior macOS Swift Engineer specializing in Accessibility and low-latency audio pipelines.

            Objective: Ensure Svaram's hands-free shortcut and Quick Dictation pipeline operate reliably across macOS on the single-model Gemini 3.5 Flash-Lite architecture.

            Requirements & Constraints:
            - Verify single-tap shortcut activation, cursor context capture, and direct ⌘V paste behavior without skipping rewrite modes.
            - Maintain low-latency speech formatting (`thinkingLevel: minimal`) and phonetic dictionary accuracy.

            Verification: Run `swift test` and validate live end-to-end dictation in an external IDE window.
            """,
            latencyMs: 720
        )
        item1.variants[OutputMode.polish.rawValue] = "In Svaram, ensure that the hands-free shortcut Quick Dictation feature works seamlessly across macOS and uses the single-model Gemini 3.5 Flash-Lite pipeline."
        item1.variants[OutputMode.keyPoints.rawValue] = """
        • Verify Svaram hands-free Quick Dictation shortcut on macOS.
        • Enforce single-model Gemini 3.5 Flash-Lite processing pipeline.
        • Guarantee low-latency direct auto-paste at the cursor.
        """

        var item2 = DictationRecord(
            timestamp: now.addingTimeInterval(-900),
            durationSeconds: 9.2,
            activeMode: .smartContextual,
            modelId: GeminiModelInfo.transcriptionModelId,
            targetAppName: "Slack",
            actionTag: "Chat Message",
            targetBundleId: "com.tinyspeck.slackmacgap",
            targetAppCategory: "Messaging / Chat",
            originalTranscript: "hey team i just tested svaram on macos with quick dictation and the gemini 3.5 flash lite response is super fast",
            structuredOutput: "Hey team, I just tested Svaram on macOS with Quick Dictation. The Gemini 3.5 Flash-Lite response is fast.",
            latencyMs: 510
        )
        item2.variants[OutputMode.polish.rawValue] = "Hey team, I just tested Svaram on macOS with Quick Dictation, and the Gemini 3.5 Flash-Lite response is super fast."

        var item3 = DictationRecord(
            timestamp: now.addingTimeInterval(-3600),
            durationSeconds: 22.0,
            activeMode: .formal,
            modelId: GeminiModelInfo.transcriptionModelId,
            targetAppName: "Mail",
            actionTag: "Executive Email",
            targetBundleId: "com.apple.mail",
            targetAppCategory: "Email",
            originalTranscript: "hi team please find the update on svaram we have enabled smart contextual dictation on macos using gemini 3.5 flash lite everything is running smoothly and ready for deployment best regards",
            structuredOutput: """
            Hi Team,

            Please find below the latest update regarding Svaram. We have successfully enabled Smart Contextual dictation across macOS using the Gemini 3.5 Flash-Lite pipeline.

            Everything is operating smoothly and is fully prepared for deployment.

            Best regards,
            """,
            latencyMs: 640
        )
        item3.variants[OutputMode.keyPoints.rawValue] = """
        • Svaram update: Smart Contextual dictation successfully enabled on macOS.
        • Powered by the Gemini 3.5 Flash-Lite pipeline with high accuracy.
        • System is validated and ready for production deployment.
        """

        let item4 = DictationRecord(
            timestamp: now.addingTimeInterval(-7200),
            durationSeconds: 6.5,
            activeMode: .direct,
            modelId: GeminiModelInfo.transcriptionModelId,
            targetAppName: "Cursor",
            actionTag: "Direct Transcript",
            targetBundleId: "com.anysphere.cursor",
            targetAppCategory: "Code / IDE",
            originalTranscript: "swift test && ./build_app.sh",
            structuredOutput: "swift test && ./build_app.sh",
            latencyMs: 380
        )

        var item5 = DictationRecord(
            timestamp: now.addingTimeInterval(-14400),
            durationSeconds: 14.0,
            activeMode: .polish,
            modelId: GeminiModelInfo.transcriptionModelId,
            targetAppName: "Notes",
            actionTag: "Polish",
            targetBundleId: "com.apple.Notes",
            targetAppCategory: "Notes / Docs",
            originalTranscript: "svaram transforms everyday speech into structured prompts using gemini 3.5 flash lite with zero local battery drain on macos",
            structuredOutput: "Svaram transforms everyday speech into structured prompts using Gemini 3.5 Flash-Lite, with zero local battery drain on macOS.",
            latencyMs: 590
        )
        item5.variants[OutputMode.structuredPrompt.rawValue] = """
        Objective: Explain how Svaram converts everyday speech into intent-adapted prompts on Gemini 3.5 Flash-Lite with zero local battery drain.

        Requirements & Constraints:
        - High-speed single-pass multimodal speech transcription and selective context formatting.
        - Ground prompts safely in active window and cursor context with zero local battery drain.
        """

        return [item1, item2, item3, item4, item5]
    }

    public static var defaultStarterUsageEvents: [UsageEvent] {
        let sampleEvent1 = UsageEvent(
            timestamp: Date().addingTimeInterval(-120),
            audioDurationSeconds: 82,
            inputTokens: 160,
            outputTokens: 110,
            wordCount: 205,
            isPolished: true,
            modelSTT: GeminiModelInfo.transcriptionModelId,
            modelRewriter: GeminiModelInfo.rewritingModelId,
            estimatedCostUSD: GeminiPricingEstimator.calculateCost(audioDurationSeconds: 82, inputTokens: 160, outputTokens: 110, isPolished: true)
        )
        let sampleEvent2 = UsageEvent(
            timestamp: Date().addingTimeInterval(-600),
            audioDurationSeconds: 126,
            inputTokens: 140,
            outputTokens: 90,
            wordCount: 315,
            isPolished: true,
            modelSTT: GeminiModelInfo.transcriptionModelId,
            modelRewriter: GeminiModelInfo.rewritingModelId,
            estimatedCostUSD: GeminiPricingEstimator.calculateCost(audioDurationSeconds: 126, inputTokens: 140, outputTokens: 90, isPolished: true)
        )
        return [sampleEvent1, sampleEvent2]
    }
}
