import Foundation
import SvaramModels

/// Smart Contextual restructures speech and must never collapse it. When a longer dictation
/// comes back at less than half its spoken length, the cleaned transcript is pasted instead.
public enum ContentFidelityGuard {
    /// Below this many spoken words a short answer is normal, so the guard stays off.
    public static let minimumTranscriptWords = 40
    /// Smallest share of spoken words the formatted output may keep.
    public static let minimumRetainedRatio = 0.5

    public static func shouldFallBack(transcript: String, formatted: String, mode: OutputMode) -> Bool {
        guard mode == .smartContextual else { return false }
        let spoken = wordCount(transcript)
        guard spoken >= minimumTranscriptWords else { return false }
        return Double(wordCount(formatted)) / Double(spoken) < minimumRetainedRatio
    }

    static func wordCount(_ text: String) -> Int {
        text.split(whereSeparator: { $0.isWhitespace || $0.isNewline }).count
    }
}
