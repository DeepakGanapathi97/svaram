import Foundation
import SvaramModels

public struct SinglePassResult: Sendable {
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

/// Parses single-pass JSON envelopes, truncated streams, and legacy tagged outputs.
public enum ResponseParser {
    public static func parseResponse(
        rawText: String,
        appName: String = "Active App",
        fallbackMode: OutputMode = .smartContextual,
        appContext: ActiveAppContext = .empty,
        customInstruction: String = "",
        isCustomInstructionExplicit: Bool? = nil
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

        let explicitCustom = isCustomInstructionExplicit
            ?? !ModeStylePreset.isBuiltInSystemInstruction(customInstruction, for: fallbackMode)

        if let jsonData = extractJSONData(from: trimmed),
           let json = try? JSONSerialization.jsonObject(with: jsonData) as? [String: Any],
           looksLikeEnvelopeDictionary(json, fallbackMode: fallbackMode) {
            let orig = MarkdownSanitizer.sanitizeOutput((json["original_transcript"] as? String) ?? "", allowMarkdownStars: true)
            let tag = ((json["decision"] as? String)?.trimmingCharacters(in: .whitespacesAndNewlines)).flatMap { $0.isEmpty ? nil : $0 } ?? fallbackMode.title
            let allowStars = fallbackMode == .direct || MarkdownSanitizer.shouldAllowMarkdownStars(
                appContext: appContext,
                customInstruction: customInstruction,
                spokenOrSourceText: orig,
                isCustomInstructionExplicit: explicitCustom
            )
            let cleanFormatted = MarkdownSanitizer.stripAIDashes(
                MarkdownSanitizer.sanitizeOutput(
                    (json["formatted_text"] as? String) ?? "",
                    allowMarkdownStars: allowStars
                ),
                allowAIDashes: fallbackMode == .direct
            )

            let finalStructured = cleanFormatted.isEmpty ? orig : cleanFormatted
            let finalOriginal = orig.isEmpty ? finalStructured : orig

            return buildResult(original: finalOriginal, structured: finalStructured, tag: tag, appName: appName)
        }

        if looksLikeTruncatedEnvelope(trimmed),
           let recovered = recoverEnvelopeFields(from: trimmed, fallbackMode: fallbackMode) {
            let cleanOrig = MarkdownSanitizer.sanitizeOutput(recovered.original, allowMarkdownStars: true)
            let allowStars = fallbackMode == .direct || MarkdownSanitizer.shouldAllowMarkdownStars(
                appContext: appContext,
                customInstruction: customInstruction,
                spokenOrSourceText: cleanOrig,
                isCustomInstructionExplicit: explicitCustom
            )
            let cleanFormatted = MarkdownSanitizer.stripAIDashes(
                MarkdownSanitizer.sanitizeOutput(recovered.formatted, allowMarkdownStars: allowStars),
                allowAIDashes: fallbackMode == .direct
            )
            let finalStructured = cleanFormatted.isEmpty ? cleanOrig : cleanFormatted
            let finalOriginal = cleanOrig.isEmpty ? finalStructured : cleanOrig
            return buildResult(original: finalOriginal, structured: finalStructured, tag: recovered.decision, appName: appName)
        }

        if fallbackMode == .direct {
            return buildResult(original: trimmed, structured: trimmed, tag: fallbackMode.title, appName: appName)
        }

        var originalTranscript = ""
        var actionTag = fallbackMode.title
        var contentLines: [String] = []

        for line in trimmed.components(separatedBy: .newlines) {
            let lineTrimmed = line.trimmingCharacters(in: .whitespaces)
            if let origMatch = extractTagValue(lineTrimmed, prefix: "ORIGINAL:") {
                originalTranscript = origMatch
                continue
            }
            if let decMatch = extractTagValue(lineTrimmed, prefix: "DECISION:") {
                actionTag = decMatch
                continue
            }
            if isTemplatePlaceholder(lineTrimmed) {
                continue
            }
            contentLines.append(line)
        }

        let rawStructured = contentLines.joined(separator: "\n").trimmingCharacters(in: .whitespacesAndNewlines)
        let allowStars = fallbackMode == .direct || MarkdownSanitizer.shouldAllowMarkdownStars(
            appContext: appContext,
            customInstruction: customInstruction,
            spokenOrSourceText: originalTranscript.isEmpty ? rawStructured : originalTranscript,
            isCustomInstructionExplicit: explicitCustom
        )
        let cleanStructured = MarkdownSanitizer.stripAIDashes(
            MarkdownSanitizer.sanitizeOutput(rawStructured, allowMarkdownStars: allowStars),
            allowAIDashes: fallbackMode == .direct
        )
        let finalStructured = cleanStructured.isEmpty ? originalTranscript : cleanStructured
        let finalOriginal = originalTranscript.isEmpty ? finalStructured : originalTranscript

        return buildResult(original: finalOriginal, structured: finalStructured, tag: actionTag, appName: appName)
    }

    public static func stripJSONArtifactsIfNeeded(_ text: String, allowMarkdownStars: Bool = false) -> String {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        if trimmed == "[SILENT]" || trimmed == "`[SILENT]`" || trimmed.lowercased() == "[silent]" {
            return ""
        }
        if looksLikeTruncatedEnvelope(trimmed) {
            if let data = extractJSONData(from: trimmed),
               let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any] {
                let fmt = MarkdownSanitizer.stripAIDashes(
                    MarkdownSanitizer.sanitizeOutput((json["formatted_text"] as? String) ?? "", allowMarkdownStars: allowMarkdownStars)
                )
                if !fmt.isEmpty { return fmt }
                let orig = MarkdownSanitizer.sanitizeOutput((json["original_transcript"] as? String) ?? "", allowMarkdownStars: true)
                if !orig.isEmpty { return orig }
                return ""
            }
            if let recovered = recoverEnvelopeFields(from: trimmed, fallbackMode: .smartContextual) {
                let fmt = MarkdownSanitizer.stripAIDashes(
                    MarkdownSanitizer.sanitizeOutput(recovered.formatted, allowMarkdownStars: allowMarkdownStars)
                )
                if !fmt.isEmpty { return fmt }
                let orig = MarkdownSanitizer.sanitizeOutput(recovered.original, allowMarkdownStars: true)
                if !orig.isEmpty { return orig }
                return ""
            }
        }
        return text
    }

    private static func looksLikeEnvelopeDictionary(_ json: [String: Any], fallbackMode: OutputMode) -> Bool {
        if json["formatted_text"] != nil || json["original_transcript"] != nil {
            return true
        }
        return fallbackMode != .direct && json["decision"] != nil
    }

    private static func looksLikeTruncatedEnvelope(_ text: String) -> Bool {
        let hasBrace = text.hasPrefix("{") || text.contains("{")
        guard hasBrace else { return false }
        return text.contains("\"formatted_text\"") || text.contains("\"original_transcript\"")
    }

    private static func recoverEnvelopeFields(
        from rawText: String,
        fallbackMode: OutputMode
    ) -> (original: String, decision: String, formatted: String)? {
        let orig = extractJSONStringField("original_transcript", from: rawText)
        let fmt = extractJSONStringField("formatted_text", from: rawText)
        guard orig != nil || fmt != nil else { return nil }
        let dec = extractJSONStringField("decision", from: rawText)?
            .trimmingCharacters(in: .whitespacesAndNewlines)
        return (
            original: (orig ?? "").trimmingCharacters(in: .whitespacesAndNewlines),
            decision: (dec?.isEmpty == false ? dec! : fallbackMode.title),
            formatted: (fmt ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
        )
    }

    private static func extractJSONStringField(_ field: String, from rawText: String) -> String? {
        let needle = "\"\(field)\""
        var searchStart = rawText.startIndex
        var valueStart: String.Index? = nil

        while searchStart < rawText.endIndex,
              let keyRange = rawText.range(of: needle, range: searchStart..<rawText.endIndex) {
            var backslashCount = 0
            var probe = keyRange.lowerBound
            while probe > rawText.startIndex {
                let prev = rawText.index(before: probe)
                if rawText[prev] == "\\" {
                    backslashCount += 1
                    probe = prev
                } else {
                    break
                }
            }
            if backslashCount % 2 != 0 {
                searchStart = keyRange.upperBound
                continue
            }

            var idx = keyRange.upperBound
            while idx < rawText.endIndex && rawText[idx].isWhitespace {
                idx = rawText.index(after: idx)
            }
            guard idx < rawText.endIndex, rawText[idx] == ":" else {
                searchStart = keyRange.upperBound
                continue
            }
            idx = rawText.index(after: idx)
            while idx < rawText.endIndex && rawText[idx].isWhitespace {
                idx = rawText.index(after: idx)
            }
            guard idx < rawText.endIndex, rawText[idx] == "\"" else {
                searchStart = keyRange.upperBound
                continue
            }
            valueStart = rawText.index(after: idx)
            break
        }

        guard var idx = valueStart else { return nil }

        var out = ""
        var escaping = false
        while idx < rawText.endIndex {
            let ch = rawText[idx]
            if escaping {
                escaping = false
                switch ch {
                case "\"": out.append("\"")
                case "\\": out.append("\\")
                case "/": out.append("/")
                case "b": out.append("\u{08}")
                case "f": out.append("\u{0C}")
                case "n": out.append("\n")
                case "r": out.append("\r")
                case "t": out.append("\t")
                case "u":
                    let hexStart = rawText.index(after: idx)
                    if let hexEnd = rawText.index(hexStart, offsetBy: 4, limitedBy: rawText.endIndex),
                       let scalarVal = UInt32(rawText[hexStart..<hexEnd], radix: 16),
                       let scalar = UnicodeScalar(scalarVal) {
                        out.append(Character(scalar))
                        idx = hexEnd
                        continue
                    } else {
                        out.append("u")
                    }
                default:
                    out.append(ch)
                }
                idx = rawText.index(after: idx)
                continue
            }

            if ch == "\\" {
                escaping = true
                idx = rawText.index(after: idx)
                continue
            }
            if ch == "\"" {
                return out
            }
            out.append(ch)
            idx = rawText.index(after: idx)
        }

        if out.hasSuffix("```") {
            out = String(out.dropLast(3)).trimmingCharacters(in: .whitespacesAndNewlines)
        }
        return out
    }

    private static func extractJSONData(from text: String) -> Data? {
        if text.hasPrefix("{") && text.hasSuffix("}") {
            return text.data(using: .utf8)
        }
        if let firstBrace = text.firstIndex(of: "{"),
           let lastBrace = text.lastIndex(of: "}"),
           firstBrace < lastBrace {
            return String(text[firstBrace...lastBrace]).data(using: .utf8)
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
        let templatePrefixes = ["line 1:", "line 2:", "line 3:", "line 3+:"]
        guard templatePrefixes.contains(where: { lower.hasPrefix($0) }) else {
            return false
        }
        return lower.contains("[original:") || lower.contains("[decision:") || lower.contains("[structured") || lower.contains("[verbatim")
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

        let tagLower = tag.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        let isDirectVerbatim = (tagLower == "direct" || tagLower == "direct transcript")
        let statusTag = isDirectVerbatim ? "Direct Transcript" : tag
        let trimmedApp = appName.trimmingCharacters(in: .whitespacesAndNewlines)
        let displayStatus = trimmedApp.isEmpty ? statusTag : "\(trimmedApp) • \(statusTag)"

        return SinglePassResult(
            originalTranscript: original,
            structuredOutput: structured,
            actionTag: tag,
            displayStatus: displayStatus
        )
    }
}

public extension SmartPromptBuilder {
    static func parseResponse(
        rawText: String,
        appName: String = "Active App",
        fallbackMode: OutputMode = .smartContextual,
        appContext: ActiveAppContext = .empty,
        customInstruction: String = "",
        isCustomInstructionExplicit: Bool? = nil
    ) -> SinglePassResult {
        ResponseParser.parseResponse(
            rawText: rawText,
            appName: appName,
            fallbackMode: fallbackMode,
            appContext: appContext,
            customInstruction: customInstruction,
            isCustomInstructionExplicit: isCustomInstructionExplicit
        )
    }

    static func stripJSONArtifactsIfNeeded(_ text: String, allowMarkdownStars: Bool = false) -> String {
        ResponseParser.stripJSONArtifactsIfNeeded(text, allowMarkdownStars: allowMarkdownStars)
    }
}
