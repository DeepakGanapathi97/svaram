import Foundation

/// Parses Gemini JSON/SSE payloads, decision tags, and redacts API secrets from error strings.
public enum GeminiStreamParser {
    private static let keyQuerySecretRegex = try? NSRegularExpression(
        pattern: "([?&]key=)[^&\\s\"']+",
        options: [.caseInsensitive]
    )
    private static let googleApiKeyRegex = try? NSRegularExpression(
        pattern: "AIza[0-9A-Za-z\\-_]{8,}",
        options: []
    )

    public static func parseCandidatesAndUsage(from data: Data) -> (text: String, rawJoinedText: String, usage: GeminiUsageMetadata?) {
        guard let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else {
            return ("", "", nil)
        }

        var usageMeta: GeminiUsageMetadata? = nil
        if let usage = json["usageMetadata"] as? [String: Any] {
            let prompt = usage["promptTokenCount"] as? Int ?? 0
            let cand = usage["candidatesTokenCount"] as? Int ?? 0
            let thoughts = usage["thoughtsTokenCount"] as? Int ?? 0
            let total = usage["totalTokenCount"] as? Int ?? (prompt + cand + thoughts)
            usageMeta = GeminiUsageMetadata(
                promptTokenCount: prompt,
                candidatesTokenCount: cand,
                totalTokenCount: total,
                thoughtsTokenCount: thoughts
            )
        }

        guard let candidates = json["candidates"] as? [[String: Any]],
              let first = candidates.first,
              let content = first["content"] as? [String: Any],
              let parts = content["parts"] as? [[String: Any]] else {
            return ("", "", usageMeta)
        }

        var texts: [String] = []
        for part in parts {
            if let isThought = part["thought"] as? Bool, isThought {
                continue
            }
            if let t = part["text"] as? String {
                texts.append(t)
            } else if let stt = (part["audioTranscription"] as? [String: Any])?["text"] as? String {
                texts.append(stt)
            }
        }
        let rawJoined = texts.joined()
        return (rawJoined.trimmingCharacters(in: .whitespacesAndNewlines), rawJoined, usageMeta)
    }

    public static func extractCompletedDecisionTag(in partialJSON: String) -> String? {
        guard let keyRange = partialJSON.range(of: "\"decision\"") else { return nil }
        var idx = keyRange.upperBound
        while idx < partialJSON.endIndex && partialJSON[idx].isWhitespace {
            idx = partialJSON.index(after: idx)
        }
        guard idx < partialJSON.endIndex, partialJSON[idx] == ":" else { return nil }
        idx = partialJSON.index(after: idx)
        while idx < partialJSON.endIndex && partialJSON[idx].isWhitespace {
            idx = partialJSON.index(after: idx)
        }
        guard idx < partialJSON.endIndex, partialJSON[idx] == "\"" else { return nil }
        idx = partialJSON.index(after: idx)

        var value = ""
        var escaping = false
        while idx < partialJSON.endIndex {
            let ch = partialJSON[idx]
            if escaping {
                escaping = false
                value.append(ch)
            } else if ch == "\\" {
                escaping = true
            } else if ch == "\"" {
                let clean = value.trimmingCharacters(in: .whitespacesAndNewlines)
                return clean.isEmpty ? nil : clean
            } else {
                value.append(ch)
            }
            idx = partialJSON.index(after: idx)
        }
        return nil
    }

    public static func redactSecrets(_ raw: String) -> String {
        var result = raw
        if let regex = keyQuerySecretRegex {
            let ns = result as NSString
            result = regex.stringByReplacingMatches(
                in: result,
                options: [],
                range: NSRange(location: 0, length: ns.length),
                withTemplate: "$1[REDACTED]"
            )
        }
        if let regex = googleApiKeyRegex {
            let ns = result as NSString
            result = regex.stringByReplacingMatches(
                in: result,
                options: [],
                range: NSRange(location: 0, length: ns.length),
                withTemplate: "[REDACTED_API_KEY]"
            )
        }
        return result
    }

    public static func extractErrorMessage(from data: Data) -> String? {
        guard let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else {
            return String(data: data, encoding: .utf8).map { redactSecrets($0) }
        }
        if let err = json["error"] as? [String: Any], let msg = err["message"] as? String {
            return redactSecrets(msg)
        }
        if let msg = json["message"] as? String {
            return redactSecrets(msg)
        }
        return nil
    }
}
