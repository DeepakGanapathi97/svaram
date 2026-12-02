import Foundation

/// Deterministic on-device transcript cleanup ported cleanly for local speech runs:
/// collapses consecutive word/phrase stutters, removes isolated speech fillers,
/// and applies Levenshtein + American Soundex fuzzy matching against personal dictionary terms.
public enum DeterministicTextCleaner {
    private static let fillerTokens: Set<String> = [
        "uh", "uhh", "uhm", "um", "umm", "erm", "er", "ah", "ahh", "hmm", "hm", "mm", "mhm"
    ]

    public static func clean(_ text: String, dictionaryTerms: [String]) -> String {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return "" }

        let withoutFillers = removeFillerWords(in: trimmed)
        let collapsed = collapseStutters(in: withoutFillers)
        let withDictionary = applyDictionary(dictionaryTerms, to: collapsed)
        return normalizeSpacing(withDictionary)
    }

    /// Removes isolated filler hesitations ("um", "uh", "erm") while leaving punctuation balanced.
    static func removeFillerWords(in text: String) -> String {
        let tokens = text.split(whereSeparator: { $0.isWhitespace })
        guard !tokens.isEmpty else { return "" }

        var output: [String] = []
        output.reserveCapacity(tokens.count)

        for raw in tokens {
            let word = String(raw)
            let stripped = stripEdgePunctuation(word).core.lowercased()
            if !stripped.isEmpty && fillerTokens.contains(stripped) {
                continue
            }
            output.append(word)
        }
        return output.joined(separator: " ")
    }

    /// Collapses immediate consecutive 1-to-3 word repetitions ("the the", "I think I think").
    static func collapseStutters(in text: String) -> String {
        var words = text.split(whereSeparator: { $0.isWhitespace }).map(String.init)
        guard words.count >= 2 else { return text }

        for ngramSize in (1...3).reversed() {
            var index = 0
            while index + (ngramSize * 2) <= words.count {
                let lhs = (0..<ngramSize).map { stripEdgePunctuation(words[index + $0]).core.lowercased() }
                let rhs = (0..<ngramSize).map { stripEdgePunctuation(words[index + ngramSize + $0]).core.lowercased() }
                if !lhs.contains(where: \.isEmpty) && lhs == rhs {
                    words.removeSubrange(index..<(index + ngramSize))
                } else {
                    index += 1
                }
            }
        }
        return words.joined(separator: " ")
    }

    /// Matches 1-to-3 word spans against personal dictionary terms using normalized edit distance + Soundex boost.
    static func applyDictionary(_ terms: [String], to text: String) -> String {
        let cleanTerms = terms
            .map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }
            .filter { !$0.isEmpty }
        guard !cleanTerms.isEmpty else { return text }

        var tokens = text.split(whereSeparator: { $0.isWhitespace }).map(String.init)
        guard !tokens.isEmpty else { return text }

        var idx = 0
        while idx < tokens.count {
            var replaced = false
            for span in (1...3).reversed() where idx + span <= tokens.count {
                let firstParts = stripEdgePunctuation(tokens[idx])
                let lastParts = stripEdgePunctuation(tokens[idx + span - 1])
                var cores: [String] = []
                for offset in 0..<span {
                    cores.append(stripEdgePunctuation(tokens[idx + offset]).core)
                }
                let candidate = cores.joined(separator: " ").trimmingCharacters(in: .whitespaces)
                guard !candidate.isEmpty else { continue }

                if let bestMatch = bestDictionaryMatch(for: candidate, from: cleanTerms) {
                    let rebuilt = firstParts.leading + bestMatch + lastParts.trailing
                    tokens.replaceSubrange(idx..<(idx + span), with: [rebuilt])
                    replaced = true
                    break
                }
            }
            if !replaced {
                idx += 1
            } else {
                idx += 1
            }
        }
        return tokens.joined(separator: " ")
    }

    static func bestDictionaryMatch(for candidate: String, from terms: [String]) -> String? {
        let candLower = candidate.lowercased()
        let candSoundex = soundex(candLower)
        let maxAllowedRatio = 0.28

        var bestTerm: String?
        var bestScore = Double.greatestFiniteMagnitude

        for term in terms {
            let termLower = term.lowercased()
            if candLower == termLower {
                return term
            }
            // Only fuzzy-match tokens of comparable length so short unrelated words never get overwritten.
            guard min(candLower.count, termLower.count) >= 4 else { continue }
            guard abs(candLower.count - termLower.count) <= max(2, termLower.count / 3) else { continue }

            let dist = levenshtein(candLower, termLower)
            var score = Double(dist) / Double(max(candLower.count, termLower.count))
            if !candSoundex.isEmpty && candSoundex == soundex(termLower) {
                score *= 0.7
            }
            if score <= maxAllowedRatio && score < bestScore {
                bestScore = score
                bestTerm = term
            }
        }
        return bestTerm
    }

    static func levenshtein(_ lhs: String, _ rhs: String) -> Int {
        let a = Array(lhs)
        let b = Array(rhs)
        if a.isEmpty { return b.count }
        if b.isEmpty { return a.count }

        var prev = Array(0...b.count)
        var curr = Array(repeating: 0, count: b.count + 1)
        for i in 1...a.count {
            curr[0] = i
            for j in 1...b.count {
                let cost = (a[i - 1] == b[j - 1]) ? 0 : 1
                curr[j] = min(
                    prev[j] + 1,
                    curr[j - 1] + 1,
                    prev[j - 1] + cost
                )
            }
            swap(&prev, &curr)
        }
        return prev[b.count]
    }

    static func soundex(_ input: String) -> String {
        let letters = input.uppercased().unicodeScalars.filter { $0 >= "A" && $0 <= "Z" }
        guard let first = letters.first else { return "" }

        func code(for scalar: UnicodeScalar) -> Character? {
            switch scalar {
            case "B", "F", "P", "V": return "1"
            case "C", "G", "J", "K", "Q", "S", "X", "Z": return "2"
            case "D", "T": return "3"
            case "L": return "4"
            case "M", "N": return "5"
            case "R": return "6"
            default: return nil
            }
        }

        var result = String(first)
        var lastDigit = code(for: first)
        for scalar in letters.dropFirst() {
            if let digit = code(for: scalar) {
                if digit != lastDigit {
                    result.append(digit)
                    if result.count == 4 { break }
                }
                lastDigit = digit
            } else if scalar == "H" || scalar == "W" {
                continue
            } else {
                lastDigit = nil
            }
        }
        while result.count < 4 { result.append("0") }
        return result
    }

    private static func stripEdgePunctuation(_ word: String) -> (leading: String, core: String, trailing: String) {
        let chars = Array(word)
        var start = 0
        var end = chars.count
        while start < end && isEdgePunctuation(chars[start]) { start += 1 }
        while end > start && isEdgePunctuation(chars[end - 1]) { end -= 1 }
        return (
            String(chars[0..<start]),
            String(chars[start..<end]),
            String(chars[end..<chars.count])
        )
    }

    private static func isEdgePunctuation(_ ch: Character) -> Bool {
        ch.unicodeScalars.allSatisfy { CharacterSet.punctuationCharacters.contains($0) }
    }

    private static func normalizeSpacing(_ text: String) -> String {
        text
            .replacingOccurrences(of: #"\s+([,.;:?!])"#, with: "$1", options: .regularExpression)
            .replacingOccurrences(of: #"\s+"#, with: " ", options: .regularExpression)
            .trimmingCharacters(in: .whitespacesAndNewlines)
    }
}
