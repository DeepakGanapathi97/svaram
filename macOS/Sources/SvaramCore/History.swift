// macOS/Sources/SvaramCore/History.swift
// History models, retention rules, and WPM metrics

import Foundation

public struct DictationRecord: Identifiable, Codable, Equatable {
    public let id: UUID
    public let timestamp: Date
    public let durationSeconds: Double
    public var activeMode: OutputMode
    public let modelId: String
    public let targetAppName: String
    public var originalTranscript: String
    public var variants: [String: String]
    public var isShowingOriginal: Bool
    public let latencyMs: Int

    public var displayedText: String {
        if isShowingOriginal {
            return originalTranscript
        }
        return variants[activeMode.rawValue] ?? originalTranscript
    }

    public var wordCount: Int {
        calculateWordCount(displayedText)
    }

    public var wordsPerMinute: Int {
        calculateWordsPerMinute(wordCount: wordCount, durationSeconds: durationSeconds)
    }

    public var formattedTimeAndDuration: String {
        let formatter = DateFormatter()
        formatter.dateFormat = "hh:mm a"
        let timeStr = formatter.string(from: timestamp)
        let totalSecs = max(1, Int(round(durationSeconds)))
        let mins = totalSecs / 60
        let secs = totalSecs % 60
        let durStr = String(format: "%02d:%02d", mins, secs)
        return "\(timeStr) | \(durStr)"
    }

    public var daySectionHeader: String {
        let formatter = DateFormatter()
        formatter.dateFormat = "EEE, MMM d, yyyy"
        return formatter.string(from: timestamp)
    }

    public init(
        id: UUID = UUID(),
        timestamp: Date = Date(),
        durationSeconds: Double,
        activeMode: OutputMode,
        modelId: String = "hosted-route",
        targetAppName: String,
        originalTranscript: String,
        structuredOutput: String,
        isShowingOriginal: Bool = false,
        latencyMs: Int
    ) {
        self.id = id
        self.timestamp = timestamp
        self.durationSeconds = durationSeconds
        self.activeMode = activeMode
        self.modelId = modelId
        self.targetAppName = targetAppName
        self.originalTranscript = originalTranscript.isEmpty ? structuredOutput : originalTranscript
        self.variants = [activeMode.rawValue: structuredOutput]
        self.isShowingOriginal = isShowingOriginal
        self.latencyMs = latencyMs
    }
}

public enum HistoryRetentionOption: String, CaseIterable, Codable, Identifiable {
    case thirtyDays = "30_days"
    case sevenDays = "7_days"
    case twentyFourHours = "24_hours"
    case oneHour = "1_hour"

    public var id: String { rawValue }

    public var displayName: String {
        switch self {
        case .thirtyDays: return "30 Days"
        case .sevenDays: return "7 Days"
        case .twentyFourHours: return "24 Hours"
        case .oneHour: return "1 Hour"
        }
    }

    public var maxAgeSeconds: TimeInterval {
        switch self {
        case .thirtyDays: return 30 * 24 * 3600
        case .sevenDays: return 7 * 24 * 3600
        case .twentyFourHours: return 24 * 3600
        case .oneHour: return 3600
        }
    }

    public var summaryDescription: String {
        switch self {
        case .thirtyDays:
            return "Recorded prompts older than 30 days are automatically deleted at recurring intervals to keep memory light."
        case .sevenDays:
            return "Recorded prompts older than 7 days are automatically deleted at recurring intervals to keep memory light."
        case .twentyFourHours:
            return "Recorded prompts older than 24 hours are automatically deleted at recurring intervals to keep memory light."
        case .oneHour:
            return "Recorded prompts older than 1 hour are automatically deleted at recurring intervals to keep memory light."
        }
    }

    public func shouldRetain(recordTimestamp: Date, now: Date = Date()) -> Bool {
        let age = now.timeIntervalSince(recordTimestamp)
        return age <= maxAgeSeconds
    }
}

public func calculateWordCount(_ text: String) -> Int {
    text.split { $0.isWhitespace || $0.isNewline }.count
}

public func calculateWordsPerMinute(wordCount: Int, durationSeconds: Double) -> Int {
    guard durationSeconds >= 1.0, wordCount > 0 else { return 0 }
    let minutes = durationSeconds / 60.0
    return max(1, Int(round(Double(wordCount) / minutes)))
}
