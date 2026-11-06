// macOS/Sources/SvaramCore/Modes.swift
// Pure logic: Output modes, style presets, and metadata decoded from /config

import Foundation

public enum OutputMode: String, CaseIterable, Codable, Identifiable {
    case smartContextual = "smart_contextual"
    case polish = "polish"
    case direct = "direct"
    case structuredPrompt = "structured_prompt"
    case keyPoints = "key_points"
    case formal = "formal"
    case short = "short"
    case long = "long"

    public var id: String { rawValue }

    public var title: String {
        switch self {
        case .smartContextual: return "Smart Contextual"
        case .polish: return "Polish"
        case .direct: return "Direct Transcript"
        case .structuredPrompt: return "Structured Prompt"
        case .keyPoints: return "Key points"
        case .formal: return "Formal"
        case .short: return "Short"
        case .long: return "Long"
        }
    }

    public var shortLabel: String {
        switch self {
        case .smartContextual: return "Smart"
        case .polish: return "Polish"
        case .direct: return "Direct"
        case .structuredPrompt: return "Prompt"
        case .keyPoints: return "Key points"
        case .formal: return "Formal"
        case .short: return "Short"
        case .long: return "Long"
        }
    }

    public var iconName: String {
        switch self {
        case .smartContextual: return "sparkles"
        case .polish: return "wand.and.stars"
        case .direct: return "waveform"
        case .structuredPrompt: return "sparkles.rectangle.stack.fill"
        case .keyPoints: return "list.bullet.indent"
        case .formal: return "briefcase.fill"
        case .short: return "arrow.down.right.and.arrow.up.left"
        case .long: return "text.alignleft"
        }
    }

    public var summary: String {
        switch self {
        case .smartContextual:
            return "Intelligently adapts your speech to the active app. Short queries stay clean questions; complex instructions become structured specs."
        case .polish:
            return "Cleans up spoken dictation by eliminating repeated words/stutters, removing filler words, fixing grammar, and improving flow."
        case .direct:
            return "Raw speech-to-text directly with zero LLM rewriting. Maximum speed and lowest latency."
        case .structuredPrompt:
            return "Converts messy spoken thoughts into a structured AI prompt (Objective, Context, Requirements, Output Format)."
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
        case .smartContextual: return "Adapting to context..."
        case .polish: return "Polishing text..."
        case .direct: return "Transcribing audio..."
        case .structuredPrompt: return "Structuring prompt..."
        case .keyPoints: return "Extracting key points..."
        case .formal: return "Formalizing tone..."
        case .short: return "Condensing text..."
        case .long: return "Expanding text..."
        }
    }

    public var completedStatusText: String {
        switch self {
        case .smartContextual: return "Smart adapted & pasted!"
        case .polish: return "Polished & pasted!"
        case .direct: return "Transcript pasted!"
        case .structuredPrompt: return "Prompt pasted!"
        case .keyPoints: return "Key points pasted!"
        case .formal: return "Formal text pasted!"
        case .short: return "Summary pasted!"
        case .long: return "Expanded text pasted!"
        }
    }

    public var copiedStatusText: String {
        switch self {
        case .smartContextual: return "Smart adapted & copied!"
        case .polish: return "Polished & copied!"
        case .direct: return "Transcript copied!"
        case .structuredPrompt: return "Prompt copied!"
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
            3. Fallback / General Apps (Content-Aware Intelligence):
               - Email Intent: If speech indicates an email (e.g. "Write an email to...", greetings, subject lines), format as an articulate email. (Tag: Executive Email)
               - Prompt Intent: If speech indicates a coding task or AI prompt, structure as a prompt. (Tag: Structured Prompt)
               - Default: If no specific intent is detected, apply restrained light polish: remove fillers, fix grammar/punctuation without rewriting vocabulary. (Tag: Polished Speech)
            Output ONLY the [DECISION: ...] tag line, then the final text.
            """

        case .direct:
            return """
            Output the accurate spoken transcript directly without any polishing or modifications.
            """

        case .structuredPrompt:
            return """
            You are Svaram's Prompt Engineer engine.
            Convert the user's spoken audio or transcript into a clean, structured, high-signal AI prompt ready to paste into an LLM or coding assistant.

            Rules:
            1. Output ONLY the final structured prompt—never include conversational filler like "Here is your prompt:".
            2. Resolve any spoken self-corrections and eliminate repeated words.
            3. Structure clearly based on complexity.
            """

        case .polish:
            return """
            You are Svaram's Smart Polish dictation engine.
            Clean up the user's spoken audio or transcript into natural, grammatically correct, well-written prose ready to paste at their cursor:
            1. Eliminate stuttered or accidentally repeated words.
            2. Remove speech filler words (um, uh, like, you know) and resolve spoken self-corrections.
            3. Fix grammar, punctuation, sentence structure, and capitalization.
            4. Make concise while preserving every detail and the speaker's authentic voice.
            5. Output ONLY the polished text—never answer questions or add conversational commentary.
            """

        case .keyPoints:
            return """
            You are Svaram's Key Points extractor.
            Convert the user's spoken audio or transcript into a clean, structured list of bulleted key points.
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

public struct ModeStylePreset: Identifiable, Codable, Equatable {
    public let id: String
    public let title: String
    public let badge: String
    public let subtitle: String
    public let previewExample: String
    public let systemInstruction: String

    public init(
        id: String,
        title: String,
        badge: String,
        subtitle: String,
        previewExample: String,
        systemInstruction: String
    ) {
        self.id = id
        self.title = title
        self.badge = badge
        self.subtitle = subtitle
        self.previewExample = previewExample
        self.systemInstruction = systemInstruction
    }

    public static func presets(for mode: OutputMode) -> [ModeStylePreset] {
        switch mode {
        case .smartContextual:
            return [
                ModeStylePreset(
                    id: "smart_auto",
                    title: "Smart Auto-Adapt (Recommended)",
                    badge: "Contextual",
                    subtitle: "Intelligently classifies target app window and structures text into clean questions, specs, or chat.",
                    previewExample: "⚡ Antigravity • Clean Question\nHow do I configure the database migration?",
                    systemInstruction: OutputMode.smartContextual.defaultSystemInstruction
                )
            ]
        case .direct:
            return [
                ModeStylePreset(
                    id: "verbatim",
                    title: "Direct Verbatim (Opt-out of Polishing)",
                    badge: "0 Rewrite Tokens",
                    subtitle: "Direct output straight with zero LLM rewriting. Maximum speed, lowest latency.",
                    previewExample: "I'm just testing how fast this transcription version is.",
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
                    2. Eliminate obvious stutter and repeated words.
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
            return "Implement a setting in Svaram to customize the default prompt format, and verify the status in GitHub..."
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
            Convert the user's spoken audio or transcript into a clear, direct, high-signal AI prompt ready to paste into an LLM or coding assistant.

            Rules:
            1. Output ONLY the final prompt—never include conversational filler like "Here is your prompt:".
            2. Do NOT add markdown section headers like "Objective:", "Context:", or "Title:".
            3. Write a clean, cohesive, directly actionable prompt using natural paragraphs and concise bullet points only where listing multiple items helps clarity.
            4. Resolve any spoken self-corrections.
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
            You are Svaram's Lead Software Architect engine.
            Transform complex engineering dictation into an authoritative, complete technical spec.

            Use these exact markdown sections:
            **Title:** <Short concise name>
            **Role & Stance:** <Expert technical role>
            **Context & Current State:** <Current architecture and problem>
            **Implementation Steps:**
            1. <Numbered specific implementation items>
            **Requirements & Constraints:**
            - <Bullet points of non-negotiable rules>
            **Output Format:** <Deliverables expected>

            Rules:
            1. Output ONLY the final markdown specification.
            2. Fully preserve all technical details, package names, and architectural decisions.
            """

        case .customTemplate:
            return OutputMode.structuredPrompt.defaultSystemInstruction
        }
    }
}

// MARK: - Server /config Response Decoding
public struct ConsumerModeStylePreset: Codable, Identifiable, Equatable {
    public let id: String
    public let title: String
    public let badge: String
    public let subtitle: String
    public let previewExample: String
}

public struct ConsumerModeMetadata: Codable, Identifiable, Equatable {
    public let id: OutputMode
    public let title: String
    public let shortLabel: String
    public let iconName: String
    public let summary: String
    public let presets: [ConsumerModeStylePreset]
}

public struct AppConfigResponse: Codable, Equatable {
    public let modes: [ConsumerModeMetadata]
    public let pricing: PricingMetadata
    public let clientVersions: [String: String]

    public struct PricingMetadata: Codable, Equatable {
        public let secondsPerRupee: Int
        public let effectiveRate: String
        public let pricePromise: String
    }
}
