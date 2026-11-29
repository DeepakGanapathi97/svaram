import Foundation
import SvaramModels

/// Atomic persistence, retention pruning, filtering, and showcase seeding for dictation history.
public enum HistoryStore {
    public static let hasSeededStarterHistoryKey = PreferencesKeys.hasSeededStarterHistory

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
        PreferencesKeys.migrateLegacyKeysIfNeeded(in: defaults)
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
        StarterSeedData.defaultStarterHistory
    }
}
