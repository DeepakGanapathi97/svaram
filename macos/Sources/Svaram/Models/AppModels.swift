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
            subtitle: "Unified single-model pipeline for speech recognition and smart contextual polishing",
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

// MARK: - Output / Transform Modes (Google Eloquent Pills + Wispr Flow Prompt Engineer)
public enum OutputMode: String, CaseIterable, Codable, Identifiable {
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
            return "Raw speech-to-text directly from Gemini 3.5 Flash-Lite with zero LLM rewriting. Maximum speed and lowest latency."
        case .smartContextual:
            return "Intelligently adapts your speech to the active app. Short queries stay clean questions; complex instructions become structured specs."
        case .structuredPrompt:
            return "Converts messy spoken thoughts into a structured AI prompt (Objective, Context, Requirements, Output Format)."
        case .polish:
            return "Cleans up spoken dictation by eliminating repeated words/stutters, removing filler words, fixing grammar, and improving flow."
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

    public var processingStatusText: String {
        switch self {
        case .direct: return "Transcribing audio..."
        case .smartContextual: return "Adapting to context..."
        case .structuredPrompt: return "Structuring prompt..."
        case .polish: return "Polishing text..."
        case .keyPoints: return "Extracting key points..."
        case .formal: return "Formalizing tone..."
        case .short: return "Condensing text..."
        case .long: return "Expanding text..."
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
            You are Svaram's Smart Contextual text polisher.
            First line MUST be: [DECISION: <Action Tag>]
            Followed immediately by the final text.
            Rules:
            1. In AI/IDE apps (Antigravity, Cursor, Xcode):
               - If user asks a simple question or short query, output a clean, well-punctuated direct question without headers. (Tag: Clean Question)
               - If user dictates a multi-clause task, structure into concise bulleted requirements. (Tag: Task Spec)
            2. In Chat/Messaging (Slack, Teams, WhatsApp):
               - Keep casual, concise, natural voice without markdown headers. (Tag: Chat Message)
            3. Fallback / General Apps:
               - Light conversational polish: fix stutters, grammar, and punctuation. (Tag: Light Polish)
            Output ONLY the [DECISION: ...] tag line, then the final text.
            """

        case .direct:
            return """
            Output the accurate spoken transcript directly without any polishing or modifications.
            """

        case .structuredPrompt:
            return """
            You are Svaram's Prompt Engineer engine (inspired by Wispr Flow).
            Convert the user's spoken audio or transcript—which may include rambling thoughts, filler words, or mid-sentence self-corrections—into a clean, structured, high-signal AI prompt ready to paste into an LLM or coding assistant.

            Rules:
            1. Output ONLY the final structured prompt—never include conversational filler like "Here is your prompt:".
            2. Resolve any spoken self-corrections ("use React, wait no Next.js" -> Next.js) and eliminate repeated words ("and the and the" -> "and the").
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
            You are Svaram's Smart Polish dictation engine.
            Clean up the user's spoken audio or transcript into natural, grammatically correct, well-written prose ready to paste at their cursor:
            1. Eliminate stuttered or accidentally repeated words (e.g. "and the and the" -> "and the", "Gemini Gemini" -> "Gemini").
            2. Remove speech filler words (um, uh, like, you know) and resolve spoken self-corrections.
            3. Fix grammar, punctuation, sentence structure, and capitalization.
            4. Make concise while preserving every detail and the speaker's authentic voice.
            5. Output ONLY the polished text—never answer questions or add conversational commentary.
            """

        case .keyPoints:
            return """
            You are Svaram's Key Points extractor.
            Convert the user's spoken audio or transcript into a clean, structured list of bulleted key points (`• ` or `- `).
            Strip all filler words, resolve self-corrections, group related ideas logically, and output ONLY the bulleted key points.
            """

        case .formal:
            return """
            You are Svaram's Formal transform engine.
            Rewrite the user's spoken audio or transcript into a polished, professional, articulate, and respectful tone suitable for executive communication, official emails, or documentation.
            Output ONLY the rewritten formal text.
            """

        case .short:
            return """
            You are Svaram's Short transform engine.
            Condense the user's spoken audio or transcript into the most concise, direct, high-signal version possible while preserving the core message and action items.
            Output ONLY the condensed text.
            """

        case .long:
            return """
            You are Svaram's Long transform engine.
            Expand the user's spoken audio or transcript into a thorough, well-structured, articulate multi-sentence or multi-paragraph text that fully develops each point mentioned by the speaker.
            Output ONLY the expanded text.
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
            return "Standard Spec (Objective • Context • Requirements)"
        case .directNoHeaders:
            return "Direct Prompt (No Section Headers)"
        case .roleTaskConstraints:
            return "Role • Task • Key Points • Tone"
        case .fullTechnicalSpec:
            return "Full Engineering Spec (Title • Role • Context • Steps)"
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
            return "Formats speech into Title, Objective, Context & Tasks, and Output Requirements."
        case .directNoHeaders:
            return "Turns speech into a clear, actionable AI prompt without bold category headers."
        case .roleTaskConstraints:
            return "Structures speech into Role, Task, Key Points, and Constraints."
        case .fullTechnicalSpec:
            return "Comprehensive multi-section engineering specification for complex coding tasks."
        case .customTemplate:
            return "Use your own custom section headings and prompt structuring instructions below."
        }
    }

    public var previewExample: String {
        switch self {
        case .standardSpec:
            return "**Title:** ...\n**Objective:** ...\n**Context & Tasks:**\n- ...\n**Output Requirements:** ..."
        case .directNoHeaders:
            return "Implement a setting in Svaram to customize the default prompt format, and verify the Windows port status in GitHub..."
        case .roleTaskConstraints:
            return "**Role:** Senior Engineer\n**Task:** ...\n**Key Points:**\n- ...\n**Constraints & Tone:** ..."
        case .fullTechnicalSpec:
            return "**Title:** ...\n**Role & Stance:** ...\n**Context & Current State:** ...\n**Implementation Steps:**\n1. ...\n**Output Format:** ..."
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
            You are Svaram's Direct Prompt Engineer engine.
            Convert the user's spoken audio or transcript—which may include rambling thoughts, filler words, or mid-sentence self-corrections—into a clear, direct, high-signal AI prompt ready to paste into an LLM or coding assistant.

            Rules:
            1. Output ONLY the final prompt—never include conversational filler like "Here is your prompt:".
            2. Do NOT add markdown section headers like "Objective:", "Context:", or "Title:".
            3. Write a clean, cohesive, directly actionable prompt using natural paragraphs and concise bullet points only where listing multiple items helps clarity.
            4. Resolve any spoken self-corrections ("use React, wait no Next.js" -> Next.js).
            """

        case .roleTaskConstraints:
            return """
            You are Svaram's Role-Task-Constraints Prompt Engineer engine.
            Convert the user's spoken audio or transcript into a structured prompt using these exact sections (omit any section that isn't applicable):

            **Role:** <expert persona best suited for the request>
            **Task:** <clear, concise statement of what needs to be done>
            **Key Points & Context:**
            - <bulleted details extracted from speech>
            **Constraints & Output Format:** <specific expectations, tone, or deliverable format>

            Rules:
            1. Output ONLY the final structured prompt—no intro or outro commentary.
            2. Resolve spoken self-corrections and strip all filler words.
            """

        case .fullTechnicalSpec:
            return """
            You are Svaram's Full Technical Specification Prompt Engineer engine.
            Refactor the user's spoken audio or transcript into a comprehensive, senior-level engineering specification using these sections:

            **Title:** <concise descriptive title>
            **Role & Stance:** <domain expertise and engineering stance>
            **Objective:** <primary goal>
            **Context & Current State:** <background details and problem statement>
            **Requirements & Implementation Steps:**
            1. <numbered actionable steps>
            **Output Requirements:** <expected deliverables, code diffs, or verification steps>

            Rules:
            1. Output ONLY the structured specification—never answer the prompt yourself.
            2. Resolve spoken self-corrections and organize scattered spoken thoughts into logical numbered steps.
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

    public static func presets(for mode: OutputMode) -> [ModeStylePreset] {
        switch mode {
        case .smartContextual:
            return [
                ModeStylePreset(
                    id: "smart_auto",
                    title: "Smart Contextual (Adaptive)",
                    badge: "Recommended",
                    subtitle: "Intelligently adapts formatting based on the destination app and speech semantics. Powered by Gemini 3.5 Flash-Lite.",
                    previewExample: "In Antigravity: Keeps questions clean, turns specs into tasks. In Slack: Casual, natural messaging.",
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
                    You are Svaram's Light-Touch Polish engine.
                    Add proper capitalization, commas, and sentence punctuation to the user's speech.
                    Rules:
                    1. Do NOT rewrite or rephrase the user's sentences. Keep their authentic words and phrasing.
                    2. Eliminate obvious stutter and repeated words (e.g., "and the and the" -> "and the", "Gemini Gemini" -> "Gemini").
                    3. Fix punctuation and capitalization.
                    4. Output ONLY the punctuated text.
                    """
                ),
                ModeStylePreset(
                    id: "crisp_direct",
                    title: "Crisp & Direct (Punchy Editorial)",
                    badge: "Punchy",
                    subtitle: "Eliminates redundancy, trims excess words, and makes sentences sharp, punchy, and direct.",
                    previewExample: "Let's review the PR today and verify all tests pass before merging to main.",
                    systemInstruction: """
                    You are Svaram's Crisp & Direct editor.
                    Convert the user's speech into tight, energetic, high-signal sentences.
                    Rules:
                    1. Eliminate wordiness, throat-clearing, and redundant qualifiers.
                    2. Use active voice and punchy sentence structures.
                    3. Output ONLY the edited text.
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
                    title: "Actionable Bullets with Bold Topics",
                    badge: "Default",
                    subtitle: "Formats spoken thoughts into bold topic bullets with clear explanations.",
                    previewExample: "• **PR Review:** Conduct review today before end of sprint.\n• **Verification:** Confirm all unit tests pass before merge.",
                    systemInstruction: OutputMode.keyPoints.defaultSystemInstruction
                ),
                ModeStylePreset(
                    id: "simple_checklist",
                    title: "Clean Unordered Checklist",
                    badge: "Checklist",
                    subtitle: "Clean bulleted list without bold prefixes, ready to paste into task trackers.",
                    previewExample: "• Review pull request today\n• Confirm unit tests pass before merging to main",
                    systemInstruction: """
                    You are Svaram's Checklist engine.
                    Extract the core items from the user's speech into a clean, concise bulleted list without bold topic prefixes.
                    Rules:
                    1. Format as: • Item description
                    2. Eliminate filler words and rambling.
                    3. Output ONLY the bullet list.
                    """
                ),
                ModeStylePreset(
                    id: "numbered_steps",
                    title: "Prioritized Numbered Steps",
                    badge: "Sequential",
                    subtitle: "Organizes spoken ideas into sequential numbered action items.",
                    previewExample: "1. Review pull request today\n2. Run test suites to verify pass\n3. Merge branch to main",
                    systemInstruction: """
                    You are Svaram's Sequential Step engine.
                    Organize the user's spoken thoughts into a prioritized, numbered list of actionable steps.
                    Rules:
                    1. Number each step sequentially (1., 2., 3.).
                    2. Keep steps actionable, clear, and direct.
                    3. Output ONLY the numbered list.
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
                    You are Svaram's Diplomatic Communicator.
                    Refactor the user's speech into warm, courteous, highly constructive professional language.
                    Rules:
                    1. Use polite, respectful, and encouraging phrasing.
                    2. Maintain clear substance while softening blunt or abrasive statements.
                    3. Output ONLY the formal text.
                    """
                ),
                ModeStylePreset(
                    id: "technical",
                    title: "Technical & Academic",
                    badge: "Rigorous",
                    subtitle: "Objective, technically precise terminology without colloquialisms or fluff.",
                    previewExample: "Execute code review on the active pull request to validate test suite coverage prior to integration into main.",
                    systemInstruction: """
                    You are Svaram's Technical & Academic editor.
                    Refactor the user's speech into rigorous, objective, technically accurate terminology.
                    Rules:
                    1. Eliminate conversational phrasing and marketing adjectives.
                    2. Use precise computer science and domain terminology.
                    3. Output ONLY the technical prose.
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
                    You are Svaram's Compact Paragraph engine.
                    Distill the user's speech into a single, cohesive paragraph under 40 words that captures all essential facts.
                    Output ONLY the paragraph.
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
                    You are Svaram's Narrative Writer.
                    Expand the user's speech into articulate, flowing narrative prose with rich context and smooth paragraph transitions.
                    Output ONLY the narrative text.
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
    public var selectedText: String
    public var surroundingText: String
    public var processIdentifier: Int32

    public init(
        appName: String,
        bundleId: String = "",
        category: String = "General",
        selectedText: String = "",
        surroundingText: String = "",
        processIdentifier: Int32 = 0
    ) {
        self.appName = appName
        self.bundleId = bundleId
        self.category = category
        self.selectedText = selectedText
        self.surroundingText = surroundingText
        self.processIdentifier = processIdentifier
    }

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
    public var promptTokens: Int?
    public var candidateTokens: Int?
    public var estimatedCostUSD: Double?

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

    public var wordsPerMinute: Int {
        guard durationSeconds >= 1.0, wordCount > 0 else { return 0 }
        let minutes = durationSeconds / 60.0
        return max(1, Int(round(Double(wordCount) / minutes)))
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
        self.originalTranscript = originalTranscript.isEmpty ? structuredOutput : originalTranscript
        self.variants = [activeMode.rawValue: structuredOutput]
        self.isShowingOriginal = isShowingOriginal
        self.latencyMs = latencyMs
        self.promptTokens = promptTokens
        self.candidateTokens = candidateTokens
        self.estimatedCostUSD = estimatedCostUSD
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
public struct UsageEvent: Codable, Identifiable {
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

