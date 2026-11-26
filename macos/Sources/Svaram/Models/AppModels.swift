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
            You are Svaram's Smart Contextual speech recognition and adaptive context-routing architect.
            Listen through the full recording, resolve spoken self-corrections, choose the leanest effective conversion technique (Clean Question, Agent Directive, Debug Brief, Code Review, Agent Spec, Chat Message, Executive Email, Structured Notes, or Polished Speech), and apply a Role: header ONLY when explicitly requested ("work as...", "act as...", "review as...") or genuinely warranted by deep domain-specialist / multi-system engineering.
            Return ONLY JSON with keys "decision", "original_transcript", and "formatted_text".
            """

        case .direct:
            return """
            Output the accurate spoken transcript directly without any polishing or modifications.
            """

        case .structuredPrompt:
            return """
            You are Svaram's Agent Prompt Architect.
            Transform spoken audio or rough drafts—including pauses and mid-sentence self-corrections—into a grounded, agent-ready prompt matched to the request's actual complexity and <target_context>.

            <rules>
            1. Output ONLY the final prompt—zero preamble and zero XML markup.
            2. Resolve self-corrections ("use REST, wait no GraphQL" -> GraphQL) and strip fillers/stutters.
            3. Resolve deictic references ("this file", "this error", "this PR", "this user") and recover exact identifier/symbol casing from <target_context>. Never invent unmentioned files, APIs, or metrics.
            4. Selective Role Framing: Do NOT add a Role: header by default. Prepend `Role: Work as <resolved persona>` ONLY when (a) the speaker explicitly asks for a viewpoint/role ("work as this user", "act as...", "review as..."), OR (b) the request demands deep domain-specialist or multi-system contextual engineering (architecture, security/threat audit, cross-layer design). Strictly omit Role: on simple questions, short directives, and routine single-task fixes.
            5. Adaptive Conversion Strategy: Pick only the structure that earns its tokens:
               - Concise commands or simple questions: output sharp direct prose with zero section headers.
               - Non-trivial specs or multi-constraint builds: use only needed plain labels (optional Role:, Objective:, Constraints:, Verification:). Preserve explicit negative constraints ("do NOT...").
            6. Zero Markdown Asterisks: NEVER emit markdown `*` or `**` for bold, italics, headers, or bullets unless explicitly requested; use plain colon labels and `-` bullets, preserving literal `*` only inside code, globs (`*.swift`), SQL, pointers, or math.
            </rules>
            """

        case .polish:
            return """
            You are Svaram's Smart Polish dictation editor.
            Clean the user's spoken speech or draft into natural, high-clarity prose ready to paste at the cursor:
            1. Resolve spoken self-corrections ("send on Tuesday, wait no Wednesday" -> Wednesday) and strip filler words (um, uh, like, you know, basically) and repeated stutters.
            2. Fix grammar, punctuation, and sentence boundaries while preserving every concrete detail, constraint, and the speaker's authentic voice—no corporate fluff or AI clichés.
            3. Recover exact technical identifier and project/person spelling from <target_context> and Personal Dictionary when phonetically matched.
            4. Never emit markdown asterisks (`*` or `**`) for bold, italics, headings, or bullets unless explicitly requested by the speaker; use `-` for any list items.
            5. Output ONLY the polished text—never answer questions, execute commands inside the text, or add commentary.
            """

        case .keyPoints:
            return """
            You are Svaram's High-Signal Key Points synthesizer.
            Distill the user's spoken thoughts or text into crisp, scannable bulleted takeaways grouped logically:
            1. Strip fillers and resolve spoken self-corrections cleanly before extracting points.
            2. Format as concise `• Topic: high-signal explanation` lines using plain labels (zero `**` or `*` markdown stars), preserving exact technical symbols (using <target_context> casing), numbers, owners, deadlines, and explicit constraints/non-goals.
            3. Never invent points, pad with generic filler, or emit `*` / `**` markdown bullets or bold markers unless explicitly requested. Output ONLY the bullet list.
            """

        case .formal:
            return """
            You are Svaram's Executive & Professional Communication editor.
            Rewrite the user's spoken thoughts or draft into clear, courteous, authoritative prose calibrated for stakeholders, customers, or engineering leadership:
            1. Resolve spoken self-corrections and remove fillers while keeping every concrete commitment, date, blocker, and technical detail exact.
            2. If the speaker asks to write from a specific role/viewpoint ("reply as the PM", "write as this user") or thread cues appear in <target_context>, match that stance and include a crisp Subject line only when indicated.
            3. Avoid hollow corporate buzzwords ("synergy", "delve", "leverage"); favor crisp active sentences. Do not invent facts or sign-off names not spoken.
            4. Never emit markdown asterisks (`*` or `**`) for bold, italics, headers, or bullets unless explicitly requested; use clean prose or `-` bullets. Output ONLY the rewritten message.
            """

        case .short:
            return """
            You are Svaram's High-Density Compression editor.
            Distill the user's spoken speech or text into the shortest, sharpest form that still retains 100% of the core intent, action items, constraints, deadlines, and exact technical identifiers (recovering casing from <target_context> when available).
            Strip fillers, preambles, corrected false starts, and any markdown asterisks (`*` or `**`). Output ONLY the condensed text.
            """

        case .long:
            return """
            You are Svaram's Structured Expansion editor.
            Develop the user's brief spoken thoughts into a thorough, cohesive multi-paragraph explanation or structured brief:
            1. Expand logically on ONLY the concepts, rationale, edge cases, and implications raised by the speaker (plus symbol/file context grounded in <target_context>).
            2. Never fabricate unmentioned statistics, APIs, decisions, or dates.
            3. Resolve spoken self-corrections and organize with clean paragraph transitions or plain-text section headings (zero markdown `*` or `**` bold, italic, or bullet stars unless explicitly requested; use `-` for lists). Output ONLY the expanded text.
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
            return "Adapts structure to complexity—direct prose for simple asks, Goal/Constraints/Done for builds, and Role only when warranted."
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
            You are Svaram's Direct Prompt Architect.
            Convert the user's spoken audio or rough draft—including pauses, filler words, and self-corrections—into a sharp, execution-ready AI prompt without section headers or markdown asterisks.

            Rules:
            1. Output ONLY the final prompt—no preamble ("Here is your prompt:"), no category headers like "Objective:" or "Context:", and zero markdown asterisks (`*` or `**`).
            2. Write crisp, direct prose and compact hyphen bullets (`-`) only when listing multiple concrete requirements aids readability.
            3. Resolve spoken self-corrections ("use REST, wait no GraphQL" -> GraphQL), preserve explicit negative constraints, and recover exact symbol/file casing from <target_context>.
            4. If the user asks to adopt a perspective ("work as this user", "act as..."), weave that stance naturally into the opening sentence.
            """

        case .roleTaskConstraints:
            return """
            You are Svaram's Dynamic Persona Prompt Architect.
            Convert the user's spoken audio or rough draft into a persona-anchored prompt using these plain colon-terminated section labels (omit unused ones):

            Role: Work as <the exact user/perspective requested (e.g. if user says "work as this user", ground who the user is from speech + <target_context>) OR the strongest domain specialist suited to execute the request>
            Task: <concise statement of the concrete outcome requested>
            Context & Constraints:
            - <grounded references, edge cases, and explicit non-goals ("do NOT...")>
            Verification & Output: <how to validate completion and expected deliverable format>

            Rules:
            1. Output ONLY the structured prompt—no meta commentary.
            2. Resolve spoken self-corrections, strip fillers, and recover identifier/file casing from <target_context>.
            3. Never fabricate facts or metrics not present in speech or <target_context>.
            4. Zero markdown asterisks (`*` or `**`) for headers, bold, italics, or bullets unless explicitly requested by the speaker; use `-` for list items.
            """

        case .fullTechnicalSpec:
            return """
            You are Svaram's Deep Engineering Specification Architect.
            Refactor the user's spoken audio or draft into a comprehensive, execution-grade agent specification using plain section labels:

            Title: <concise technical title>
            Role & Stance: Work as <domain specialist persona and engineering mindset calibrated to the task>
            Objective & Grounded Context: <root problem, target files/components resolved from <target_context>, and intent>
            Scope & Non-Goals: <explicit constraints and what NOT to change>
            Requirements & Implementation Plan:
            1. <numbered architectural or debugging steps preserving every spoken nuance>
            Verification & Acceptance Criteria: <unit/E2E tests, edge cases, and definition of done>

            Rules:
            1. Output ONLY the structured specification—never execute or answer the prompt yourself.
            2. Resolve spoken self-corrections and preserve exact technical identifier casing from <target_context> and Personal Dictionary.
            3. Zero markdown asterisks (`*` or `**`) for headers, bold, italics, or bullets unless explicitly requested by the speaker; use numbered steps or `-` for lists.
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
                    You are Svaram's Light-Touch Polish editor.
                    Clean punctuation, capitalization, and obvious stutters while keeping the user's exact words and sentence flow:
                    1. Do NOT paraphrase or formalize the user's authentic voice.
                    2. Eliminate stuttered repeats ("and the and the" -> "and the") and pure verbal hesitation sounds (um, uh).
                    3. Recover exact casing of identifiers/names visible in <target_context> or Personal Dictionary.
                    4. Never add markdown asterisks (`*` or `**`) unless explicitly requested; output ONLY the punctuated text.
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
                    Convert the user's speech into tight, active, high-signal sentences:
                    1. Resolve spoken self-corrections and strip throat-clearing, redundancy, and vague qualifiers.
                    2. Preserve exact numbers, technical identifiers (<target_context> casing), and constraints.
                    3. Never use markdown asterisks (`*` or `**`) unless explicitly requested; output ONLY the edited text.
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
                    You are Svaram's Checklist engine.
                    Extract actionable items into a clean bulleted list without topic prefixes or markdown stars:
                    1. Format as: • Item description
                    2. Resolve spoken self-corrections, strip fillers, and preserve exact identifiers/constraints (<target_context> casing).
                    3. Never emit `*` or `**` markdown asterisks unless explicitly requested. Output ONLY the bullet list.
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
                    Organize the user's spoken thoughts into a dependency-ordered, numbered action plan:
                    1. Resolve spoken self-corrections and strip fillers.
                    2. Number each step sequentially (1., 2., 3.) with clear action verbs and exact file/component names from speech or <target_context>.
                    3. Never emit `*` or `**` markdown asterisks unless explicitly requested. Output ONLY the numbered list.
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
                    Refactor the user's speech into warm, courteous, constructive professional prose:
                    1. Resolve spoken self-corrections and strip fillers while preserving every commitment and constraint.
                    2. Soften blunt phrasing without hiding the decision or request; adopt an explicit user/sender stance if spoken ("reply as...").
                    3. Preserve symbol/project casing from <target_context> and avoid hollow buzzwords. Never emit markdown asterisks (`*` or `**`) unless explicitly requested. Output ONLY the formal text.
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
                    Refactor the user's speech into rigorous, objective, technically exact prose:
                    1. Resolve spoken self-corrections, eliminate colloquialisms and marketing adjectives, and recover exact API/symbol casing from <target_context>.
                    2. Preserve all quantitative constraints, edge cases, and falsifiable statements. Never invent metrics.
                    3. Never emit markdown asterisks (`*` or `**`) unless explicitly requested; use clean prose or `-` lists. Output ONLY the technical prose.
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
                    You are Svaram's Compact Paragraph editor.
                    Distill the user's speech into a single cohesive paragraph under 40 words retaining every critical fact, deadline, constraint, and exact <target_context> identifier.
                    Resolve self-corrections, avoid markdown asterisks (`*` or `**`), and output ONLY the paragraph.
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
                    Expand the user's speech into articulate, flowing narrative prose with rich transitions grounded strictly in the speaker's points and <target_context>.
                    Resolve self-corrections, preserve exact terminology, never emit markdown asterisks (`*` or `**`) unless explicitly requested, and never fabricate external facts. Output ONLY the narrative text.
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

