import Foundation

/// Atomic persistence, retention pruning, filtering, and showcase seeding for dictation history.
public enum HistoryStore {
    public static let hasSeededStarterHistoryKey = "svara.hasSeededStarterHistory"

    public static func storageDirectoryURL(custom customDir: URL?) -> URL {
        if let customDir {
            try? FileManager.default.createDirectory(at: customDir, withIntermediateDirectories: true)
            return customDir
        }
        let appSupport = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first!
        let dir = appSupport.appendingPathComponent("Svaram", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir
    }

    public static func historyFileURL(customStorageDirectory: URL?) -> URL {
        let dir = storageDirectoryURL(custom: customStorageDirectory)
        let newURL = dir.appendingPathComponent("history.json")
        if customStorageDirectory == nil {
            let appSupport = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first!
            let legacyURL = appSupport
                .appendingPathComponent("Svara", isDirectory: true)
                .appendingPathComponent("history.json")
            if !FileManager.default.fileExists(atPath: newURL.path),
               FileManager.default.fileExists(atPath: legacyURL.path) {
                try? FileManager.default.copyItem(at: legacyURL, to: newURL)
            }
        }
        return newURL
    }

    public static func loadHistory(
        from url: URL,
        defaults: UserDefaults
    ) -> (records: [DictationRecord], needsSave: Bool) {
        if FileManager.default.fileExists(atPath: url.path),
           let data = try? Data(contentsOf: url),
           let decoded = try? JSONDecoder().decode([DictationRecord].self, from: data) {
            defaults.set(true, forKey: hasSeededStarterHistoryKey)
            if decoded.isEmpty {
                return ([], false)
            }
            let valid = decoded.filter { rec in
                let txt = rec.variants[rec.activeMode.rawValue] ?? rec.originalTranscript
                let isRawJSON = txt.contains("\"original_transcript\":") || txt.contains("\"formatted_text\":")
                let hasBlacklisted = DictionaryStore.isBlacklistedTerm(txt)
                    || DictionaryStore.isBlacklistedTerm(rec.originalTranscript)
                return !isRawJSON && !hasBlacklisted && !txt.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
            }
            return (valid, valid.count != decoded.count)
        }

        if defaults.bool(forKey: hasSeededStarterHistoryKey) {
            return ([], true)
        }

        defaults.set(true, forKey: hasSeededStarterHistoryKey)
        return (defaultStarterHistory, true)
    }

    public static func save(_ records: [DictationRecord], to url: URL, queue: DispatchQueue) {
        queue.async {
            if let data = try? JSONEncoder().encode(records) {
                try? data.write(to: url, options: .atomic)
            }
        }
    }

    public static func filter(_ records: [DictationRecord], query: String) -> [DictationRecord] {
        let q = query.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        guard !q.isEmpty else { return records }
        return records.filter { rec in
            rec.displayedText.lowercased().contains(q)
                || rec.originalTranscript.lowercased().contains(q)
                || rec.targetAppName.lowercased().contains(q)
        }
    }

    public static var defaultStarterHistory: [DictationRecord] {
        let now = Date()

        var item1 = DictationRecord(
            timestamp: now.addingTimeInterval(-180),
            durationSeconds: 18.5,
            activeMode: .structuredPrompt,
            modelId: GeminiService.transcriptionModelId,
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

            Verification: Run `swift run SvaramUnitTests` and validate live end-to-end dictation in an external IDE window.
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
            modelId: GeminiService.transcriptionModelId,
            targetAppName: "Slack",
            actionTag: "Chat Message",
            targetBundleId: "com.tinyspeck.slackmacgap",
            targetAppCategory: "Messaging / Chat",
            originalTranscript: "hey team i just tested svaram on macos with quick dictation and the gemini 3.5 flash lite response is super fast",
            structuredOutput: "Hey team, I just tested Svaram on macOS with Quick Dictation. The Gemini 3.5 Flash-Lite response is super fast!",
            latencyMs: 510
        )
        item2.variants[OutputMode.polish.rawValue] = "Hey team, I just tested Svaram on macOS with Quick Dictation, and the Gemini 3.5 Flash-Lite response is super fast."

        var item3 = DictationRecord(
            timestamp: now.addingTimeInterval(-3600),
            durationSeconds: 22.0,
            activeMode: .formal,
            modelId: GeminiService.transcriptionModelId,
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
            modelId: GeminiService.transcriptionModelId,
            targetAppName: "Cursor",
            actionTag: "Direct Transcript",
            targetBundleId: "com.anysphere.cursor",
            targetAppCategory: "Code / IDE",
            originalTranscript: "swift test --filter SvaramUnitTests && ./build_app.sh",
            structuredOutput: "swift test --filter SvaramUnitTests && ./build_app.sh",
            latencyMs: 380
        )

        var item5 = DictationRecord(
            timestamp: now.addingTimeInterval(-14400),
            durationSeconds: 14.0,
            activeMode: .polish,
            modelId: GeminiService.transcriptionModelId,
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
}
