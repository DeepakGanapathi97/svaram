import Foundation
import SvaramModels

/// Code-block-preserving output sanitization and markdown-star removal.
public enum MarkdownSanitizer {
    private static let explicitMarkdownRequestRegex = try? NSRegularExpression(
        pattern: #"\b(?:format|output|write|render|convert|return|emit|send)\s+(?:it\s+|this\s+|the\s+\w+\s+|output\s+)?(?:in|as|with|to)\s+(?:standard\s+)?markdown\b|\b(?:use|add|include|keep)\s+(?:markdown\s+(?:bold|formatting|headers?|headings?|stars?|bullets?|asterisks?)|bold\s+(?:headers?|headings?|labels?|titles?)|asterisk\s+bullets?|markdown\s+stars?)\b|\bmake\s+(?:headers?|headings?|titles?|labels?)\s+bold\b"#,
        options: []
    )
    private static let customBoldExampleRegex = try? NSRegularExpression(
        pattern: #"\*\*[A-Za-z][^*\n`]{0,40}\*\*"#,
        options: []
    )
    private static let starBulletRegex = try? NSRegularExpression(
        pattern: #"^([ \t]*)\*([ \t]+)(.*)$"#,
        options: []
    )
    private static let starDanglingHeadingRegex = try? NSRegularExpression(
        pattern: #"^([ \t]*)\*\*([A-Za-z][A-Za-z0-9 &/\-]{0,40}:)"#,
        options: []
    )
    private static let defaultNestedBoldItalicRegex = try? NSRegularExpression(
        pattern: "(?<![\\w/\\\\*])\\*\\*([^\\s*/\\n][^\\n]*?)\\*([\\p{L}\\p{N}\"'(\u{E001}][^\\n]*?[^\\s*/\\n+\\-=<>|&(\\[{\\\\])\\*\\*\\*(?![\\w/\\\\*])",
        options: []
    )
    private static let defaultTripleStarRegex = try? NSRegularExpression(
        pattern: "(?<![\\w/\\\\*])\\*\\*\\*([^\\s*/\\n][^\\n]*?[^\\s*/\\n]|[^\\s*/\\n])\\*\\*\\*(?![\\w/\\\\*])",
        options: []
    )
    private static let defaultBoldStarRegex = try? NSRegularExpression(
        pattern: "(?<![\\w/\\\\*])\\*\\*(?![\\s*/])([^\\n]*?[^\\s*/\\n\\\\]|[^\\s*/\\n\\\\])\\*\\*(?![\\w/\\\\*])",
        options: []
    )
    private static let defaultItalicStarRegex = try? NSRegularExpression(
        pattern: "(?<![\\w/\\\\*])\\*([\\p{L}\\p{N}\"'(\u{E001}](?:[^\\n]*?[^\\s*/\\n+\\-=<>|&(\\[{\\\\])?)\\*(?![\\w/\\\\*])",
        options: []
    )
    private static let sanitizeArtifactRegexes: [NSRegularExpression] = [
        #"(?m)^Line\s*\d+\+?\s*:\s*\[(ORIGINAL|DECISION):.*?\]\s*$"#,
        #"(?m)^\[(ORIGINAL|DECISION):.*?\]\s*$"#
    ].compactMap { try? NSRegularExpression(pattern: $0, options: []) }
    private static let leadingAIDashRegex = try? NSRegularExpression(pattern: #"(?m)^([ \t]*)[—–][ \t]+"#)
    private static let punctuationAIDashRegex = try? NSRegularExpression(pattern: #"([.,:;!?])[ \t]*[—–][ \t]*"#)
    private static let trailingAIDashRegex = try? NSRegularExpression(pattern: #"[ \t]*[—–][ \t]*(?=\r?\n|$)"#)
    private static let inlineAIDashRegex = try? NSRegularExpression(pattern: #"[ \t]*—[ \t]*|[ \t]+(?:–|--)[ \t]+"#)

    public static func shouldAllowMarkdownStars(
        appContext: ActiveAppContext = .empty,
        customInstruction: String = "",
        spokenOrSourceText: String = "",
        isCustomInstructionExplicit: Bool = false
    ) -> Bool {
        _ = appContext
        let lowerText = spokenOrSourceText.lowercased()
        let hasMarkdownCue = lowerText.contains("markdown")
            || lowerText.contains("bold")
            || lowerText.contains("star")
            || lowerText.contains("asterisk")
            || lowerText.contains("bullet")
            || lowerText.contains("header")
            || lowerText.contains("heading")
        if hasMarkdownCue, let regex = explicitMarkdownRequestRegex {
            let nsText = lowerText as NSString
            let matches = regex.matches(in: lowerText, options: [], range: NSRange(location: 0, length: nsText.length))
            for match in matches {
                let prefixStart = max(0, match.range.location - 24)
                let prefixRange = NSRange(location: prefixStart, length: match.range.location - prefixStart)
                let prefix = nsText.substring(with: prefixRange)
                let negated = prefix.contains("don't ")
                    || prefix.contains("do not ")
                    || prefix.contains("never ")
                    || prefix.contains("without ")
                    || prefix.contains("not ")
                    || prefix.contains("avoid ")
                if !negated {
                    return true
                }
            }
        }

        if isCustomInstructionExplicit {
            let trimmedCustom = customInstruction.trimmingCharacters(in: .whitespacesAndNewlines)
            if !trimmedCustom.isEmpty {
                let customLower = trimmedCustom.lowercased()
                let forbidsMarkdown = customLower.contains("no bold")
                    || customLower.contains("without bold")
                    || customLower.contains("no markdown")
                    || customLower.contains("zero markdown")
                    || customLower.contains("avoid markdown")
                    || customLower.contains("never emit markdown")
                    || customLower.contains("never use markdown")
                    || customLower.contains("never add markdown")
                    || customLower.contains("no asterisks")
                    || customLower.contains("zero asterisks")
                    || customLower.contains("avoid asterisks")
                if !forbidsMarkdown {
                    if trimmedCustom.contains("**"),
                       let boldExampleRegex = customBoldExampleRegex,
                       boldExampleRegex.firstMatch(in: trimmedCustom, options: [], range: NSRange(location: 0, length: trimmedCustom.utf16.count)) != nil {
                        return true
                    }
                    if customLower.contains("in markdown")
                        || customLower.contains("as markdown")
                        || customLower.contains("markdown bold")
                        || customLower.contains("bold headers")
                        || customLower.contains("bold headings") {
                        return true
                    }
                }
            }
        }

        return false
    }

    private static func selectSentinels(for text: String) -> (open: String, close: String) {
        let candidates = [
            ("\u{E001}", "\u{E002}"),
            ("\u{F001}", "\u{F002}"),
            ("\u{F011}", "\u{F012}")
        ]
        for pair in candidates where !text.contains(pair.0) && !text.contains(pair.1) {
            return pair
        }
        return ("\u{E001}", "\u{E002}")
    }

    private static func maskProtectedCode(
        in text: String,
        sentinelOpen: String,
        sentinelClose: String
    ) -> (masked: String, protectedTokens: [String]) {
        var protectedTokens: [String] = []
        var masked = ""
        masked.reserveCapacity(text.count)

        var idx = text.startIndex
        while idx < text.endIndex {
            if text[idx...].hasPrefix("```") {
                let searchStart = text.index(idx, offsetBy: 3)
                if let endRange = text[searchStart...].range(of: "```") {
                    let tokenIdx = protectedTokens.count
                    protectedTokens.append(String(text[idx..<endRange.upperBound]))
                    masked.append("\(sentinelOpen)\(tokenIdx)\(sentinelClose)")
                    idx = endRange.upperBound
                    continue
                }
            }
            if text[idx] == "`" {
                let afterTick = text.index(after: idx)
                let lineEnd = text[afterTick...].firstIndex(of: "\n") ?? text.endIndex
                if let closeTick = text[afterTick..<lineEnd].firstIndex(of: "`") {
                    let closeUpper = text.index(after: closeTick)
                    let tokenIdx = protectedTokens.count
                    protectedTokens.append(String(text[idx..<closeUpper]))
                    masked.append("\(sentinelOpen)\(tokenIdx)\(sentinelClose)")
                    idx = closeUpper
                    continue
                }
            }
            masked.append(text[idx])
            idx = text.index(after: idx)
        }
        return (masked, protectedTokens)
    }

    private static func unmaskProtectedCode(
        in text: String,
        protectedTokens: [String],
        sentinelOpen: String,
        sentinelClose: String
    ) -> String {
        var result = text
        for (tokenIdx, rawToken) in protectedTokens.enumerated() {
            result = result.replacingOccurrences(of: "\(sentinelOpen)\(tokenIdx)\(sentinelClose)", with: rawToken)
        }
        return result
    }

    public static func stripUnauthorizedMarkdownStars(
        _ text: String,
        allowMarkdownStars: Bool = false
    ) -> String {
        if allowMarkdownStars || !text.contains("*") {
            return text
        }

        let (sentinelOpen, sentinelClose) = selectSentinels(for: text)
        let (masked, protectedTokens) = maskProtectedCode(in: text, sentinelOpen: sentinelOpen, sentinelClose: sentinelClose)

        let lines = masked.components(separatedBy: "\n")
        var inBlockComment = false
        var processedLines: [String] = []
        processedLines.reserveCapacity(lines.count)

        for var line in lines {
            let trimmed = line.trimmingCharacters(in: .whitespaces)
            let enteredComment: Bool = {
                guard let openRange = line.range(of: "/*") else { return false }
                return !line[openRange.upperBound...].contains("*/")
            }()

            if inBlockComment {
                processedLines.append(line)
                if line.contains("*/") {
                    inBlockComment = false
                }
                continue
            }
            if enteredComment {
                inBlockComment = true
                processedLines.append(line)
                continue
            }

            if !trimmed.hasPrefix("*/") && !trimmed.hasPrefix("/*"), let bRegex = starBulletRegex {
                let nsRange = NSRange(location: 0, length: line.utf16.count)
                line = bRegex.stringByReplacingMatches(in: line, options: [], range: nsRange, withTemplate: "$1-$2$3")
            }
            processedLines.append(line)
        }

        var result = processedLines.joined(separator: "\n")

        let nestedRegex: NSRegularExpression?
        let tripleRegex: NSRegularExpression?
        let boldRegex: NSRegularExpression?
        let italicRegex: NSRegularExpression?
        if sentinelOpen == "\u{E001}" {
            nestedRegex = defaultNestedBoldItalicRegex
            tripleRegex = defaultTripleStarRegex
            boldRegex = defaultBoldStarRegex
            italicRegex = defaultItalicStarRegex
        } else {
            let nestedBoldItalicPattern = "(?<![\\w/\\\\*])\\*\\*([^\\s*/\\n][^\\n]*?)\\*([\\p{L}\\p{N}\"'(\(sentinelOpen)][^\\n]*?[^\\s*/\\n+\\-=<>|&(\\[{\\\\])\\*\\*\\*(?![\\w/\\\\*])"
            let triplePattern = "(?<![\\w/\\\\*])\\*\\*\\*([^\\s*/\\n][^\\n]*?[^\\s*/\\n]|[^\\s*/\\n])\\*\\*\\*(?![\\w/\\\\*])"
            let boldPattern = "(?<![\\w/\\\\*])\\*\\*(?![\\s*/])([^\\n]*?[^\\s*/\\n\\\\]|[^\\s*/\\n\\\\])\\*\\*(?![\\w/\\\\*])"
            let italicPattern = "(?<![\\w/\\\\*])\\*([\\p{L}\\p{N}\"'(\(sentinelOpen)](?:[^\\n]*?[^\\s*/\\n+\\-=<>|&(\\[{\\\\])?)\\*(?![\\w/\\\\*])"
            nestedRegex = try? NSRegularExpression(pattern: nestedBoldItalicPattern, options: [])
            tripleRegex = try? NSRegularExpression(pattern: triplePattern, options: [])
            boldRegex = try? NSRegularExpression(pattern: boldPattern, options: [])
            italicRegex = try? NSRegularExpression(pattern: italicPattern, options: [])
        }

        if let nestedRegex {
            result = nestedRegex.stringByReplacingMatches(
                in: result,
                options: [],
                range: NSRange(location: 0, length: result.utf16.count),
                withTemplate: "$1$2"
            )
        }
        if let tripleRegex {
            result = tripleRegex.stringByReplacingMatches(
                in: result,
                options: [],
                range: NSRange(location: 0, length: result.utf16.count),
                withTemplate: "$1"
            )
        }

        for _ in 0..<3 {
            var updated = result
            if let bRegex = boldRegex {
                updated = bRegex.stringByReplacingMatches(
                    in: updated,
                    options: [],
                    range: NSRange(location: 0, length: updated.utf16.count),
                    withTemplate: "$1"
                )
            }
            if let iRegex = italicRegex {
                updated = iRegex.stringByReplacingMatches(
                    in: updated,
                    options: [],
                    range: NSRange(location: 0, length: updated.utf16.count),
                    withTemplate: "$1"
                )
            }
            if updated == result {
                break
            }
            result = updated
        }

        if result.contains("**"), let danglingRegex = starDanglingHeadingRegex {
            let finalLines = result.components(separatedBy: "\n").map { line -> String in
                guard line.contains("**") else { return line }
                let nsRange = NSRange(location: 0, length: line.utf16.count)
                if let match = danglingRegex.firstMatch(in: line, options: [], range: nsRange),
                   let swiftRange = Range(match.range, in: line) {
                    let suffix = line[swiftRange.upperBound...]
                    if !suffix.contains("**") {
                        return danglingRegex.stringByReplacingMatches(in: line, options: [], range: nsRange, withTemplate: "$1$2")
                    }
                }
                return line
            }
            result = finalLines.joined(separator: "\n")
        }

        return unmaskProtectedCode(
            in: result,
            protectedTokens: protectedTokens,
            sentinelOpen: sentinelOpen,
            sentinelClose: sentinelClose
        )
    }

    /// Replaces AI-inserted em dashes, spaced en dashes, and spaced `--` dashes in prose with natural punctuation while preserving code blocks.
    public static func stripAIDashes(
        _ text: String,
        allowAIDashes: Bool = false
    ) -> String {
        if allowAIDashes || (!text.contains("—") && !text.contains("–") && !text.contains(" -- ")) {
            return text
        }
        let (sentinelOpen, sentinelClose) = selectSentinels(for: text)
        let (masked, protectedTokens) = maskProtectedCode(in: text, sentinelOpen: sentinelOpen, sentinelClose: sentinelClose)
        var result = masked

        let rules: [(NSRegularExpression?, String)] = [
            (leadingAIDashRegex, "$1- "),
            (punctuationAIDashRegex, "$1 "),
            (trailingAIDashRegex, ""),
            (inlineAIDashRegex, ", ")
        ]
        for (regex, template) in rules {
            guard let regex else { continue }
            result = regex.stringByReplacingMatches(
                in: result,
                options: [],
                range: NSRange(location: 0, length: result.utf16.count),
                withTemplate: template
            )
        }
        return unmaskProtectedCode(
            in: result,
            protectedTokens: protectedTokens,
            sentinelOpen: sentinelOpen,
            sentinelClose: sentinelClose
        )
    }

    private static let doubledMarkerRegex = try? NSRegularExpression(pattern: #"(?m)^([ \t]*)[-•·][ \t]+[•·][ \t]+"#)
    private static let colonDashRegex = try? NSRegularExpression(pattern: #"(?m):-[ \t]*$"#)

    /// Fixes list markers the model sometimes doubles ("- • Item") or glues to a colon ("requirements:-").
    public static func normalizeListMarkers(_ text: String) -> String {
        var result = text
        for (regex, template) in [(doubledMarkerRegex, "$1- "), (colonDashRegex, ":")] {
            guard let regex else { continue }
            result = regex.stringByReplacingMatches(
                in: result, options: [], range: NSRange(location: 0, length: result.utf16.count), withTemplate: template
            )
        }
        return result
    }

    public static func sanitizeOutput(
        _ text: String,
        allowMarkdownStars: Bool = false
    ) -> String {
        var result = text.trimmingCharacters(in: .whitespacesAndNewlines)
        if result == "[SILENT]" || result == "`[SILENT]`" || result.lowercased() == "[silent]" {
            return ""
        }
        if result.contains("[ORIGINAL:") || result.contains("[DECISION:") || result.contains("Line") {
            for regex in sanitizeArtifactRegexes {
                result = regex.stringByReplacingMatches(
                    in: result,
                    options: [],
                    range: NSRange(location: 0, length: result.utf16.count),
                    withTemplate: ""
                )
            }
        }
        result = stripUnauthorizedMarkdownStars(result, allowMarkdownStars: allowMarkdownStars)
        result = normalizeListMarkers(result)
        return result.trimmingCharacters(in: .whitespacesAndNewlines)
    }
}

public extension SmartPromptBuilder {
    static func shouldAllowMarkdownStars(
        appContext: ActiveAppContext = .empty,
        customInstruction: String = "",
        spokenOrSourceText: String = "",
        isCustomInstructionExplicit: Bool = false
    ) -> Bool {
        MarkdownSanitizer.shouldAllowMarkdownStars(
            appContext: appContext,
            customInstruction: customInstruction,
            spokenOrSourceText: spokenOrSourceText,
            isCustomInstructionExplicit: isCustomInstructionExplicit
        )
    }

    static func stripUnauthorizedMarkdownStars(
        _ text: String,
        allowMarkdownStars: Bool = false
    ) -> String {
        MarkdownSanitizer.stripUnauthorizedMarkdownStars(text, allowMarkdownStars: allowMarkdownStars)
    }

    static func stripAIDashes(
        _ text: String,
        allowAIDashes: Bool = false
    ) -> String {
        MarkdownSanitizer.stripAIDashes(text, allowAIDashes: allowAIDashes)
    }

    static func sanitizeOutput(
        _ text: String,
        allowMarkdownStars: Bool = false
    ) -> String {
        MarkdownSanitizer.sanitizeOutput(text, allowMarkdownStars: allowMarkdownStars)
    }
}
