import Foundation

public enum HotkeyOption: String, CaseIterable, Codable, Identifiable, Sendable {
    case rightOption = "right_option"
    case leftOption = "left_option"
    case fnGlobe = "fn_globe"

    public var id: String { rawValue }

    public var displayName: String {
        switch self {
        case .rightOption: return "Right Option (⌥ Right)"
        case .leftOption: return "Left Option (⌥ Left)"
        case .fnGlobe: return "Fn / Globe"
        }
    }

    public var pillBadge: String {
        switch self {
        case .rightOption: return "⌥ Right"
        case .leftOption: return "⌥ Left"
        case .fnGlobe: return "Fn"
        }
    }

    public var usageHint: String {
        "Hold to speak and release to finish • Double-tap to lock hands-free"
    }
}

// MARK: - Floating Pill State Machine
public enum PillIndicatorState: Equatable, Sendable {
    case resting
    case listeningPTT
    case listeningLocked
    case processing(String)
    case completed(String)
    case error(String)
}

// MARK: - Appearance

/// Light or dark theme for the hub. `system` follows the macOS setting; the floating pill stays dark in every mode.
public enum AppearancePreference: String, CaseIterable, Identifiable, Sendable {
    case system
    case light
    case dark

    public var id: String { rawValue }

    public var title: String {
        switch self {
        case .system: return "System"
        case .light: return "Light"
        case .dark: return "Dark"
        }
    }

    public var svaramIconName: String {
        switch self {
        case .system: return "monitor"
        case .light: return "sun"
        case .dark: return "moon"
        }
    }
}

// MARK: - First-launch setup

public enum SetupStepID: String, CaseIterable, Sendable {
    case microphone
    case accessibility
    case shortcut
    case tryIt
}

public struct SetupStep: Identifiable, Equatable, Sendable {
    public let id: SetupStepID
    public let title: String
    public let detail: String
    public let isComplete: Bool

    public init(id: SetupStepID, title: String, detail: String, isComplete: Bool) {
        self.id = id
        self.title = title
        self.detail = detail
        self.isComplete = isComplete
    }
}

// MARK: - Top Bar & Navigation Tabs
public enum HubTab: String, CaseIterable, Identifiable, Sendable {
    case studio = "Studio"
    case transcripts = "Transcripts"
    case vocabulary = "Vocabulary"
    case preferences = "Preferences"
    case guide = "Setup"

    public var id: String { rawValue }

    public var topBarTitle: String { rawValue }

    public var svaramIconName: String {
        switch self {
        case .studio: return "mic"
        case .transcripts: return "history"
        case .vocabulary: return "book"
        case .preferences: return "sliders"
        case .guide: return "help"
        }
    }
}

// MARK: - History Auto-Expiration / Retention Timeline
public enum HistoryRetentionOption: String, CaseIterable, Codable, Identifiable, Sendable {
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
}
