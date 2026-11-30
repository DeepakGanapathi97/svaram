import Foundation

// MARK: - Dictation History Record (Svaram Transcript Card Model)
public struct DictationRecord: Identifiable, Codable, Equatable, Sendable {
    public let id: UUID
    public let timestamp: Date
    public var durationSeconds: Double
    public var activeMode: OutputMode
    public let modelId: String
    public let targetAppName: String
    public var actionTag: String?
    public var targetBundleId: String
    public var targetAppCategory: String
    public var windowTitle: String
    public var documentName: String
    public var originalTranscript: String
    public var variants: [String: String]
    public var isShowingOriginal: Bool
    public let latencyMs: Int
    public var promptTokens: Int?
    public var candidateTokens: Int?
    public var estimatedCostUSD: Double?
    /// Milliseconds spent in each stage: encode, context, model, paste, total (from processing start).
    public var stageTimings: [String: Int]?

    public enum CodingKeys: String, CodingKey {
        case id, timestamp, durationSeconds, activeMode, modelId, targetAppName
        case actionTag, targetBundleId, targetAppCategory, windowTitle, documentName
        case originalTranscript, variants, isShowingOriginal, latencyMs
        case promptTokens, candidateTokens, estimatedCostUSD, stageTimings
    }

    public init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        self.id = try c.decode(UUID.self, forKey: .id)
        self.timestamp = try c.decode(Date.self, forKey: .timestamp)
        self.durationSeconds = try c.decode(Double.self, forKey: .durationSeconds)
        self.activeMode = try c.decode(OutputMode.self, forKey: .activeMode)
        self.modelId = try c.decode(String.self, forKey: .modelId)
        self.targetAppName = try c.decode(String.self, forKey: .targetAppName)
        self.actionTag = try c.decodeIfPresent(String.self, forKey: .actionTag)
        self.targetBundleId = try c.decodeIfPresent(String.self, forKey: .targetBundleId) ?? ""
        self.targetAppCategory = try c.decodeIfPresent(String.self, forKey: .targetAppCategory) ?? ""
        self.windowTitle = try c.decodeIfPresent(String.self, forKey: .windowTitle) ?? ""
        self.documentName = try c.decodeIfPresent(String.self, forKey: .documentName) ?? ""
        self.originalTranscript = try c.decode(String.self, forKey: .originalTranscript)
        self.variants = try c.decode([String: String].self, forKey: .variants)
        self.isShowingOriginal = try c.decode(Bool.self, forKey: .isShowingOriginal)
        self.latencyMs = try c.decode(Int.self, forKey: .latencyMs)
        self.promptTokens = try c.decodeIfPresent(Int.self, forKey: .promptTokens)
        self.candidateTokens = try c.decodeIfPresent(Int.self, forKey: .candidateTokens)
        self.estimatedCostUSD = try c.decodeIfPresent(Double.self, forKey: .estimatedCostUSD)
        self.stageTimings = try c.decodeIfPresent([String: Int].self, forKey: .stageTimings)
    }

    public init(
        id: UUID = UUID(),
        timestamp: Date = Date(),
        durationSeconds: Double,
        activeMode: OutputMode,
        modelId: String,
        targetAppName: String,
        actionTag: String? = nil,
        targetBundleId: String = "",
        targetAppCategory: String = "",
        windowTitle: String = "",
        documentName: String = "",
        originalTranscript: String,
        structuredOutput: String,
        isShowingOriginal: Bool = false,
        latencyMs: Int,
        promptTokens: Int? = nil,
        candidateTokens: Int? = nil,
        estimatedCostUSD: Double? = nil,
        stageTimings: [String: Int]? = nil
    ) {
        self.id = id
        self.timestamp = timestamp
        self.durationSeconds = durationSeconds
        self.activeMode = activeMode
        self.modelId = modelId
        self.targetAppName = targetAppName
        self.actionTag = actionTag
        self.targetBundleId = targetBundleId
        self.targetAppCategory = targetAppCategory
        self.windowTitle = windowTitle
        self.documentName = documentName
        self.originalTranscript = originalTranscript.isEmpty ? structuredOutput : originalTranscript
        self.variants = [activeMode.rawValue: structuredOutput]
        self.isShowingOriginal = isShowingOriginal
        self.latencyMs = latencyMs
        self.promptTokens = promptTokens
        self.candidateTokens = candidateTokens
        self.estimatedCostUSD = estimatedCostUSD
        self.stageTimings = stageTimings
    }

    public var targetAppContext: ActiveAppContext {
        if targetAppName.isEmpty && targetBundleId.isEmpty && windowTitle.isEmpty && documentName.isEmpty {
            return .empty
        }
        let resolvedCategory = targetAppCategory.isEmpty
            ? ActiveAppContext.categorize(bundleId: targetBundleId, appName: targetAppName)
            : targetAppCategory
        return ActiveAppContext(
            appName: targetAppName,
            bundleId: targetBundleId,
            category: resolvedCategory,
            windowTitle: windowTitle,
            documentName: documentName
        )
    }

    public var effectiveCostUSD: Double {
        if let cost = estimatedCostUSD, cost > 0 {
            return cost
        }
        let outTok = max(1, Int(round(Double(wordCount) * 1.3)))
        return GeminiPricingEstimator.calculateCost(
            audioDurationSeconds: durationSeconds,
            inputTokens: 120,
            outputTokens: outTok,
            isPolished: activeMode != .direct
        )
    }

    public func formattedCost(currency: UsageCurrency = .inr, usdToInrRate: Double = 86.50) -> String {
        GeminiPricingEstimator.formatCost(effectiveCostUSD, currency: currency, usdToInrRate: usdToInrRate)
    }

    public var totalTokens: Int {
        if let p = promptTokens, let c = candidateTokens {
            return p + c
        }
        let inToks = GeminiPricingEstimator.estimateAudioTokens(durationSeconds: durationSeconds) + 120
        let outToks = max(1, Int(round(Double(wordCount) * 1.3)))
        return inToks + outToks
    }

    public var formattedTokens: String {
        let total = totalTokens
        if total >= 1_000_000 {
            return String(format: "%.1fM tok", Double(total) / 1_000_000)
        } else if total >= 1_000 {
            return String(format: "%.1fk tok", Double(total) / 1_000)
        } else {
            return "\(total) tok"
        }
    }

    public var displayedText: String {
        if isShowingOriginal {
            return originalTranscript
        }
        return variants[activeMode.rawValue] ?? originalTranscript
    }

    public var wordCount: Int {
        displayedText.split { $0.isWhitespace || $0.isNewline }.count
    }

    public var spokenWordCount: Int {
        originalTranscript.split { $0.isWhitespace || $0.isNewline }.count
    }

    public var wordsPerMinute: Int {
        let count = spokenWordCount
        guard durationSeconds >= 1.0, count > 0 else { return 0 }
        let minutes = durationSeconds / 60.0
        return max(1, Int(round(Double(count) / minutes)))
    }

    public var formattedTimeAndDuration: String {
        let formatter = DateFormatter()
        formatter.dateFormat = "hh:mm a"
        let timeStr = formatter.string(from: timestamp)
        // Typed text that was only formatted has no recording, so no duration.
        guard durationSeconds > 0 else { return timeStr }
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
}
