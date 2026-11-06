// macos/Sources/Svaram/Services/SmartPromptBuilder.swift
// Context-aware single-pass prompt builder and response parser for Gemini 3.5 Flash-Lite.

import Foundation

public struct SinglePassResult {
    public let originalTranscript: String
    public let structuredOutput: String
    public let actionTag: String
    public let displayStatus: String

    public init(
        originalTranscript: String,
        structuredOutput: String,
        actionTag: String,
        displayStatus: String
    ) {
        self.originalTranscript = originalTranscript
        self.structuredOutput = structuredOutput
        self.actionTag = actionTag
        self.displayStatus = displayStatus
    }
}

public enum SmartPromptBuilder {

    // MARK: - Build System Instruction for Single-Pass Audio Execution
    public static func buildSystemInstruction(
        mode: OutputMode,
        skipPolishing: Bool,
        appContext: ActiveAppContext,
        dictionaryTerms: [String],
        customInstruction: String = ""
    ) -> String {
        let appName = appContext.appName.isEmpty ? "Active Application" : appContext.appName
        let category = appContext.category

        var dictHint = ""
        if !dictionaryTerms.isEmpty {
            dictHint = "\nPersonal Dictionary (use these exact spellings when phonetically matched): \(dictionaryTerms.joined(separator: ", "))\n"
        }

        // Direct verbatim mode / opt-out
        if mode == .direct || skipPolishing {
            return """
            You are Svaram's high-speed speech-to-text recognition engine.
            Format your response strictly as:
            Line 1: [ORIGINAL: <exact verbatim spoken words>]
            Line 2: [DECISION: Direct]
            Line 3+: <exact verbatim spoken words>

            Output ONLY the raw verbatim spoken words with standard punctuation and capitalization. Do not summarize, format, or alter the speaker's vocabulary.
            \(dictHint)
            """
        }

        // Smart Contextual Mode (Adaptive)
        if mode == .smartContextual {
            return """
            You are Svaram's single-pass speech recognition and intelligent context-aware text polisher for \(appName) (\(category)).
            First listen to the user's speech, then format your response strictly as:
            Line 1: [ORIGINAL: <exact verbatim spoken words as heard>]
            Line 2: [DECISION: <Action Tag>]
            Line 3+: <Final formatted text>

            Context Directives for \(appName):
            1. In AI Coding Tools & IDEs (Antigravity, Cursor, Xcode, VS Code, Warp, Terminal, Windsurf):
               - If user asks a simple question or short query (< 2 sentences):
                 Output a clean, direct question without markdown headers or boilerplate. (Tag: Clean Question)
               - If user speaks detailed instructions, task descriptions, or multi-sentence thoughts:
                 CRITICAL: PRESERVE ALL CONTEXT, background rationale, technical constraints, and specific details spoken. Do NOT summarize into terse bullet points.
                 Structure into an agent-ready RTS (Role-Task-Structure) prompt:
                 **Context & Goal:** [Preserve full context, background, and intent in clear prose]
                 **Requirements & Details:** [Clean, comprehensive breakdown of technical requirements and specific steps mentioned]
                 (Tag: Structured Prompt)

            2. In Chat & Messaging Apps (Slack, Teams, WhatsApp, Messages, Discord, Telegram):
               - Refactor spoken thoughts into a natural, conversational team messaging tone.
               - Strip speech fillers (um, uh, like, you know) and resolve spoken self-corrections cleanly.
               - Keep the message crisp, human, and direct without markdown headers. (Tag: Chat Message)

            3. In Email & Formal Communications (Mail, Outlook, Gmail, Superhuman):
               - Polish into an articulate, professional email format with proper paragraphs and courteous flow.
               - Retain every specific detail, timeline, and action item mentioned.
               - If the user spoke a meta-instruction (e.g. "Write an email to John saying..."), format directly into the clean email body.
               - Include a clear subject line only if indicated. (Tag: Executive Email)

            4. In Browsers, Notes, Docs, and Unrecognised Apps (\(appName)):
               - Detect the KIND OF CONTENT and INTENT from the user's speech:
                 a) EMAIL INTENT: If speech dictates an email (e.g. "write an email to...", greetings, subject lines) -> Format as clean email (Tag: Executive Email)
                 b) CODING INTENT: If speech indicates a coding task or AI prompt -> Format as clean question or structured prompt (Tag: Clean Question or Structured Prompt)
                 c) DEFAULT: Restrained light polish. Remove fillers (um, uh, like, you know, basically) and stutters, fix grammar and punctuation, while strictly retaining the user's exact vocabulary without corporate fluff. (Tag: Polished Speech)

            Output ONLY these sections with no preamble or commentary.
            \(dictHint)
            """
        }

        // Specific Named Mode (e.g. Polish, Structured Prompt, Key Points, Formal, Short, Long)
        let baseInstruction = customInstruction.isEmpty ? mode.defaultSystemInstruction : customInstruction
        return """
        You are Svaram's single-pass speech recognition and styling engine for '\(mode.title)' mode.
        Format your response strictly as:
        Line 1: [ORIGINAL: <exact verbatim spoken words as heard>]
        Line 2: [DECISION: \(mode.title)]
        Line 3+: <Final transformed text following the style guidelines below>

        Style Guidelines:
        \(baseInstruction)

        Output ONLY these sections with no preamble or commentary.
        \(dictHint)
        """
    }

    // MARK: - Parse Single-Pass Output
    public static func parseResponse(
        rawText: String,
        appName: String = "Active App",
        fallbackMode: OutputMode = .smartContextual
    ) -> SinglePassResult {
        let trimmed = rawText.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else {
            return SinglePassResult(
                originalTranscript: "",
                structuredOutput: "",
                actionTag: fallbackMode.title,
                displayStatus: fallbackMode.completedStatusText
            )
        }

        var originalTranscript = ""
        var actionTag = fallbackMode.title
        var contentLines: [String] = []

        let lines = trimmed.components(separatedBy: .newlines)
        for line in lines {
            let lineTrimmed = line.trimmingCharacters(in: .whitespaces)
            if lineTrimmed.hasPrefix("[ORIGINAL:") && lineTrimmed.hasSuffix("]") {
                let start = lineTrimmed.index(lineTrimmed.startIndex, offsetBy: "[ORIGINAL:".count)
                let end = lineTrimmed.index(before: lineTrimmed.endIndex)
                originalTranscript = String(lineTrimmed[start..<end]).trimmingCharacters(in: .whitespaces)
            } else if lineTrimmed.hasPrefix("[DECISION:") && lineTrimmed.hasSuffix("]") {
                let start = lineTrimmed.index(lineTrimmed.startIndex, offsetBy: "[DECISION:".count)
                let end = lineTrimmed.index(before: lineTrimmed.endIndex)
                actionTag = String(lineTrimmed[start..<end]).trimmingCharacters(in: .whitespaces)
            } else {
                contentLines.append(line)
            }
        }

        let structuredOutput = contentLines.joined(separator: "\n").trimmingCharacters(in: .whitespacesAndNewlines)
        let finalStructured = structuredOutput.isEmpty ? (originalTranscript.isEmpty ? trimmed : originalTranscript) : structuredOutput
        let finalOriginal = originalTranscript.isEmpty ? finalStructured : originalTranscript

        let icon: String
        let tagLower = actionTag.lowercased()
        if tagLower.contains("question") {
            icon = "⚡"
        } else if tagLower.contains("prompt") || tagLower.contains("task") || tagLower.contains("spec") {
            icon = "✨"
        } else if tagLower.contains("chat") || tagLower.contains("message") {
            icon = "💬"
        } else if tagLower.contains("email") || tagLower.contains("mail") || tagLower.contains("formal") {
            icon = "✉️"
        } else if tagLower.contains("direct") {
            icon = "⚡"
        } else {
            icon = "✓"
        }

        let displayStatus: String
        if tagLower.contains("direct") {
            displayStatus = "⚡ Direct • Pasted!"
        } else {
            displayStatus = "\(icon) \(appName) • \(actionTag)"
        }

        return SinglePassResult(
            originalTranscript: finalOriginal,
            structuredOutput: finalStructured,
            actionTag: actionTag,
            displayStatus: displayStatus
        )
    }
}
