import Foundation
import AppKit
import Combine

/// HistoryStore manages local dictation history, retention-based pruning, searching, and clipboard operations.
/// Conforms to Clean Code standards: < 400 lines, max 200 records in memory/disk.
@MainActor
public final class HistoryStore: ObservableObject {
    @Published public var history: [DictationRecord] = []
    @Published public var historySearchQuery: String = ""
    @Published public var transformingRecordId: UUID? = nil
    @Published public var copiedRecordId: UUID? = nil

    public var filteredHistory: [DictationRecord] {
        let q = historySearchQuery.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        guard !q.isEmpty else { return history }
        return history.filter { rec in
            rec.displayedText.lowercased().contains(q)
                || rec.originalTranscript.lowercased().contains(q)
                || rec.targetAppName.lowercased().contains(q)
        }
    }

    private var historyFileURL: URL {
        let appSupport = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first!
        let dir = appSupport.appendingPathComponent("Svaram", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        let newURL = dir.appendingPathComponent("history.json")

        // Migration from legacy Svara directory if present
        let legacyDir = appSupport.appendingPathComponent("Svara", isDirectory: true)
        let legacyURL = legacyDir.appendingPathComponent("history.json")
        if !FileManager.default.fileExists(atPath: newURL.path), FileManager.default.fileExists(atPath: legacyURL.path) {
            try? FileManager.default.copyItem(at: legacyURL, to: newURL)
        }
        return newURL
    }

    public init() {
        loadHistory()
    }

    public func loadHistory() {
        if let data = try? Data(contentsOf: historyFileURL),
           let decoded = try? JSONDecoder().decode([DictationRecord].self, from: data),
           !decoded.isEmpty {
            self.history = decoded
            return
        }

        // Seed initial starter examples
        var sample1 = DictationRecord(
            timestamp: Date().addingTimeInterval(-120),
            durationSeconds: 82,
            activeMode: .polish,
            modelId: "gemini-3.5-transcribe",
            targetAppName: "Antigravity",
            originalTranscript: "uh run this in a loop and create a structured document helping me understand how whisper flow actually works the app I showed in the downloads folder is the very famous whisper flow app I have already shared the idea behind it I want you to create a structured document helping me understand how that works and also let's build a similar app",
            structuredOutput: "Run this in a loop and create a structured document helping me understand how Wispr Flow actually works. The app I showed in the Downloads folder is the famous Wispr Flow app. I have already shared the idea behind it—create a structured document explaining its architecture, and let's build a native Gemini-powered clone called Svaram.",
            latencyMs: 640
        )
        sample1.variants[OutputMode.structuredPrompt.rawValue] = """
        **Objective:** Reverse-engineer Wispr Flow for macOS and build a native Gemini-powered clone called **Svaram**.

        **Context & Key Points:**
        - Analyze the `Flow-v1.6.1167.dmg` bundle in `~/Downloads` to document how it captures voice, active window context, and formats text without local LLM battery drain.
        - Build **Svaram** with the clean Google AI Edge Eloquent UI aesthetic.
        - Pre-configured with Gemini 3.5 Transcribe for speech-to-text and Gemini 3.5 Flash-Lite with minimal thinking for rewriting.
        """
        sample1.variants[OutputMode.keyPoints.rawValue] = """
        • Reverse-engineer Wispr Flow (`Flow-v1.6.1167.dmg`) and document its cloud vs. local macOS architecture.
        • Build a native macOS clone named **Svaram** modeled on the Google AI Edge Eloquent interface.
        • Built-in Gemini 3.5 Transcribe and Gemini 3.5 Flash-Lite with minimal thinking tokens.
        """

        var sample2 = DictationRecord(
            timestamp: Date().addingTimeInterval(-600),
            durationSeconds: 126,
            activeMode: .polish,
            modelId: "gemini-3.5-transcribe",
            targetAppName: "Cursor",
            originalTranscript: "in this downloads folder there is an app called flow v1.6 I want you to use reverse engineering skills to check how I can recreate the same app how it works and everything let's understand how this model actually works inside my macbook",
            structuredOutput: "In the Downloads folder, there is an app called Flow v1.6. Use reverse-engineering skills to inspect how I can recreate the same app, how it works end-to-end, and how its model pipeline operates on my MacBook.",
            latencyMs: 580
        )
        sample2.variants[OutputMode.structuredPrompt.rawValue] = """
        **Objective:** Inspect `Flow-v1.6.1167.dmg` using static binary & bundle reverse engineering and provide a complete recreation blueprint.

        **Output Requirements:**
        - Explain whether any speech or LLM model runs locally on the MacBook.
        - Document the global hotkey, non-activating status pill, `AXUIElement` context reader, and `Cmd+V` paste synthesis.
        """

        self.history = [sample1, sample2]
        saveHistory()
    }

    public func prependHistory(_ record: DictationRecord, retention: HistoryRetentionOption = .sevenDays) {
        purgeExpiredHistory(retention: retention)
        history.insert(record, at: 0)
        if history.count > 200 {
            history = Array(history.prefix(200))
        }
        saveHistory()
    }

    public func purgeExpiredHistory(retention: HistoryRetentionOption) {
        let now = Date()
        let cutoff = retention.maxAgeSeconds
        let beforeCount = history.count
        history.removeAll { rec in
            now.timeIntervalSince(rec.timestamp) > cutoff
        }
        if history.count != beforeCount {
            saveHistory()
        }
    }

    public func toggleShowOriginal(for recordId: UUID) {
        guard let idx = history.firstIndex(where: { $0.id == recordId }) else { return }
        history[idx].isShowingOriginal.toggle()
        saveHistory()
    }

    public func copyRecord(_ record: DictationRecord) {
        copyText(record.displayedText, recordId: record.id)
    }

    public func copyText(_ text: String, recordId: UUID) {
        NSPasteboard.general.clearContents()
        NSPasteboard.general.setString(text, forType: .string)
        copiedRecordId = recordId
        Task {
            try? await Task.sleep(nanoseconds: 1_500_000_000)
            if self.copiedRecordId == recordId {
                self.copiedRecordId = nil
            }
        }
    }

    public func deleteHistoryRecord(_ recordId: UUID) {
        history.removeAll { $0.id == recordId }
        saveHistory()
    }

    public func clearHistory() {
        history.removeAll()
        try? FileManager.default.removeItem(at: historyFileURL)
    }

    public func saveHistory() {
        let snapshot = history
        let url = historyFileURL
        Task.detached(priority: .utility) {
            if let data = try? JSONEncoder().encode(snapshot) {
                try? data.write(to: url, options: .atomic)
            }
        }
    }
}
