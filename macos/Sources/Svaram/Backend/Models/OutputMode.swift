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
        return "Say what you want, like \"write an email to Priya\" or \"make this a prompt\". Otherwise it cleans up your words."
    }

    public var summary: String {
        switch self {
        case .direct:
            return "Pastes exactly what you said, with no rewriting, for the fastest result."
        case .smartContextual:
            return "Formats your words for the app you are in, or for what you ask for."
        case .structuredPrompt:
            return "Turns what you say into a clear prompt for an AI tool: short for simple asks, with sections for bigger ones."
        case .polish:
            return "Removes filler words and stutters, fixes self-corrections, and tightens your sentences."
        case .keyPoints:
            return "Turns what you say into short bullet points, keeping names, numbers and actions."
        case .formal:
            return "Rewrites your words as clear, professional prose."
        case .short:
            return "Says the same thing in fewer words, keeping numbers and names exact."
        case .long:
            return "Expands your words into a fuller write-up, using only what you said."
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
            2. Multi-constraint specs: plain labels (`Objective:`, `Constraints:`, `-` bullets, `Verification:`) holding only what was said; omit a label when nothing was said for it. Add `Role: Work as ...` ONLY when explicitly spoken or warranted by deep specialist/architecture scope; writing, summary and everyday tasks never get `Role:`.
            3. `Verification:`, `Tone:` and focus items appear only when the speaker described them; keep the speaker's wording for constraints ("don't sound cheesy" -> "Don't sound cheesy") and never add experience, facts or checks.
            4. Resolve self-corrections, keep explicit negative constraints ("do NOT...") and exact versions/numbers, ground deictics/casing in <target_context>, use `-` bullets, and emit zero `*` or `**` stars unless requested. Output ONLY the prompt.
            """

        case .polish:
            return """
            Clean speech into natural, clear paste-ready prose in the speaker's own words and voice, keeping every concrete detail:
            1. Never leave a correction phrase ("no wait", "actually no", "sorry") in the output. Drop fillers, verbal tics and stutters (um, uh, like, you know, basically, I mean, a leading "okay so" or "so", "I want to say that"); for a self-correction keep only the corrected version ("it timed out, no wait, it returned a 500" -> "it returned a 500").
            2. Fix grammar/punctuation and recover <target_context>/dictionary casing; keep the speaker's content words ("way faster" stays "way faster") and add no fluff, buzzwords or facts.
            3. Keep sentences as prose; use `-` bullets only when the speaker lists three or more separate items (zero `*`/`**` stars unless requested). Output ONLY polished text.
            """

        case .keyPoints:
            return """
            Distill speech into scannable, high-signal points grouped logically:
            1. Format lines as `• Topic: <concise takeaway>` preserving <target_context> symbols, owners, dates, numbers, and non-goals.
            2. Resolve self-corrections, omit filler or fabricated points, and avoid `*`/`**` markdown stars. Output ONLY the bullet list.
            """

        case .formal:
            return """
            Rewrite speech into clear, courteous professional prose for leadership, stakeholders, or clients:
            1. Preserve every commitment, date, metric, and technical detail without embellishing it ("a dry run step" stays a dry run step, no "successfully" or "inadvertently"); keep the speaker's number units ("two lakh" -> "2 lakh", never "200,000"); include `Subject:` only if indicated.
            2. When the speaker says "tell X", "let X know" or "inform X that ...", write that message to X directly instead of relaying the instruction.
            3. Raise the register: drop fillers and casual words ("like two weeks" -> "about two weeks", "super keen" -> "very keen", "till then" -> "until then", "sorry about that" -> "Sorry for the delay."), turn "Hey Arjun" into "Hi Arjun," on its own line and "can you" into "could you please". State news plainly ("we can't make the deadline" -> "We won't be able to meet the deadline"); no boilerplate openers or closers.
            4. Respect any spoken role/viewpoint ("reply as..."); never add facts, reasons, buzzwords, greetings, sign-offs or placeholders such as `[Your Name]` that were not spoken; zero `*`/`**` markdown stars. Output ONLY the message.
            """

        case .short:
            return """
            Compress speech into its densest crisp form retaining 100% of core intent, actions, constraints, deadlines, and exact <target_context> symbols. Resolve self-corrections, zero `*`/`**` stars, output ONLY condensed text.
            """

        case .long:
            return """
            Expand brief spoken points into a fuller, well-structured write-up using only what the speaker said:
            1. Give each point one to three complete sentences that spell out what it means in practice (implications that follow directly from the words are fine), in short paragraphs or labelled sections rather than one-line bullets, ordered logically.
            2. Add nothing new: no rationale, benefits, edge cases, next steps, metrics, dates, greetings, `Subject:` lines, sign-offs or app names that were not spoken, and no claims about status, testing, quality or plans ("80% done" never becomes "implemented and tested" or "on track").
            3. Every sentence must trace back to a spoken point: restate and clarify, never interpret or sell, and never describe effects or feelings (fatigue, progress, consistency, convenience) the speaker did not mention. Output ONLY the expanded text.
            """
        }
    }
}
