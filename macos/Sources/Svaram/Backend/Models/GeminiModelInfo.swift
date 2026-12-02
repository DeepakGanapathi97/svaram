import Foundation

// MARK: - Gemini Model Catalog
public struct GeminiModelInfo: Identifiable, Codable, Hashable, Sendable {
    public static let defaultModelId = "gemini-3.5-flash-lite"
    public static let transcriptionModelId = "gemini-3.5-flash-lite"
    public static let rewritingModelId = "gemini-3.5-flash-lite"

    public var id: String { modelId }
    public let modelId: String
    public let displayName: String
    public let badge: String
    public let subtitle: String
    public let isRecommended: Bool

    public init(
        modelId: String,
        displayName: String,
        badge: String,
        subtitle: String,
        isRecommended: Bool
    ) {
        self.modelId = modelId
        self.displayName = displayName
        self.badge = badge
        self.subtitle = subtitle
        self.isRecommended = isRecommended
    }

    public static let builtInModels: [GeminiModelInfo] = [
        GeminiModelInfo(
            modelId: defaultModelId,
            displayName: "Gemini 3.5 Flash-Lite",
            badge: "Active",
            subtitle: "High-speed speech recognition and intelligent formatting",
            isRecommended: true
        )
    ]

    public static var sortedModels: [GeminiModelInfo] {
        builtInModels.sorted { lhs, rhs in
            if lhs.isRecommended != rhs.isRecommended {
                return lhs.isRecommended && !rhs.isRecommended
            }
            return false
        }
    }

    private static let nonAudioTranscriptionTokens: Set<String> = [
        "tts",
        "image",
        "embedding",
        "computer",
        "customtools",
        "robotics",
        "live",
        "native",
        "vision"
    ]

    /// Returns whether a Gemini API model ID supports speech-to-text audio input for dictation.
    public static func supportsAudioTranscription(
        _ modelId: String,
        supportedGenerationMethods: [String]? = nil
    ) -> Bool {
        let normalized = modelId
            .trimmingCharacters(in: .whitespacesAndNewlines)
            .replacingOccurrences(of: "models/", with: "")
            .lowercased()
        guard normalized.hasPrefix("gemini-") else {
            return false
        }
        if let methods = supportedGenerationMethods, !methods.contains("generateContent") {
            return false
        }
        let tokens = Set(normalized.split { $0 == "-" || $0 == "_" }.map(String.init))
        return tokens.isDisjoint(with: nonAudioTranscriptionTokens)
    }

    /// Returns whether the model ID refers to a dedicated STT-only transcription endpoint.
    public static func isTranscriptionOnlyModel(_ modelId: String) -> Bool {
        let normalized = modelId
            .trimmingCharacters(in: .whitespacesAndNewlines)
            .replacingOccurrences(of: "models/", with: "")
            .lowercased()
        let tokens = normalized.split { $0 == "-" || $0 == "_" }
        return tokens.contains("transcribe")
    }

    /// Formats a raw Gemini model ID (for example `gemini-3.5-flash-lite`) into a clean display label without hyphens.
    public static func displayName(for modelId: String) -> String {
        let stripped = modelId
            .trimmingCharacters(in: .whitespacesAndNewlines)
            .replacingOccurrences(of: "models/", with: "")
        let source = stripped.isEmpty ? defaultModelId : stripped
        let words = source.split { $0 == "-" || $0 == "_" || $0.isWhitespace }.map { raw -> String in
            let token = String(raw)
            let lower = token.lowercased()
            if lower == "stt" {
                return "STT"
            }
            guard let first = lower.first else { return token }
            return String(first).uppercased() + lower.dropFirst()
        }
        return words.joined(separator: " ")
    }
}
