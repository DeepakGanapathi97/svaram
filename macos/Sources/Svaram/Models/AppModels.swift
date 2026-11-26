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
            modelId: "gemini-3.5-flash-lite",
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

// MARK: - Output / Transform Modes (Svaram Output Mode Matrix)
public enum OutputMode: String, CaseIterable, Codable, Identifiable, Sendable {
    case direct = "direct"
    case smartContextual = "smart_contextual"
    case structuredPrompt = "structured_prompt"
    case polish = "polish"
    case keyPoints = "key_points"
    case formal = "formal"
    case short = "short"
    case long = "long"

    public var id: String { rawValue }

    public var title: String {
        switch self {
        case .direct: return "Direct Transcript"
        case .smartContextual: return "Smart Contextual"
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
        case .direct: return "Direct"
        case .smartContextual: return "Smart"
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
        case .direct: return "waveform"
        case .smartContextual: return "sparkles"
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
        case .direct:
            return "Exact verbatim speech-to-text with zero AI modifications. Maximum speed and lowest latency."
        case .smartContextual:
            return "Dynamically selects conversion structure and specialist role framing only when your immediate query and app context require it."
        case .structuredPrompt:
            return "Shapes spoken thoughts into an execution-ready prompt—clean direct prose for simple tasks, or grounded specs with selective Role framing for complex ones."
        case .polish:
            return "Cleans spoken dictation by eliminating fillers and stutters, resolving self-corrections, preserving technical casing, and tightening prose."
        case .keyPoints:
            return "Distills spoken thoughts into crisp, high-signal bulleted takeaways with exact identifiers, constraints, and action items."
        case .formal:
            return "Rewrites your spoken message into clear, authoritative, context-aware professional prose without empty corporate filler."
        case .short:
            return "Compresses what you said into its densest high-signal form while keeping exact metrics, constraints, and technical terms."
        case .long:
            return "Expands spoken thoughts into a thorough, well-structured brief or narrative grounded only in what you raised."
        }
    }

    public var processingStatusText: String {
        switch self {
        case .direct: return "Transcribing audio"
        case .smartContextual: return "Formatting for context"
        case .structuredPrompt: return "Structuring prompt"
        case .polish: return "Polishing text"
        case .keyPoints: return "Extracting key points"
        case .formal: return "Formalizing tone"
        case .short: return "Condensing text"
        case .long: return "Expanding text"
        }
    }

    public var completedStatusText: String {
        switch self {
        case .direct: return "Transcript pasted!"
        case .smartContextual: return "Smart adapted & pasted!"
        case .structuredPrompt: return "Prompt pasted!"
        case .polish: return "Polished & pasted!"
        case .keyPoints: return "Key points pasted!"
        case .formal: return "Formal text pasted!"
        case .short: return "Summary pasted!"
        case .long: return "Expanded text pasted!"
        }
    }

    public var copiedStatusText: String {
        switch self {
        case .direct: return "Transcript copied!"
        case .smartContextual: return "Smart adapted & copied!"
        case .structuredPrompt: return "Prompt copied!"
        case .polish: return "Polished & copied!"
        case .keyPoints: return "Key points copied!"
        case .formal: return "Formal text copied!"
        case .short: return "Summary copied!"
        case .long: return "Expanded text copied!"
        }
    }

    public var defaultSystemInstruction: String {
        switch self {
        case .smartContextual:
            return """
            Choose the leanest effective conversion technique (Clean Question, Agent Directive, Debug Brief, Code Review, Agent Spec, Chat Message, Executive Email, Structured Notes, or Polished Speech), resolve self-corrections, keep <target_context> symbols exact, omit Role: boilerplate unless warranted, emit zero markdown stars (`*`/`**`), and return ONLY JSON with keys "decision", "original_transcript", and "formatted_text".
            """

        case .direct:
            return """
            Output the accurate spoken transcript directly without polishing or modifications.
            """

        case .structuredPrompt:
            return """
            Convert speech into a grounded, execution-ready AI prompt matched to complexity:
            1. Simple asks/commands: crisp direct prose without headers.
            2. Multi-constraint specs: plain labels (`Objective:`, `Constraints:`, `-` bullets, `Verification:`). Add `Role: Work as ...` ONLY when explicitly spoken or warranted by deep specialist/architecture scope.
            3. Resolve self-corrections, keep explicit negative constraints ("do NOT..."), ground deictics/casing in <target_context>, never invent facts, and emit zero `*` or `**` stars unless requested. Output ONLY the prompt.
            """

        case .polish:
            return """
            Clean speech into natural, clear paste-ready prose while preserving the speaker's authentic voice and every concrete detail:
            1. Resolve self-corrections and strip fillers/stutters.
            2. Fix grammar/punctuation and recover <target_context>/dictionary casing without adding fluff or buzzwords.
            3. Use `-` bullets for lists (zero `*`/`**` stars unless requested). Output ONLY polished text.
            """

        case .keyPoints:
            return """
            Distill speech into scannable, high-signal points grouped logically:
            1. Format lines as `• Topic: <concise takeaway>` preserving <target_context> symbols, owners, dates, numbers, and non-goals.
            2. Resolve self-corrections, omit filler or fabricated points, and avoid `*`/`**` markdown stars. Output ONLY the bullet list.
            """

        case .formal:
            return """
            Rewrite speech into clear, authoritative, courteous professional prose for leadership, stakeholders, or clients:
            1. Preserve every commitment, date, metric, and technical detail; include `Subject:` only if indicated.
            2. Respect any spoken role/viewpoint ("reply as...") cleanly without inventing facts, buzzwords, or sign-offs, and use zero `*`/`**` markdown stars. Output ONLY the message.
            """

        case .short:
            return """
            Compress speech into its densest crisp form retaining 100% of core intent, actions, constraints, deadlines, and exact <target_context> symbols. Resolve self-corrections, zero `*`/`**` stars, output ONLY condensed text.
            """

        case .long:
            return """
            Expand brief spoken points into a cohesive multi-paragraph explanation or brief grounded strictly in spoken facts and <target_context>:
            1. Develop rationale, edge cases, and flow cleanly without inventing metrics, APIs, or dates.
            2. Resolve self-corrections and use plain section labels or `-` bullets (zero `*`/`**` stars). Output ONLY expanded text.
            """
        }
    }
}

// MARK: - Structured Prompt Format Presets (Configurable in Settings)
public enum PromptStructurePreset: String, CaseIterable, Codable, Identifiable {
    case standardSpec = "standard_spec"
    case directNoHeaders = "direct_no_headers"
    case roleTaskConstraints = "role_task_constraints"
    case fullTechnicalSpec = "full_technical_spec"
    case customTemplate = "custom_template"

    public var id: String { rawValue }

    public var title: String {
        switch self {
        case .standardSpec:
            return "Adaptive Spec (Goal • Constraints • Done • Selective Role)"
        case .directNoHeaders:
            return "Direct Prompt (Zero Headers)"
        case .roleTaskConstraints:
            return "Explicit Persona (Work as User / Expert)"
        case .fullTechnicalSpec:
            return "Deep Engineering Spec (Context • Plan • Verification)"
        case .customTemplate:
            return "Custom Prompt Structure"
        }
    }

    public var badge: String {
        switch self {
        case .standardSpec: return "Default"
        case .directNoHeaders: return "Clean Prose"
        case .roleTaskConstraints: return "Persona"
        case .fullTechnicalSpec: return "Deep Spec"
        case .customTemplate: return "Custom"
        }
    }

    public var subtitle: String {
        switch self {
        case .standardSpec:
            return "Adapts structure to complexity: direct prose for simple asks, Goal/Constraints/Done for builds, and Role only when warranted."
        case .directNoHeaders:
            return "Produces a sharp, execution-ready AI prompt in clean prose without section headers or markdown stars."
        case .roleTaskConstraints:
            return "Explicit persona-first preset: leads with a Work-as role/viewpoint, task, grounded constraints, and verification."
        case .fullTechnicalSpec:
            return "Senior engineering agent spec with root context, non-goals, implementation plan, and test verification."
        case .customTemplate:
            return "Use your own custom section headings and prompt structuring instructions below."
        }
    }

    public var previewExample: String {
        switch self {
        case .standardSpec:
            return "Objective: ...\nConstraints:\n- ...\nVerification: ... (adds Role: only when needed)"
        case .directNoHeaders:
            return "Update SmartPromptBuilder.swift to infer dynamic agent personas and run swift run SvaramUnitTests to verify..."
        case .roleTaskConstraints:
            return "Role: Work as this user / Staff Security Reviewer\nTask: ...\nContext & Constraints:\n- ...\nVerification & Output: ..."
        case .fullTechnicalSpec:
            return "Title: ...\nRole & Stance: ...\nScope & Non-Goals: ...\nImplementation Plan:\n1. ...\nVerification: ..."
        case .customTemplate:
            return "Uses your custom system instruction defined in the editor below."
        }
    }

    public var systemInstruction: String {
        switch self {
        case .standardSpec:
            return OutputMode.structuredPrompt.defaultSystemInstruction

        case .directNoHeaders:
            return """
            Convert speech into a sharp, execution-ready prompt in clean prose without category headers (`Objective:`, `Context:`) or markdown `*`/`**` stars (use compact `-` bullets only when listing multiple requirements aids clarity). Resolve self-corrections, keep negative constraints, recover <target_context> casing, and weave any spoken viewpoint naturally into the opening sentence. Output ONLY the prompt.
            """

        case .roleTaskConstraints:
            return """
            Convert speech into a persona-anchored prompt using plain labels (omit unused):
            Role: Work as <explicitly requested user/perspective from speech + <target_context>, or best-fit domain specialist>
            Task: <concise outcome requested>
            Context & Constraints:
            - <grounded refs, edge cases, non-goals ("do NOT...")>
            Verification & Output: <validation & deliverable format>
            Resolve self-corrections, recover <target_context> casing, never invent facts, zero `*`/`**` stars. Output ONLY the prompt.
            """

        case .fullTechnicalSpec:
            return """
            Convert speech into an execution-grade engineering specification using plain labels:
            Title: <concise title>
            Role & Stance: Work as <calibrated specialist mindset>
            Objective & Grounded Context: <problem, files/symbols from <target_context>, intent>
            Scope & Non-Goals: <constraints and exclusions>
            Requirements & Implementation Plan:
            1. <numbered technical steps preserving every nuance>
            Verification & Acceptance Criteria: <tests, edge cases, definition of done>
            Resolve self-corrections, keep <target_context> casing, zero `*`/`**` stars. Output ONLY the spec.
            """

        case .customTemplate:
            return OutputMode.structuredPrompt.defaultSystemInstruction
        }
    }
}

// MARK: - Contextual Style Presets for Each Dictation Mode
public struct ModeStylePreset: Identifiable, Codable, Equatable {
    public let id: String
    public let title: String
    public let badge: String
    public let subtitle: String
    public let previewExample: String
    public let systemInstruction: String

    /// Formats a non-redundant `mode · preset` display string, omitting duplicate
    /// preset labels that mirror the mode title (such as `"Smart Contextual"`).
    public static func combinedDisplayTitle(
        modeLabel: String,
        modeFullTitle: String,
        presetTitle: String?
    ) -> String {
        let cleanPreset = presetTitle?
            .components(separatedBy: "(").first?
            .trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
        if cleanPreset.isEmpty {
            return modeLabel
        }
        if cleanPreset.caseInsensitiveCompare(modeLabel) == .orderedSame
            || cleanPreset.caseInsensitiveCompare(modeFullTitle) == .orderedSame
        {
            return modeFullTitle
        }
        return "\(modeLabel) · \(cleanPreset)"
    }

    public static func isBuiltInSystemInstruction(_ instruction: String, for mode: OutputMode) -> Bool {
        let trimmed = instruction.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return true }
        if trimmed == mode.defaultSystemInstruction.trimmingCharacters(in: .whitespacesAndNewlines) {
            return true
        }
        return presets(for: mode).contains {
            $0.systemInstruction.trimmingCharacters(in: .whitespacesAndNewlines) == trimmed
        }
    }

    public static func presets(for mode: OutputMode) -> [ModeStylePreset] {
        switch mode {
        case .smartContextual:
            return [
                ModeStylePreset(
                    id: "smart_auto",
                    title: "Smart Contextual (Selective Context & Role Routing)",
                    badge: "Recommended",
                    subtitle: "Adapts conversion structure, tone, and specialist Role framing only when your immediate query and app context require it.",
                    previewExample: "Simple asks stay concise prose; deep engineering specs add structure (and Role: only when warranted).",
                    systemInstruction: OutputMode.smartContextual.defaultSystemInstruction
                )
            ]
        case .direct:
            return [
                ModeStylePreset(
                    id: "verbatim",
                    title: "Direct Verbatim (Opt-out of Polishing)",
                    badge: "0 Rewrite Tokens",
                    subtitle: "Direct output straight from Gemini 3.5 Flash-Lite with zero LLM rewriting. Maximum speed, lowest latency, zero rewrite tokens.",
                    previewExample: "I'm just testing how fast this transcription and the Gemini 3.5 Flash-Lite version is.",
                    systemInstruction: OutputMode.direct.defaultSystemInstruction
                )
            ]
        case .structuredPrompt:
            return PromptStructurePreset.allCases.map { preset in
                ModeStylePreset(
                    id: preset.rawValue,
                    title: preset.title,
                    badge: preset.badge,
                    subtitle: preset.subtitle,
                    previewExample: preset.previewExample,
                    systemInstruction: preset.systemInstruction
                )
            }
        case .polish:
            return [
                ModeStylePreset(
                    id: "balanced",
                    title: "Balanced Polish (Grammar & Flow)",
                    badge: "Default",
                    subtitle: "Fixes grammar, removes filler words ('um', 'ah', 'like'), eliminates repeated words and stutter, and improves flow.",
                    previewExample: "I think we should review the PR today. Let's make sure the tests pass before merging to main.",
                    systemInstruction: OutputMode.polish.defaultSystemInstruction
                ),
                ModeStylePreset(
                    id: "light_touch",
                    title: "Light Touch (Punctuation & Stutter Fix)",
                    badge: "Authentic",
                    subtitle: "Keeps your exact spoken phrasing; fixes punctuation, capitalization, and eliminates repeated words or obvious stutter.",
                    previewExample: "I think we should review the PR today, and make sure the tests pass before merging to main.",
                    systemInstruction: """
                    Light-touch edit: fix punctuation, capitalization, and stutter repeats while keeping the speaker's exact words and sentence flow. Recover <target_context>/dictionary casing; zero `*`/`**` stars. Output ONLY text.
                    """
                ),
                ModeStylePreset(
                    id: "crisp_direct",
                    title: "Crisp & Direct (Punchy Editorial)",
                    badge: "Punchy",
                    subtitle: "Eliminates redundancy, trims excess words, and makes sentences sharp, punchy, and direct.",
                    previewExample: "Let's review the PR today and verify all tests pass before merging to main.",
                    systemInstruction: """
                    Convert speech into tight, active, punchy prose: resolve self-corrections, trim redundancy and vague qualifiers, keep exact metrics and <target_context> identifiers, and emit zero `*`/`**` stars. Output ONLY edited text.
                    """
                ),
                ModeStylePreset(
                    id: "custom_template",
                    title: "Custom Polish Template",
                    badge: "Custom",
                    subtitle: "Use your own custom system instructions for Polish mode below.",
                    previewExample: "Uses your custom instructions defined in the editor below.",
                    systemInstruction: OutputMode.polish.defaultSystemInstruction
                )
            ]
        case .keyPoints:
            return [
                ModeStylePreset(
                    id: "bold_topics",
                    title: "Actionable Topic Bullets",
                    badge: "Default",
                    subtitle: "Formats spoken thoughts into crisp topic-labeled bullets without markdown stars.",
                    previewExample: "• PR Review: Conduct review today before end of sprint.\n• Verification: Confirm all unit tests pass before merge.",
                    systemInstruction: OutputMode.keyPoints.defaultSystemInstruction
                ),
                ModeStylePreset(
                    id: "simple_checklist",
                    title: "Clean Unordered Checklist",
                    badge: "Checklist",
                    subtitle: "Clean bulleted list without topic prefixes or stars, ready to paste into task trackers.",
                    previewExample: "• Review pull request today\n• Confirm unit tests pass before merging to main",
                    systemInstruction: """
                    Extract actionable items into a clean `• Item description` checklist without topic prefixes or `*`/`**` stars. Resolve self-corrections and keep exact <target_context> symbols. Output ONLY the list.
                    """
                ),
                ModeStylePreset(
                    id: "numbered_steps",
                    title: "Prioritized Numbered Steps",
                    badge: "Sequential",
                    subtitle: "Organizes spoken ideas into sequential numbered action items.",
                    previewExample: "1. Review pull request today\n2. Run test suites to verify pass\n3. Merge branch to main",
                    systemInstruction: """
                    Organize speech into dependency-ordered numbered action steps (`1.`, `2.`, `3.`) using crisp action verbs and exact <target_context> names. Resolve self-corrections; zero `*`/`**` stars. Output ONLY the list.
                    """
                ),
                ModeStylePreset(
                    id: "custom_template",
                    title: "Custom Key Points Template",
                    badge: "Custom",
                    subtitle: "Use your own custom system instructions for Key points mode below.",
                    previewExample: "Uses your custom instructions defined in the editor below.",
                    systemInstruction: OutputMode.keyPoints.defaultSystemInstruction
                )
            ]
        case .formal:
            return [
                ModeStylePreset(
                    id: "executive",
                    title: "Executive & Professional",
                    badge: "Default",
                    subtitle: "Refined business communication suitable for leadership, stakeholders, or clients.",
                    previewExample: "We should conduct a comprehensive review of the pull request today to ensure all test suites pass prior to merging into main.",
                    systemInstruction: OutputMode.formal.defaultSystemInstruction
                ),
                ModeStylePreset(
                    id: "diplomatic",
                    title: "Diplomatic & Warm",
                    badge: "Collaborative",
                    subtitle: "Courteous, constructive phrasing for team feedback or sensitive discussions.",
                    previewExample: "When you have a moment today, please review the pull request so we can ensure our tests are green before merging.",
                    systemInstruction: """
                    Rewrite speech into warm, constructive professional prose: soften blunt edges without obscuring decisions, keep every commitment/constraint, respect spoken stances ("reply as..."), keep <target_context> casing, and avoid buzzwords or `*`/`**` stars. Output ONLY text.
                    """
                ),
                ModeStylePreset(
                    id: "technical",
                    title: "Technical & Academic",
                    badge: "Rigorous",
                    subtitle: "Objective, technically precise terminology without colloquialisms or fluff.",
                    previewExample: "Execute code review on the active pull request to validate test suite coverage prior to integration into main.",
                    systemInstruction: """
                    Rewrite speech into objective, technically precise prose: strip colloquialisms and fluff, keep quantitative constraints, edge cases, and <target_context> API casing exact, never invent metrics, and avoid `*`/`**` stars. Output ONLY text.
                    """
                ),
                ModeStylePreset(
                    id: "custom_template",
                    title: "Custom Formal Template",
                    badge: "Custom",
                    subtitle: "Use your own custom system instructions for Formal mode below.",
                    previewExample: "Uses your custom instructions defined in the editor below.",
                    systemInstruction: OutputMode.formal.defaultSystemInstruction
                )
            ]
        case .short:
            return [
                ModeStylePreset(
                    id: "ultra_concise",
                    title: "Ultra-Concise Summary (1–2 Sentences)",
                    badge: "Default",
                    subtitle: "Compresses spoken thoughts into 1 or 2 high-impact, actionable sentences.",
                    previewExample: "Review the PR today and verify all tests pass before merging.",
                    systemInstruction: OutputMode.short.defaultSystemInstruction
                ),
                ModeStylePreset(
                    id: "single_paragraph",
                    title: "Single Compact Paragraph",
                    badge: "Brief",
                    subtitle: "A single cohesive paragraph under 40 words retaining essential context.",
                    previewExample: "Please review the pull request today. Ensure all automated tests pass successfully before merging into main.",
                    systemInstruction: """
                    Distill speech into a single cohesive paragraph under 40 words preserving every deadline, constraint, decision, and <target_context> identifier. Resolve self-corrections; zero `*`/`**` stars. Output ONLY the paragraph.
                    """
                ),
                ModeStylePreset(
                    id: "custom_template",
                    title: "Custom Short Template",
                    badge: "Custom",
                    subtitle: "Use your own custom system instructions for Short mode below.",
                    previewExample: "Uses your custom instructions defined in the editor below.",
                    systemInstruction: OutputMode.short.defaultSystemInstruction
                )
            ]
        case .long:
            return [
                ModeStylePreset(
                    id: "comprehensive",
                    title: "Comprehensive Breakdown",
                    badge: "Default",
                    subtitle: "Fully elaborates all spoken concepts with background context and logical transitions.",
                    previewExample: "In order to maintain code health and reliability, our team should schedule a dedicated code review for the latest pull request today. It is essential that all automated unit and integration tests are verified...",
                    systemInstruction: OutputMode.long.defaultSystemInstruction
                ),
                ModeStylePreset(
                    id: "narrative_essay",
                    title: "Narrative Essay",
                    badge: "Narrative",
                    subtitle: "Flowing prose connecting concepts with descriptive context and cohesive transitions.",
                    previewExample: "As we approach the end of the sprint, reviewing our active pull request becomes a top priority...",
                    systemInstruction: """
                    Expand speech into cohesive narrative prose with smooth transitions grounded strictly in spoken points and <target_context>. Resolve self-corrections, keep exact terms, never fabricate facts, zero `*`/`**` stars. Output ONLY the narrative.
                    """
                ),
                ModeStylePreset(
                    id: "custom_template",
                    title: "Custom Long Template",
                    badge: "Custom",
                    subtitle: "Use your own custom system instructions for Long mode below.",
                    previewExample: "Uses your custom instructions defined in the editor below.",
                    systemInstruction: OutputMode.long.defaultSystemInstruction
                )
            ]
        }
    }
}
public enum HotkeyOption: String, CaseIterable, Codable, Identifiable {
    case rightOption = "right_option"
    case leftOption = "left_option"
    case fnGlobe = "fn_globe"

    public var id: String { rawValue }

    public var displayName: String {
        switch self {
        case .rightOption: return "Right Option (⌥ Right)"
        case .leftOption: return "Left Option (⌥ Left)"
        case .fnGlobe: return "Fn / Globe (🌐)"
        }
    }

    public var pillBadge: String {
        switch self {
        case .rightOption: return "⌥ Right"
        case .leftOption: return "⌥ Left"
        case .fnGlobe: return "Fn 🌐"
        }
    }

    public var usageHint: String {
        return "Press once to speak hands-free • Press again when done to paste"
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
    public var windowTitle: String
    public var documentName: String
    public var selectedText: String
    public var surroundingText: String
    public var isSecureField: Bool
    public var processIdentifier: Int32

    public init(
        appName: String,
        bundleId: String = "",
        category: String = "General",
        windowTitle: String = "",
        documentName: String = "",
        selectedText: String = "",
        surroundingText: String = "",
        isSecureField: Bool = false,
        processIdentifier: Int32 = 0
    ) {
        self.appName = appName
        self.bundleId = bundleId
        self.category = category
        self.windowTitle = windowTitle
        self.documentName = documentName
        self.selectedText = selectedText
        self.surroundingText = surroundingText
        self.isSecureField = isSecureField
        self.processIdentifier = processIdentifier
    }

    public init(from decoder: Decoder) throws {
        let container = try decoder.container(keyedBy: CodingKeys.self)
        self.appName = try container.decodeIfPresent(String.self, forKey: .appName) ?? "Mac"
        self.bundleId = try container.decodeIfPresent(String.self, forKey: .bundleId) ?? ""
        self.category = try container.decodeIfPresent(String.self, forKey: .category) ?? "General"
        self.windowTitle = try container.decodeIfPresent(String.self, forKey: .windowTitle) ?? ""
        self.documentName = try container.decodeIfPresent(String.self, forKey: .documentName) ?? ""
        self.selectedText = try container.decodeIfPresent(String.self, forKey: .selectedText) ?? ""
        self.surroundingText = try container.decodeIfPresent(String.self, forKey: .surroundingText) ?? ""
        self.isSecureField = try container.decodeIfPresent(Bool.self, forKey: .isSecureField) ?? false
        self.processIdentifier = try container.decodeIfPresent(Int32.self, forKey: .processIdentifier) ?? 0
    }

    public static let empty = ActiveAppContext(
        appName: "Mac",
        bundleId: "",
        category: "General",
        windowTitle: "",
        documentName: "",
        selectedText: "",
        surroundingText: "",
        isSecureField: false,
        processIdentifier: 0
    )

    public func withoutCursorContext() -> ActiveAppContext {
        ActiveAppContext(
            appName: appName,
            bundleId: bundleId,
            category: category,
            windowTitle: "",
            documentName: "",
            selectedText: "",
            surroundingText: "",
            isSecureField: false,
            processIdentifier: processIdentifier
        )
    }

    private static let codeExtensionRegex = try? NSRegularExpression(
        pattern: "\\.(?:swift|tsx?|py|go|rs)(?![a-z])",
        options: []
    )

    public var isBrowserApp: Bool {
        let lower = (bundleId + " " + appName).lowercased()
        let browsers = [
            "chrome", "safari", "firefox", "microsoft edge", "edgemac",
            "brave", "opera", "orion", "vivaldi", "sigmaos", "comet",
            "company.thebrowser"
        ]
        if browsers.contains(where: { lower.contains($0) }) {
            return true
        }
        let tokens = Set(lower.split { !($0.isLetter || $0.isNumber) }.map(String.init))
        return tokens.contains("arc") || tokens.contains("dia")
    }

    public var effectiveCategory: String {
        if category != "General" && !category.isEmpty {
            return category
        }
        let surfaceSignal = (windowTitle + " " + documentName).lowercased()
        if surfaceSignal.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            return category
        }
        if surfaceSignal.contains("gmail") || surfaceSignal.contains("outlook")
            || surfaceSignal.contains("fastmail") || surfaceSignal.contains("superhuman")
            || surfaceSignal.contains("inbox") || surfaceSignal.contains("compose mail") {
            return "Email"
        }
        if surfaceSignal.contains("antigravity") || surfaceSignal.contains("chatgpt")
            || surfaceSignal.contains("claude") || surfaceSignal.contains("gemini")
            || surfaceSignal.contains("ai studio") || surfaceSignal.contains("perplexity")
            || surfaceSignal.contains("v0.dev") {
            return "AI Assistant"
        }
        let hasCodeExtension = Self.codeExtensionRegex.map { regex in
            let ns = surfaceSignal as NSString
            return regex.firstMatch(in: surfaceSignal, options: [], range: NSRange(location: 0, length: ns.length)) != nil
        } ?? false
        if surfaceSignal.contains("github") || surfaceSignal.contains("gitlab")
            || surfaceSignal.contains("bitbucket") || surfaceSignal.contains("pull request")
            || surfaceSignal.contains("merge request") || surfaceSignal.contains("stack overflow")
            || surfaceSignal.contains("localhost") || surfaceSignal.contains("127.0.0.1")
            || surfaceSignal.contains("vscode") || hasCodeExtension {
            return "Code / IDE"
        }
        if surfaceSignal.contains("slack") || surfaceSignal.contains("discord")
            || surfaceSignal.contains("microsoft teams") || surfaceSignal.contains("whatsapp")
            || surfaceSignal.contains("telegram") {
            return "Messaging / Chat"
        }
        if surfaceSignal.contains("notion") || surfaceSignal.contains("google docs")
            || surfaceSignal.contains("docs.google.") || surfaceSignal.contains("sheets.google.")
            || surfaceSignal.contains("slides.google.") || surfaceSignal.contains("drive.google.")
            || surfaceSignal.contains("confluence") || surfaceSignal.contains("linear")
            || surfaceSignal.contains("jira") || surfaceSignal.contains("obsidian")
            || surfaceSignal.contains("figma") {
            return "Notes / Docs"
        }
        return category
    }

    public var inferredSurface: String {
        let cat = effectiveCategory
        let app = appName.isEmpty ? "Active Application" : appName
        if isBrowserApp && cat != "General" {
            let trimmedTitle = windowTitle.trimmingCharacters(in: .whitespacesAndNewlines)
            if !trimmedTitle.isEmpty {
                return "\(app) [Browser Tab: \(trimmedTitle)] (\(cat))"
            }
            return "\(app) [Web App] (\(cat))"
        }
        if !documentName.isEmpty {
            return "\(app) — editing \(documentName) (\(cat))"
        }
        return "\(app) (\(cat))"
    }

    public static func categorize(bundleId: String, appName: String) -> String {
        let lower = (bundleId + " " + appName).lowercased()
        let appLower = appName.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        if lower.contains("cursor") || lower.contains("vscode") || lower.contains("windsurf")
            || lower.contains("xcode") || lower.contains("terminal") || lower.contains("iterm")
            || lower.contains("warp") || lower.contains("ghostty") || lower.contains("zed")
            || lower.contains("alacritty") || lower.contains("kitty") || lower.contains("jetbrains")
            || lower.contains("intellij") || lower.contains("pycharm") || lower.contains("webstorm")
            || lower.contains("goland") || lower.contains("android studio") {
            return "Code / IDE"
        } else if lower.contains("chatgpt") || lower.contains("claude") || lower.contains("antigravity")
            || lower.contains("gemini") || lower.contains("perplexity") || lower.contains("ollama")
            || lower.contains("lm studio") {
            return "AI Assistant"
        } else if lower.contains("mail") || lower.contains("outlook") || lower.contains("superhuman")
            || lower.contains("mimestream") || lower.contains("readdle.smartemail") || appLower == "spark" {
            return "Email"
        } else if lower.contains("slack") || lower.contains("discord") || lower.contains("teams")
            || lower.contains("messages") || lower.contains("whatsapp") || lower.contains("telegram")
            || lower.contains("whispersystems.signal") || appLower == "signal" {
            return "Messaging / Chat"
        } else if lower.contains("notion") || lower.contains("obsidian") || lower.contains("notes")
            || lower.contains("linear") || lower.contains("confluence") || lower.contains("figma")
            || lower.contains("lukilabs.lukiapp") || appLower == "craft" {
            return "Notes / Docs"
        }
        return "General"
    }
}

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

    public enum CodingKeys: String, CodingKey {
        case id, timestamp, durationSeconds, activeMode, modelId, targetAppName
        case actionTag, targetBundleId, targetAppCategory, windowTitle, documentName
        case originalTranscript, variants, isShowingOriginal, latencyMs
        case promptTokens, candidateTokens, estimatedCostUSD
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
        // Intelligent fallback for legacy records: audio in + estimated word count out
        let outTok = max(1, Int(round(Double(wordCount) * 1.3)))
        return GeminiPricingEstimator.calculateCost(
            audioDurationSeconds: durationSeconds,
            inputTokens: 120,
            outputTokens: outTok,
            isPolished: activeMode != .direct
        )
    }

    public func formattedCost(currency: UsageCurrency = .inr, usdToInrRate: Double = 86.50) -> String {
        let cost = effectiveCostUSD
        let amount = (currency == .inr) ? (cost * usdToInrRate) : cost
        let symbol = currency.symbol
        if amount <= 0.00001 {
            return "\(symbol)0.00"
        }
        if currency == .inr {
            if amount < 0.01 {
                return String(format: "%@%.3f", symbol, amount)
            } else {
                return String(format: "%@%.2f", symbol, amount)
            }
        } else {
            if amount < 0.01 {
                return String(format: "$%.3f", amount)
            } else {
                return String(format: "$%.2f", amount)
            }
        }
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
        estimatedCostUSD: Double? = nil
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
    }
}

// MARK: - Top Bar & Navigation Tabs
public enum HubTab: String, CaseIterable, Identifiable {
    case record = "Record"
    case history = "History"
    case dictionaries = "Dictionaries"
    case settings = "Settings"
    case howItWorks = "How It Works"

    public var id: String { rawValue }

    public var topBarTitle: String {
        switch self {
        case .record: return "Studio"
        case .history: return "Transcripts"
        case .dictionaries: return "Vocabulary"
        case .settings: return "Preferences"
        case .howItWorks: return "How It Works"
        }
    }

    public var icon: String {
        switch self {
        case .record: return "mic"
        case .history: return "clock.arrow.circlepath"
        case .dictionaries: return "book"
        case .settings: return "gearshape"
        case .howItWorks: return "questionmark.circle"
        }
    }

    public var svaramIconName: String {
        switch self {
        case .record: return "mic"
        case .history: return "history"
        case .dictionaries: return "book"
        case .settings: return "sliders"
        case .howItWorks: return "help"
        }
    }
}

public extension OutputMode {
    var hasSubPresets: Bool {
        ModeStylePreset.presets(for: self).count > 1
    }

    var svaramIconName: String {
        switch self {
        case .direct: return "waveform"
        case .smartContextual: return "compass"
        case .structuredPrompt: return "terminal"
        case .polish: return "feather"
        case .keyPoints: return "list"
        case .formal: return "briefcase"
        case .short: return "compress"
        case .long: return "expand"
        }
    }
}

// MARK: - History Auto-Expiration / Retention Timeline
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
}

// MARK: - Currency Preference & Exchange Rates
public enum UsageCurrency: String, CaseIterable, Codable, Identifiable {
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
        let region = Locale.current.region?.identifier ?? ""
        let currency = Locale.current.currency?.identifier ?? ""
        if region.uppercased() == "IN" || currency.uppercased() == "INR" {
            return .inr
        }
        return .usd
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
        modelSTT: String = "gemini-3.5-flash-lite",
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
            // Intelligent fallback for legacy usage records without explicit word counts: ~2.5 words/sec (150 WPM)
            self.wordCount = max(1, Int(round(audioDurationSeconds * 2.5)))
        } else {
            self.wordCount = 0
        }
        isPolished = try container.decodeIfPresent(Bool.self, forKey: .isPolished) ?? false
        modelSTT = try container.decodeIfPresent(String.self, forKey: .modelSTT) ?? "gemini-3.5-flash-lite"
        modelRewriter = try container.decodeIfPresent(String.self, forKey: .modelRewriter)
        estimatedCostUSD = try container.decodeIfPresent(Double.self, forKey: .estimatedCostUSD) ?? 0
    }
}

public struct GeminiPricingEstimator {
    // Official Google Gemini 3.5 Flash-Lite Single-Pass Multimodal Pricing:
    // Input tokens (Audio & Text): $0.30 / 1,000,000 tokens ($0.0000003 per token)
    public static let costPerInputToken: Double = 0.30 / 1_000_000.0
    // Output tokens (Transcribed / Refined text): $2.50 / 1,000,000 tokens ($0.0000025 per token)
    public static let costPerOutputToken: Double = 2.50 / 1_000_000.0

    // Legacy aliases preserved for backward compatibility
    public static let sttCostPerSecond: Double = 0.0
    public static let rewriterCostPerInputToken: Double = costPerInputToken
    public static let rewriterCostPerOutputToken: Double = costPerOutputToken

    // Audio tokens: Gemini tokenizes 16kHz mono audio at ~32 tokens per second
    public static func estimateAudioTokens(durationSeconds: Double) -> Int {
        return max(0, Int(round(durationSeconds * 32.0)))
    }

    // Text tokens: standard rough estimate ~ 1 token per 3.8 characters (~1.3 tokens per word)
    public static func estimateTextTokens(text: String) -> Int {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return 0 }
        return max(1, Int(ceil(Double(trimmed.count) / 3.8)))
    }

    public static func countWords(in text: String) -> Int {
        text.split { $0.isWhitespace || $0.isNewline }.count
    }

    /// Calculates exact cost using actual Gemini usageMetadata tokens when available,
    /// or falls back to estimated audio and text tokens.
    public static func calculateCost(
        actualPromptTokens: Int? = nil,
        actualCandidateTokens: Int? = nil,
        audioDurationSeconds: Double = 0,
        inputTokens: Int = 0,
        outputTokens: Int = 0,
        isPolished: Bool = false
    ) -> Double {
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

    /// Backward-compatible overload
    public static func calculateCost(
        audioDurationSeconds: Double,
        inputTokens: Int,
        outputTokens: Int,
        isPolished: Bool
    ) -> Double {
        return calculateCost(
            actualPromptTokens: nil,
            actualCandidateTokens: nil,
            audioDurationSeconds: audioDurationSeconds,
            inputTokens: inputTokens,
            outputTokens: outputTokens,
            isPolished: isPolished
        )
    }
}

public struct UsageSummary {
    public var audioDurationSeconds: Double
    public var totalTokens: Int
    public var totalWords: Int
    public var estimatedCostUSD: Double
    public var sessionCount: Int
    public var polishedCount: Int
    public var directCount: Int

    public init(
        audioDurationSeconds: Double = 0,
        totalTokens: Int = 0,
        totalWords: Int = 0,
        estimatedCostUSD: Double = 0,
        sessionCount: Int = 0,
        polishedCount: Int = 0,
        directCount: Int = 0
    ) {
        self.audioDurationSeconds = audioDurationSeconds
        self.totalTokens = totalTokens
        self.totalWords = totalWords
        self.estimatedCostUSD = estimatedCostUSD
        self.sessionCount = sessionCount
        self.polishedCount = polishedCount
        self.directCount = directCount
    }

    public var wordsPerMinute: Int {
        guard audioDurationSeconds >= 1.0, totalWords > 0 else { return 0 }
        let minutes = audioDurationSeconds / 60.0
        let wpm = Double(totalWords) / minutes
        return max(1, Int(round(wpm)))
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
        if mins > 0 {
            return "\(mins)m \(secs)s"
        } else {
            return "\(secs)s"
        }
    }

    public func formattedCost(currency: UsageCurrency = .usd, usdToInrRate: Double = 86.50) -> String {
        let amount = (currency == .inr) ? (estimatedCostUSD * usdToInrRate) : estimatedCostUSD
        let symbol = currency.symbol

        if amount <= 0.00001 {
            return "\(symbol)0.00"
        }

        if currency == .inr {
            if amount < 0.01 {
                return String(format: "%@%.3f", symbol, amount)
            } else if amount < 1.0 {
                return String(format: "%@%.2f", symbol, amount)
            } else {
                return String(format: "%@%.2f", symbol, amount)
            }
        } else {
            if amount < 0.01 {
                return String(format: "$%.3f", amount)
            } else {
                return String(format: "$%.2f", amount)
            }
        }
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

