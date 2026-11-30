import Foundation

// MARK: - Currency Preference & Exchange Rates
public enum UsageCurrency: String, CaseIterable, Codable, Identifiable, Sendable {
    case inr = "INR"
    case usd = "USD"

    public var id: String { rawValue }

    public var symbol: String {
        switch self {
        case .inr: return "₹"
        case .usd: return "$"
        }
    }

    public var code: String { rawValue }

    public var displayName: String {
        switch self {
        case .inr: return "₹ INR"
        case .usd: return "$ USD"
        }
    }

    public static func defaultCurrency() -> UsageCurrency {
        isDeviceInIndia ? .inr : .usd
    }

    public static var isDeviceInIndia: Bool {
        let region = Locale.current.region?.identifier ?? ""
        let currency = Locale.current.currency?.identifier ?? ""
        return region.uppercased() == "IN" || currency.uppercased() == "INR"
    }
}

// MARK: - Usage Event & Cost Estimation Models
public struct UsageEvent: Codable, Identifiable, Sendable {
    public var id: UUID
    public var timestamp: Date
    public var audioDurationSeconds: Double
    public var inputTokens: Int
    public var outputTokens: Int
    public var wordCount: Int
    public var isPolished: Bool
    public var modelSTT: String
    public var modelRewriter: String?
    public var estimatedCostUSD: Double

    public init(
        id: UUID = UUID(),
        timestamp: Date = Date(),
        audioDurationSeconds: Double = 0,
        inputTokens: Int = 0,
        outputTokens: Int = 0,
        wordCount: Int = 0,
        isPolished: Bool = false,
        modelSTT: String = GeminiModelInfo.defaultModelId,
        modelRewriter: String? = nil,
        estimatedCostUSD: Double = 0
    ) {
        self.id = id
        self.timestamp = timestamp
        self.audioDurationSeconds = audioDurationSeconds
        self.inputTokens = inputTokens
        self.outputTokens = outputTokens
        self.wordCount = wordCount
        self.isPolished = isPolished
        self.modelSTT = modelSTT
        self.modelRewriter = modelRewriter
        self.estimatedCostUSD = estimatedCostUSD
    }

    public init(from decoder: Decoder) throws {
        let container = try decoder.container(keyedBy: CodingKeys.self)
        id = try container.decodeIfPresent(UUID.self, forKey: .id) ?? UUID()
        timestamp = try container.decodeIfPresent(Date.self, forKey: .timestamp) ?? Date()
        audioDurationSeconds = try container.decodeIfPresent(Double.self, forKey: .audioDurationSeconds) ?? 0
        inputTokens = try container.decodeIfPresent(Int.self, forKey: .inputTokens) ?? 0
        outputTokens = try container.decodeIfPresent(Int.self, forKey: .outputTokens) ?? 0
        let decodedWords = try container.decodeIfPresent(Int.self, forKey: .wordCount) ?? 0
        if decodedWords > 0 {
            self.wordCount = decodedWords
        } else if audioDurationSeconds > 0 {
            self.wordCount = max(1, Int(round(audioDurationSeconds * 2.5)))
        } else {
            self.wordCount = 0
        }
        isPolished = try container.decodeIfPresent(Bool.self, forKey: .isPolished) ?? false
        modelSTT = try container.decodeIfPresent(String.self, forKey: .modelSTT) ?? GeminiModelInfo.defaultModelId
        modelRewriter = try container.decodeIfPresent(String.self, forKey: .modelRewriter)
        estimatedCostUSD = try container.decodeIfPresent(Double.self, forKey: .estimatedCostUSD) ?? 0
    }
}

public struct GeminiPricingEstimator: Sendable {
    // Official Google Gemini 3.5 Flash-Lite Single-Pass Multimodal Pricing:
    // Input tokens (Audio & Text): $0.30 / 1,000,000 tokens
    public static let costPerInputToken: Double = 0.30 / 1_000_000.0
    // Output tokens (Transcribed / Refined text): $2.50 / 1,000,000 tokens
    public static let costPerOutputToken: Double = 2.50 / 1_000_000.0

    // Legacy aliases preserved for backward compatibility
    public static let sttCostPerSecond: Double = 0.0
    public static let rewriterCostPerInputToken: Double = costPerInputToken
    public static let rewriterCostPerOutputToken: Double = costPerOutputToken

    public static func estimateAudioTokens(durationSeconds: Double) -> Int {
        max(0, Int(round(durationSeconds * 32.0)))
    }

    public static func estimateTextTokens(text: String) -> Int {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return 0 }
        return max(1, Int(ceil(Double(trimmed.count) / 3.8)))
    }

    public static func countWords(in text: String) -> Int {
        text.split { $0.isWhitespace || $0.isNewline }.count
    }

    public static func calculateCost(
        actualPromptTokens: Int? = nil,
        actualCandidateTokens: Int? = nil,
        audioDurationSeconds: Double = 0,
        inputTokens: Int = 0,
        outputTokens: Int = 0,
        isPolished: Bool = false
    ) -> Double {
        _ = isPolished
        let finalInputTokens: Int
        if let actualPrompt = actualPromptTokens, actualPrompt > 0 {
            finalInputTokens = actualPrompt
        } else {
            let audioTokens = estimateAudioTokens(durationSeconds: audioDurationSeconds)
            finalInputTokens = audioTokens + inputTokens
        }

        let finalOutputTokens: Int
        if let actualCandidate = actualCandidateTokens, actualCandidate > 0 {
            finalOutputTokens = actualCandidate
        } else {
            finalOutputTokens = max(1, outputTokens)
        }

        let inputCost = Double(finalInputTokens) * costPerInputToken
        let outputCost = Double(finalOutputTokens) * costPerOutputToken
        return inputCost + outputCost
    }

    public static func calculateCost(
        audioDurationSeconds: Double,
        inputTokens: Int,
        outputTokens: Int,
        isPolished: Bool
    ) -> Double {
        calculateCost(
            actualPromptTokens: nil,
            actualCandidateTokens: nil,
            audioDurationSeconds: audioDurationSeconds,
            inputTokens: inputTokens,
            outputTokens: outputTokens,
            isPolished: isPolished
        )
    }

    public static func formatCost(_ costUSD: Double, currency: UsageCurrency, usdToInrRate: Double) -> String {
        let amount = (currency == .inr) ? (costUSD * usdToInrRate) : costUSD
        let symbol = currency.symbol
        if amount <= 0.00001 {
            return "\(symbol)0.00"
        }
        if currency == .inr {
            return amount < 0.01 ? String(format: "%@%.3f", symbol, amount) : String(format: "%@%.2f", symbol, amount)
        }
        return amount < 0.01 ? String(format: "$%.3f", amount) : String(format: "$%.2f", amount)
    }
}

public struct UsageSummary: Sendable {
    public var audioDurationSeconds: Double
    public var totalTokens: Int
    public var totalWords: Int
    /// Words from dictations with audio; typed text that was only formatted has no speaking pace.
    public var spokenWords: Int
    public var estimatedCostUSD: Double
    public var sessionCount: Int
    public var polishedCount: Int
    public var directCount: Int

    public init(
        audioDurationSeconds: Double = 0,
        totalTokens: Int = 0,
        totalWords: Int = 0,
        spokenWords: Int? = nil,
        estimatedCostUSD: Double = 0,
        sessionCount: Int = 0,
        polishedCount: Int = 0,
        directCount: Int = 0
    ) {
        self.audioDurationSeconds = audioDurationSeconds
        self.totalTokens = totalTokens
        self.totalWords = totalWords
        self.spokenWords = spokenWords ?? totalWords
        self.estimatedCostUSD = estimatedCostUSD
        self.sessionCount = sessionCount
        self.polishedCount = polishedCount
        self.directCount = directCount
    }

    public var wordsPerMinute: Int {
        guard audioDurationSeconds >= 1.0, spokenWords > 0 else { return 0 }
        let minutes = audioDurationSeconds / 60.0
        return max(1, Int(round(Double(spokenWords) / minutes)))
    }

    public var formattedWPM: String {
        let w = wordsPerMinute
        return w > 0 ? "\(w) WPM" : "-- WPM"
    }

    public var formattedWords: String {
        if totalWords >= 1_000_000 {
            return String(format: "%.1fM words", Double(totalWords) / 1_000_000)
        } else if totalWords >= 10_000 {
            return String(format: "%.1fk words", Double(totalWords) / 1_000)
        } else if totalWords >= 1_000 {
            let formatter = NumberFormatter()
            formatter.numberStyle = .decimal
            let formatted = formatter.string(from: NSNumber(value: totalWords)) ?? "\(totalWords)"
            return "\(formatted) words"
        } else {
            return "\(totalWords) words"
        }
    }

    public var preciseWordsFormatted: String {
        let formatter = NumberFormatter()
        formatter.numberStyle = .decimal
        let formatted = formatter.string(from: NSNumber(value: totalWords)) ?? "\(totalWords)"
        return "\(formatted) words"
    }

    public var formattedDuration: String {
        let total = Int(audioDurationSeconds)
        let mins = total / 60
        let secs = total % 60
        return mins > 0 ? "\(mins)m \(secs)s" : "\(secs)s"
    }

    public func formattedCost(currency: UsageCurrency = .usd, usdToInrRate: Double = 86.50) -> String {
        GeminiPricingEstimator.formatCost(estimatedCostUSD, currency: currency, usdToInrRate: usdToInrRate)
    }

    public var formattedCost: String {
        formattedCost(currency: .usd, usdToInrRate: 1.0)
    }

    public var formattedTokens: String {
        if totalTokens >= 1_000_000 {
            return String(format: "%.1fM", Double(totalTokens) / 1_000_000)
        } else if totalTokens >= 1_000 {
            return String(format: "%.1fk", Double(totalTokens) / 1_000)
        } else {
            return "\(totalTokens)"
        }
    }
}
