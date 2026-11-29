import Foundation

// MARK: - Structured Prompt Format Presets (Configurable in Preferences)
public enum PromptStructurePreset: String, CaseIterable, Codable, Identifiable, Sendable {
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
            return "Update SmartPromptBuilder.swift to infer dynamic agent personas and run swift test to verify..."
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
public struct ModeStylePreset: Identifiable, Codable, Equatable, Sendable {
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
                    title: "Direct Verbatim",
                    badge: "No Rewriting",
                    subtitle: "Pastes exactly what you said, with no rewriting, for the fastest result.",
                    previewExample: "I'm just testing how fast this transcription is.",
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
                    subtitle: "Use your own custom system instructions for Key Points mode below.",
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
