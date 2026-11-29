import Foundation

/// Persists Studio's draft as plain text next to history, so it survives relaunches until cleared.
public enum StudioDraftStore {
    public static func draftFileURL(customStorageDirectory: URL?) -> URL {
        HistoryStore.storageDirectoryURL(custom: customStorageDirectory).appendingPathComponent("studio-draft.txt")
    }

    public static func load(from url: URL) -> String {
        (try? String(contentsOf: url, encoding: .utf8)) ?? ""
    }

    public static func save(_ text: String, to url: URL) {
        if text.isEmpty {
            try? FileManager.default.removeItem(at: url)
        } else {
            try? text.write(to: url, atomically: true, encoding: .utf8)
        }
    }
}
