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
}
