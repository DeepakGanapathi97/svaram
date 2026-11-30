import Foundation
import SvaramModels

/// Usage telemetry persistence, legacy pricing recalibration, and summary aggregation.
public enum UsageStore {
    public static func usageFileURL(customStorageDirectory: URL?) -> URL {
        HistoryStore.storageDirectoryURL(custom: customStorageDirectory)
            .appendingPathComponent("usage.json")
    }

    public static func summarize(events: [UsageEvent]) -> UsageSummary {
        var totalSecs: Double = 0
        var totalTokens: Int = 0
        var totalWords: Int = 0
        var spokenWords: Int = 0
        var totalCost: Double = 0
        var polished = 0
        var direct = 0

        for e in events {
            totalSecs += e.audioDurationSeconds
            let audioTokens = GeminiPricingEstimator.estimateAudioTokens(durationSeconds: e.audioDurationSeconds)
            totalTokens += (audioTokens + e.inputTokens + e.outputTokens)
            totalWords += e.wordCount
            if e.audioDurationSeconds > 0 { spokenWords += e.wordCount }
            totalCost += e.estimatedCostUSD
            if e.isPolished {
                polished += 1
            } else {
                direct += 1
            }
        }

        return UsageSummary(
            audioDurationSeconds: totalSecs,
            totalTokens: totalTokens,
            totalWords: totalWords,
            spokenWords: spokenWords,
            estimatedCostUSD: totalCost,
            sessionCount: events.count,
            polishedCount: polished,
            directCount: direct
        )
    }

    public static func loadUsageHistory(from url: URL) -> (events: [UsageEvent], needsSave: Bool) {
        if let data = try? Data(contentsOf: url),
           let decoded = try? JSONDecoder().decode([UsageEvent].self, from: data) {
            var migrated = false
            let recalibrated: [UsageEvent] = decoded.map { event in
                let needsFix = (event.outputTokens == 0 && (event.wordCount > 0 || event.audioDurationSeconds > 0)) ||
                               (event.audioDurationSeconds >= 30 && event.estimatedCostUSD < 0.0005)
                guard needsFix else { return event }
                migrated = true
                let effectiveWords = max(1, event.wordCount > 0 ? event.wordCount : Int(round(event.audioDurationSeconds * 2.3)))
                let fixedOutTokens = event.outputTokens > 0 ? event.outputTokens : max(1, Int(round(Double(effectiveWords) * 1.3)))
                let fixedInTokens = event.inputTokens > 0 ? event.inputTokens : 120
                let newCost = GeminiPricingEstimator.calculateCost(
                    audioDurationSeconds: event.audioDurationSeconds,
                    inputTokens: fixedInTokens,
                    outputTokens: fixedOutTokens,
                    isPolished: event.isPolished
                )
                return UsageEvent(
                    id: event.id,
                    timestamp: event.timestamp,
                    audioDurationSeconds: event.audioDurationSeconds,
                    inputTokens: fixedInTokens,
                    outputTokens: fixedOutTokens,
                    wordCount: effectiveWords,
                    isPolished: event.isPolished,
                    modelSTT: GeminiModelInfo.transcriptionModelId,
                    modelRewriter: event.isPolished ? GeminiModelInfo.rewritingModelId : nil,
                    estimatedCostUSD: newCost
                )
            }
            return (recalibrated, migrated)
        }

        return (StarterSeedData.defaultStarterUsageEvents, true)
    }

    public static func save(_ events: [UsageEvent], to url: URL, queue: DispatchQueue) {
        queue.async {
            if let data = try? JSONEncoder().encode(events) {
                try? data.write(to: url, options: .atomic)
            }
        }
    }
}
