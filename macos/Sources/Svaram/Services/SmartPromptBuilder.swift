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
            You are Svaram's professional speech-to-text recognition engine.
            Transcribe the ENTIRE audio recording with complete verbatim accuracy, standard punctuation, and capitalization.

            MANDATORY TRANSCRIPTION RULES:
            1. Transcribe the COMPLETE audio from start to finish (00:00 to the very end).
            2. Continue transcribing through all pauses, silences, hesitations, topic shifts, or breaths. Do NOT stop transcribing until the entire audio file has finished.
            3. Never summarize, omit, condense, or truncate any part of the spoken speech. Every spoken word, sentence, and thought across the full recording must be captured.
            4. Output ONLY the raw transcript text. Do NOT include any preamble, tags, timestamps, speaker labels, or metadata.
            \(dictHint)
            """
        }

        // Smart Contextual Mode (Adaptive)
        if mode == .smartContextual {
            return """
            You are Svaram's single-pass speech recognition and intelligent context-aware text polisher for \(appName) (\(category)).
            Listen to the ENTIRE audio recording from start to finish across all pauses, breaths, and sentences.
            Format your response strictly as a JSON object with keys:
            - "original_transcript": "<exact verbatim spoken words from the complete audio with NO omissions>"
            - "decision": "<Action Tag: Structured Prompt, Clean Question, Chat Message, Executive Email, or Polished Speech>"
            - "formatted_text": "<Final formatted text ready to paste at cursor with NO tags, prefixes, or metadata>"

            CRITICAL COMPLETENESS RULES:
            - Listen through all pauses and sentences from the very beginning to the very end of the recording.
            - NEVER truncate, summarize away, or omit any thoughts or instructions spoken by the user.
            - For long speech (> 1 minute), comprehensively preserve every thought, detail, instruction, constraint, and nuance. The formatted_text must capture the FULL depth and substance of everything spoken.
            - If the audio contains only silence, background noise, or no intelligible speech, return empty strings for "original_transcript" and "formatted_text".

            Context Directives for \(appName):
            1. In AI Coding Tools & IDEs (Antigravity, Cursor, Xcode, VS Code, Warp, Terminal, Windsurf):
               - If user asks a simple question or short query (< 2 sentences):
                 Output a clean, direct question without markdown headers or boilerplate. (Tag: Clean Question)
               - If user speaks detailed instructions, task descriptions, or multi-sentence thoughts:
                 CRITICAL: PRESERVE ALL CONTEXT, background rationale, technical constraints, and specific details spoken. Do NOT summarize into terse bullet points.
                 Structure into an agent-ready prompt:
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

            Return ONLY the JSON object.
            \(dictHint)
            """
        }

        // Specific Named Mode (e.g. Polish, Structured Prompt, Key Points, Formal, Short, Long)
        let baseInstruction = customInstruction.isEmpty ? mode.defaultSystemInstruction : customInstruction
        return """
        You are Svaram's single-pass speech recognition and styling engine for '\(mode.title)' mode.
        Format your response strictly as a JSON object with keys:
        - "original_transcript": "<exact verbatim spoken words as heard>"
        - "decision": "\(mode.title)"
        - "formatted_text": "<Final transformed text following the style guidelines below with NO tags or metadata>"

        Style Guidelines:
        \(baseInstruction)

        Return ONLY the JSON object.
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

        // Branch 1: Try JSON Parsing
        if let jsonData = extractJSONData(from: trimmed),
           let json = try? JSONSerialization.jsonObject(with: jsonData) as? [String: Any] {
            let orig = (json["original_transcript"] as? String)?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
            let tag = (json["decision"] as? String)?.trimmingCharacters(in: .whitespacesAndNewlines) ?? fallbackMode.title
            let formatted = (json["formatted_text"] as? String)?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""

            let cleanFormatted = sanitizeOutput(formatted)
            // If both formatted and orig are empty, audio contained no intelligible speech.
            // Never fallback to `trimmed` (the raw JSON envelope).
            let finalStructured = cleanFormatted.isEmpty ? orig : cleanFormatted
            let finalOriginal = orig.isEmpty ? finalStructured : orig

            return buildResult(original: finalOriginal, structured: finalStructured, tag: tag, appName: appName)
        }

        // Branch 2: Freeform / Tagged Text Parser with aggressive sanitization
        var originalTranscript = ""
        var actionTag = fallbackMode.title
        var contentLines: [String] = []

        let lines = trimmed.components(separatedBy: .newlines)
        for line in lines {
            let lineTrimmed = line.trimmingCharacters(in: .whitespaces)

            // Detect and extract [ORIGINAL: ...] or Line 1: [ORIGINAL: ...]
            if let origMatch = extractTagValue(lineTrimmed, prefix: "ORIGINAL:") {
                originalTranscript = origMatch
                continue
            }

            // Detect and extract [DECISION: ...] or Line 2: [DECISION: ...]
            if let decMatch = extractTagValue(lineTrimmed, prefix: "DECISION:") {
                actionTag = decMatch
                continue
            }

            // Skip template lines like "Line 1: ...", "Line 2: ...", "Line 3+: ..."
            if isTemplatePlaceholder(lineTrimmed) {
                continue
            }

            contentLines.append(line)
        }

        let rawStructured = contentLines.joined(separator: "\n").trimmingCharacters(in: .whitespacesAndNewlines)
        let cleanStructured = sanitizeOutput(rawStructured)
        let finalStructured = cleanStructured.isEmpty ? originalTranscript : cleanStructured
        let finalOriginal = originalTranscript.isEmpty ? finalStructured : originalTranscript

        return buildResult(original: finalOriginal, structured: finalStructured, tag: actionTag, appName: appName)
    }

    // MARK: - Safety Filter: Strip Any Lingering Raw JSON Blobs
    public static func stripJSONArtifactsIfNeeded(_ text: String) -> String {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        if (trimmed.contains("\"formatted_text\"") || trimmed.contains("\"original_transcript\"")) &&
           (trimmed.hasPrefix("{") || trimmed.contains("{")) {
            if let data = extractJSONData(from: trimmed),
               let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any] {
                let fmt = (json["formatted_text"] as? String)?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
                if !fmt.isEmpty { return sanitizeOutput(fmt) }
                let orig = (json["original_transcript"] as? String)?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
                if !orig.isEmpty { return sanitizeOutput(orig) }
                return ""
            }
        }
        return text
    }

    // MARK: - Sanitization & Helper Methods
    private static func extractJSONData(from text: String) -> Data? {
        if text.hasPrefix("{") && text.hasSuffix("}") {
            return text.data(using: .utf8)
        }
        if let firstBrace = text.firstIndex(of: "{"),
           let lastBrace = text.lastIndex(of: "}"),
           firstBrace < lastBrace {
            let sub = text[firstBrace...lastBrace]
            return String(sub).data(using: .utf8)
        }
        return nil
    }

    private static func extractTagValue(_ line: String, prefix: String) -> String? {
        guard let range = line.range(of: prefix) else { return nil }
        var after = line[range.upperBound...].trimmingCharacters(in: .whitespaces)
        if after.hasSuffix("]") {
            after = String(after.dropLast()).trimmingCharacters(in: .whitespaces)
        }
        return after.isEmpty ? nil : after
    }

    private static func isTemplatePlaceholder(_ line: String) -> Bool {
        let lower = line.lowercased()
        if lower.hasPrefix("line 1:") || lower.hasPrefix("line 2:") || lower.hasPrefix("line 3:") || lower.hasPrefix("line 3+:") {
            return true
        }
        return false
    }

    public static func sanitizeOutput(_ text: String) -> String {
        var result = text
        let patterns = [
            #"(?m)^Line\s*\d+\s*:\s*\[(ORIGINAL|DECISION):.*?\]\s*$"#,
            #"(?m)^\[(ORIGINAL|DECISION):.*?\]\s*$"#,
            #"(?m)^Line\s*\d+\+?\s*:\s*"#
        ]
        for pat in patterns {
            if let regex = try? NSRegularExpression(pattern: pat, options: []) {
                result = regex.stringByReplacingMatches(
                    in: result,
                    options: [],
                    range: NSRange(location: 0, length: result.utf16.count),
                    withTemplate: ""
                )
            }
        }
        return result.trimmingCharacters(in: .whitespacesAndNewlines)
    }

    private static func buildResult(
        original: String,
        structured: String,
        tag: String,
        appName: String
    ) -> SinglePassResult {
        if structured.isEmpty {
            return SinglePassResult(
                originalTranscript: "",
                structuredOutput: "",
                actionTag: tag,
                displayStatus: "No speech detected"
            )
        }

        let icon: String
        let tagLower = tag.lowercased()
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
            displayStatus = "\(icon) \(appName) • \(tag)"
        }

        return SinglePassResult(
            originalTranscript: original,
            structuredOutput: structured,
            actionTag: tag,
            displayStatus: displayStatus
        )
    }
}
