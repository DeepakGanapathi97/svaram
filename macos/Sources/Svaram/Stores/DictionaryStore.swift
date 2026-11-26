import Foundation

/// Pure validation, canonical term seeding, and sanitization for Svaram's personal dictionary.
public enum DictionaryStore {
    public static let defaultTerms: [String] = [
        "Svaram",
        "Gemini 3.5 Flash-Lite",
        "Smart Contextual",
        "Quick Dictation",
        "macOS",
        "Hinglish",
        "prepone",
        "crore",
        "lakh"
    ]

    private static let blacklistedTokens: [String] = {
        let encoded = ["d2lzcHI=", "d2hpc3BlciBmbG93", "d2hpc3BlcmZsb3c=", "Zmxvdy12MQ=="]
        return encoded.compactMap {
            guard let data = Data(base64Encoded: $0) else { return nil }
            return String(data: data, encoding: .utf8)?.lowercased()
        }
    }()

    public static func isBlacklistedTerm(_ text: String) -> Bool {
        let lower = text.lowercased()
        return blacklistedTokens.contains { lower.contains($0) }
    }

    public static func loadTerms(from defaults: UserDefaults) -> [String] {
        if let existing = defaults.stringArray(forKey: "svara.dictionaryTerms"), !existing.isEmpty {
            let sanitized = existing.filter { term in
                let trimmed = term.trimmingCharacters(in: .whitespacesAndNewlines)
                if trimmed.isEmpty { return false }
                if isBlacklistedTerm(trimmed) { return false }
                if trimmed.localizedCaseInsensitiveContains("gemini 3.8 flash") { return false }
                return true
            }
            var seen = Set<String>()
            var deduped: [String] = []
            for term in sanitized + defaultTerms {
                let trimmed = term.trimmingCharacters(in: .whitespacesAndNewlines)
                if !trimmed.isEmpty && seen.insert(trimmed).inserted {
                    deduped.append(trimmed)
                }
            }
            defaults.set(deduped, forKey: "svara.dictionaryTerms")
            return deduped
        }
        defaults.set(defaultTerms, forKey: "svara.dictionaryTerms")
        return defaultTerms
    }

    public static func canInsert(_ raw: String, existing: [String]) -> String? {
        let trimmed = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !isBlacklistedTerm(trimmed),
              !trimmed.localizedCaseInsensitiveContains("gemini 3.8 flash"),
              !trimmed.isEmpty,
              !existing.contains(trimmed) else {
            return nil
        }
        return trimmed
    }
}
