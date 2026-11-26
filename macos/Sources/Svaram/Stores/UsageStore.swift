import Foundation

/// Usage telemetry persistence, legacy pricing recalibration, aggregation, and FX lookups.
public enum UsageStore {
    public static func usageFileURL(customStorageDirectory: URL?) -> URL {
        HistoryStore.storageDirectoryURL(custom: customStorageDirectory)
            .appendingPathComponent("usage.json")
    }

    public static func summarize(events: [UsageEvent]) -> UsageSummary {
        var totalSecs: Double = 0
        var totalTokens: Int = 0
        var totalWords: Int = 0
        var totalCost: Double = 0
        var polished = 0
        var direct = 0

        for e in events {
            totalSecs += e.audioDurationSeconds
            let audioTokens = GeminiPricingEstimator.estimateAudioTokens(durationSeconds: e.audioDurationSeconds)
            totalTokens += (audioTokens + e.inputTokens + e.outputTokens)
            totalWords += e.wordCount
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
                    modelSTT: GeminiService.transcriptionModelId,
                    modelRewriter: event.isPolished ? GeminiService.rewritingModelId : nil,
                    estimatedCostUSD: newCost
                )
            }
            return (recalibrated, migrated)
        }

        let sampleEvent1 = UsageEvent(
            timestamp: Date().addingTimeInterval(-120),
            audioDurationSeconds: 82,
            inputTokens: 160,
            outputTokens: 110,
            wordCount: 205,
            isPolished: true,
            modelSTT: GeminiService.transcriptionModelId,
            modelRewriter: GeminiService.rewritingModelId,
            estimatedCostUSD: GeminiPricingEstimator.calculateCost(audioDurationSeconds: 82, inputTokens: 160, outputTokens: 110, isPolished: true)
        )
        let sampleEvent2 = UsageEvent(
            timestamp: Date().addingTimeInterval(-600),
            audioDurationSeconds: 126,
            inputTokens: 140,
            outputTokens: 90,
            wordCount: 315,
            isPolished: true,
            modelSTT: GeminiService.transcriptionModelId,
            modelRewriter: GeminiService.rewritingModelId,
            estimatedCostUSD: GeminiPricingEstimator.calculateCost(audioDurationSeconds: 126, inputTokens: 140, outputTokens: 90, isPolished: true)
        )
        return ([sampleEvent1, sampleEvent2], true)
    }

    public static func save(_ events: [UsageEvent], to url: URL, queue: DispatchQueue) {
        queue.async {
            if let data = try? JSONEncoder().encode(events) {
                try? data.write(to: url, options: .atomic)
            }
        }
    }

    public static func fetchUSDToINRRate() async -> (rate: Double, source: String)? {
        if let url = URL(string: "https://open.er-api.com/v6/latest/USD"),
           let (data, response) = try? await URLSession.shared.data(from: url),
           let http = response as? HTTPURLResponse, http.statusCode == 200,
           let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
           let rates = json["rates"] as? [String: Any],
           let inr = rates["INR"] as? Double, inr > 0 {
            return (inr, "ExchangeRate-API")
        }

        if let url = URL(string: "https://api.frankfurter.dev/v1/latest?base=USD&symbols=INR"),
           let (data, response) = try? await URLSession.shared.data(from: url),
           let http = response as? HTTPURLResponse, http.statusCode == 200,
           let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
           let rates = json["rates"] as? [String: Any],
           let inr = rates["INR"] as? Double, inr > 0 {
            return (inr, "European Central Bank (ECB)")
        }

        return nil
    }
}
