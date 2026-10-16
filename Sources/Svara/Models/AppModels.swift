import Foundation

// MARK: - Gemini Model Catalog
public struct GeminiModelInfo: Identifiable, Codable, Hashable {
    public var id: String { modelId }
    public let modelId: String
    public let displayName: String
    public let badge: String
    public let subtitle: String
    public let isRecommended: Bool

    public static let builtInModels: [GeminiModelInfo] = [
        GeminiModelInfo(
            modelId: "gemini-3.8-flash",
            displayName: "Gemini 3.8 Flash",
            badge: "Recommended",
            subtitle: "Best balance of speed, audio understanding, and structured prompt engineering",
            isRecommended: true
        ),
        GeminiModelInfo(
            modelId: "gemini-3.5-flash-lite",
            displayName: "Gemini 3.5 Flash-Lite",
            badge: "Ultra-Fast",
            subtitle: "Lowest latency & lowest cost 3.5 model for instant voice-to-prompt",
            isRecommended: false
        ),
        GeminiModelInfo(
            modelId: "gemini-3.1-flash-lite",
            displayName: "Gemini 3.1 Flash-Lite",
            badge: "Lightweight",
            subtitle: "High-frequency, super lightweight model for rapid dictation",
            isRecommended: false
        ),
        GeminiModelInfo(
            modelId: "gemini-3.5-transcribe",
            displayName: "Gemini 3.5 Transcribe",
            badge: "Speech-to-Text",
            subtitle: "Dedicated speech-to-text model with smart filler-word removal",
            isRecommended: false
        ),
        GeminiModelInfo(
            modelId: "gemini-4-argon",
            displayName: "Gemini 4 Argon",
            badge: "Max Reasoning",
            subtitle: "Most powerful reasoning model for turning complex monologues into deep specs",
            isRecommended: false
        )
    ]
}

// MARK: - Output / Transform Modes (Google Eloquent Pills + Wispr Flow Prompt Engineer)
public enum OutputMode: String, CaseIterable, Codable, Identifiable {
    case structuredPrompt = "structured_prompt"
    case polish = "polish"
    case keyPoints = "key_points"
    case formal = "formal"
    case short = "short"
    case long = "long"

    public var id: String { rawValue }

    public var title: String {
        switch self {
        case .structuredPrompt: return "Structured Prompt"
        case .polish: return "Polish"
        case .keyPoints: return "Key points"
        case .formal: return "Formal"
        case .short: return "Short"
        case .long: return "Long"
        }
    }

    public var shortLabel: String {
        switch self {
        case .structuredPrompt: return "Prompt"
        case .polish: return "Polish"
        case .keyPoints: return "Key points"
        case .formal: return "Formal"
        case .short: return "Short"
        case .long: return "Long"
        }
    }

    public var iconName: String {
        switch self {
        case .structuredPrompt: return "sparkles.rectangle.stack.fill"
        case .polish: return "wand.and.stars"
        case .keyPoints: return "list.bullet.indent"
        case .formal: return "briefcase.fill"
        case .short: return "arrow.down.right.and.arrow.up.left"
        case .long: return "text.alignleft"
        }
    }

    public var summary: String {
        switch self {
        case .structuredPrompt:
            return "Converts messy spoken thoughts into a structured AI prompt (Objective, Context, Requirements, Output Format)."
        case .polish:
            return "Cleans up spoken dictation by removing filler words, resolving self-corrections, and improving flow."
        case .keyPoints:
            return "Distills spoken thoughts into crisp, high-signal bulleted key points."
        case .formal:
            return "Rewrites your spoken message in a polished, professional, executive tone."
        case .short:
            return "Condenses what you said into its shortest, punchiest version without losing meaning."
        case .long:
            return "Expands brief spoken thoughts into a comprehensive, well-structured paragraph or specification."
        }
    }

    public var defaultSystemInstruction: String {
        switch self {
        case .structuredPrompt:
            return """
            You are Svara's Prompt Engineer engine (inspired by Wispr Flow).
            Convert the user's spoken audio or transcript—which may include rambling thoughts, filler words, or mid-sentence self-corrections—into a clean, structured, high-signal AI prompt ready to paste into an LLM or coding assistant.

            Rules:
            1. Output ONLY the final structured prompt—never include conversational filler like "Here is your prompt:".
            2. Resolve any spoken self-corrections ("use React, wait no Next.js" -> Next.js).
            3. Structure clearly based on complexity:
               - For concise requests:
                 **Objective:** <clear goal>
                 **Context & Key Points:**
                 - <bulleted details>
                 **Output Requirements:** <constraints, format, or tone>
               - For detailed technical specs, use sections: **Title**, **Role & Stance**, **Task**, **Context**, **Requirements & Constraints**, and **Output Format** (omitting unused sections).
            """

        case .polish:
            return """
            You are Svara's Smart Polish dictation engine.
            Clean up the user's spoken audio or transcript into natural, well-written prose ready to paste at their cursor:
            1. Remove filler words (um, uh, like, you know) and resolve spoken self-corrections.
            2. Make more concise while preserving every detail and the speaker's natural voice.
            3. Reword slightly for clarity and add paragraph/list structure where appropriate.
            4. Output ONLY the polished text—never answer questions or add commentary.
            """

        case .keyPoints:
            return """
            You are Svara's Key Points extractor.
            Convert the user's spoken audio or transcript into a clean, structured list of bulleted key points (`• ` or `- `).
            Strip all filler words, resolve self-corrections, group related ideas logically, and output ONLY the bulleted key points.
            """

        case .formal:
            return """
            You are Svara's Formal transform engine.
            Rewrite the user's spoken audio or transcript into a polished, professional, articulate, and respectful tone suitable for executive communication, official emails, or documentation.
            Output ONLY the rewritten formal text.
            """

        case .short:
            return """
            You are Svara's Short transform engine.
            Condense the user's spoken audio or transcript into the most concise, direct, high-signal version possible while preserving the core message and action items.
            Output ONLY the condensed text.
            """

        case .long:
            return """
            You are Svara's Long transform engine.
            Expand the user's spoken audio or transcript into a thorough, well-structured, articulate multi-sentence or multi-paragraph text that fully develops each point mentioned by the speaker.
            Output ONLY the expanded text.
            """
        }
    }
}

// MARK: - Global Hotkey Options
public enum HotkeyOption: String, CaseIterable, Codable, Identifiable {
    case rightOption = "right_option"
    case fnGlobe = "fn_globe"
    case optionSpace = "option_space"
    case controlSpace = "control_space"

    public var id: String { rawValue }

    public var displayName: String {
        switch self {
        case .rightOption: return "Right Option (⌥)"
        case .fnGlobe: return "Fn / Globe (🌐)"
        case .optionSpace: return "Option + Space (⌥Space)"
        case .controlSpace: return "Control + Space (⌃Space)"
        }
    }

    public var pillBadge: String {
        switch self {
        case .rightOption: return "Right ⌥"
        case .fnGlobe: return "Fn 🌐"
        case .optionSpace: return "⌥ Space"
        case .controlSpace: return "⌃ Space"
        }
    }

    public var usageHint: String {
        switch self {
        case .rightOption, .fnGlobe:
            return "Hold to talk & release to paste • Tap quickly to lock hands-free"
        case .optionSpace, .controlSpace:
            return "Hold to talk & release to paste • Tap quickly to toggle hands-free"
        }
    }
}

// MARK: - Floating Pill State Machine
public enum PillIndicatorState: Equatable {
    case resting
    case listeningPTT
    case listeningLocked
    case processing(String)
    case completed(String)
    case error(String)
}

// MARK: - Active Window & Accessibility Context
public struct ActiveAppContext: Codable, Equatable {
    public var appName: String
    public var bundleId: String
    public var category: String
    public var selectedText: String
    public var surroundingText: String
    public var processIdentifier: Int32

    public static let empty = ActiveAppContext(
        appName: "Mac",
        bundleId: "",
        category: "General",
        selectedText: "",
        surroundingText: "",
        processIdentifier: 0
    )

    public static func categorize(bundleId: String, appName: String) -> String {
        let lower = (bundleId + " " + appName).lowercased()
        if lower.contains("cursor") || lower.contains("vscode") || lower.contains("windsurf") || lower.contains("xcode") || lower.contains("terminal") || lower.contains("iterm") || lower.contains("warp") {
            return "Code / IDE"
        } else if lower.contains("chatgpt") || lower.contains("claude") || lower.contains("antigravity") || lower.contains("gemini") {
            return "AI Assistant"
        } else if lower.contains("mail") || lower.contains("outlook") || lower.contains("superhuman") || lower.contains("mimestream") {
            return "Email"
        } else if lower.contains("slack") || lower.contains("discord") || lower.contains("teams") || lower.contains("messages") || lower.contains("whatsapp") || lower.contains("telegram") {
            return "Messaging / Chat"
        } else if lower.contains("notion") || lower.contains("obsidian") || lower.contains("notes") {
            return "Notes / Docs"
        }
        return "General"
    }
}

// MARK: - Dictation History Record (Matches Google AI Edge Eloquent Card Design)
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
        displayedText.split { $0.isWhitespace || $0.isNewline }.count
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
        modelId: String,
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

// MARK: - Sidebar Navigation Tabs (Matching Google AI Edge Eloquent Screenshot)
public enum HubTab: String, CaseIterable, Identifiable {
    case record = "Record"
    case history = "History"
    case dictionaries = "Dictionaries"
    case settings = "Settings"
    case howItWorks = "How It Works"

    public var id: String { rawValue }

    public var icon: String {
        switch self {
        case .record: return "mic"
        case .history: return "clock.arrow.circlepath"
        case .dictionaries: return "book"
        case .settings: return "gearshape"
        case .howItWorks: return "questionmark.circle"
        }
    }
}
