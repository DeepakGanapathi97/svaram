import Foundation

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
        case .keyPoints: return "Key Points"
        case .formal: return "Formal"
        case .short: return "Short"
        case .long: return "Long"
        }
    }

    /// Modes shown directly in the mode picker; the rest sit under "More".
    public static let primaryPickerModes: [OutputMode] = [.smartContextual, .direct, .polish, .structuredPrompt]
    public static let morePickerModes: [OutputMode] = [.keyPoints, .formal, .short, .long]

    public var shortLabel: String {
        switch self {
        case .direct: return "Direct"
        case .smartContextual: return "Smart"
        case .structuredPrompt: return "Prompt"
        case .polish: return "Polish"
        case .keyPoints: return "Key Points"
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

    public var svaramIconName: String {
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

    public var hasSubPresets: Bool {
        ModeStylePreset.presets(for: self).count > 1
    }

    /// One plain sentence shown under the mode picker: what this mode does to your words.
    public var pickerDescription: String {
        switch self {
        case .smartContextual: return "Shapes your words for the app you are in: a prompt in AI tools, a message in chat, an email in Mail."
        case .direct: return "Types exactly what you said, with punctuation and no rewriting."
        case .polish: return "Removes filler words and stutters, fixes self-corrections, and tightens your sentences."
        case .structuredPrompt: return "Turns what you say into a clear prompt with the goal, constraints and checks."
        case .keyPoints: return "Condenses what you say into short bullet points with the key details and actions."
        case .formal: return "Rewrites your words as clear, professional prose."
        case .short: return "Says the same thing in fewer words, keeping numbers and names exact."
        case .long: return "Expands your words into a fuller, structured write-up of what you raised."
        }
    }

    /// The picker line inside Studio, where there is no target app: Smart follows spoken cues.
    public var studioPickerDescription: String {
        guard self == .smartContextual else { return pickerDescription }
        return "Follows what you ask for: say \"write an email to Priya…\" or \"turn this into a prompt…\". Without a cue it polishes your words."
    }

    public var summary: String {
        switch self {
        case .direct:
            return "Pastes exactly what you said, with no rewriting, for the fastest result."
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
        case .direct: return "Transcript pasted"
        case .smartContextual: return "Adapted and pasted"
        case .structuredPrompt: return "Prompt pasted"
        case .polish: return "Polished and pasted"
        case .keyPoints: return "Key points pasted"
        case .formal: return "Formal text pasted"
        case .short: return "Summary pasted"
        case .long: return "Expanded text pasted"
        }
    }

    public var copiedStatusText: String {
        switch self {
        case .direct: return "Transcript copied"
        case .smartContextual: return "Adapted and copied"
        case .structuredPrompt: return "Prompt copied"
        case .polish: return "Polished and copied"
        case .keyPoints: return "Key points copied"
        case .formal: return "Formal text copied"
        case .short: return "Summary copied"
        case .long: return "Expanded text copied"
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
