import Foundation
import AppKit
import Combine
import SvaramCore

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

    private let customFileURL: URL?

    private var historyFileURL: URL {
        if let custom = customFileURL {
            return custom
        }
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

    public init(fileURL: URL? = nil) {
        self.customFileURL = fileURL
        loadHistory()
    }

    public func loadHistory() {
        if let data = try? Data(contentsOf: historyFileURL), !data.isEmpty {
            // Migration: check if legacy plaintext JSON (starts with '['), decode and re-save encrypted
            let isPlaintext = data.first == 0x5B // '['
            if isPlaintext {
                if let decoded = try? JSONDecoder().decode([DictationRecord].self, from: data), !decoded.isEmpty {
                    self.history = decoded
                    saveHistory() // Re-save immediately as encrypted ciphertext
                    return
                }
            } else if let decrypted = try? HistoryEncryption.decrypt(data: data),
                      let decoded = try? JSONDecoder().decode([DictationRecord].self, from: decrypted),
                      !decoded.isEmpty {
                self.history = decoded
                return
            }
        }

        #if DEBUG
        // Seed initial starter examples only in DEBUG preview/test builds
        var sample1 = DictationRecord(
            timestamp: Date().addingTimeInterval(-120),
            durationSeconds: 82,
            activeMode: .polish,
            modelId: "",
            targetAppName: "Antigravity",
            originalTranscript: "run this in a loop and create a structured document helping me understand how this voice app actually works I want you to create a structured document explaining its architecture and let us build the native client",
            structuredOutput: "Run this in a loop and create a structured document explaining how this voice app actually works. Document its architecture and help build the native Svaram client.",
            latencyMs: 640
        )
        sample1.variants[OutputMode.structuredPrompt.rawValue] = """
        **Objective:** Build the native voice typing application called **Svaram**.

        **Context & Key Points:**
        - Document how it captures voice, active window context, and formats text without battery drain.
        - Build **Svaram** with the clean amber waveform aesthetic and token system.
        - Pre-configured with speech-to-text and smart contextual polishing.
        """
        sample1.variants[OutputMode.keyPoints.rawValue] = """
        • Document the native voice typing architecture.
        • Build the native macOS client named **Svaram**.
        • Dedicated speech-to-text with smart contextual polishing.
        """

        var sample2 = DictationRecord(
            timestamp: Date().addingTimeInterval(-600),
            durationSeconds: 126,
            activeMode: .polish,
            modelId: "",
            targetAppName: "Cursor",
            originalTranscript: "let us understand how this works end to end check how the audio pipeline operates and build the unit tests for all state transitions",
            structuredOutput: "Let's understand how this works end-to-end, inspect how the audio pipeline operates, and build unit tests for all state transitions.",
            latencyMs: 580
        )
        sample2.variants[OutputMode.structuredPrompt.rawValue] = """
        **Objective:** Inspect the audio pipeline and verify all state transitions.

        **Output Requirements:**
        - Verify audio duration and error handling across sessions.
        - Document the global hotkey, non-activating status pill, `AXUIElement` context reader, and `Cmd+V` paste synthesis.
        """

        self.history = [sample1, sample2]
        saveHistory()
        #else
        // BUG-06: Release builds start with completely clean unseeded history
        self.history = []
        #endif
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
            guard let jsonData = try? JSONEncoder().encode(snapshot) else { return }
            let encryptedData = (try? HistoryEncryption.encrypt(data: jsonData)) ?? jsonData
            try? encryptedData.write(to: url, options: .atomic)
        }
    }
}
