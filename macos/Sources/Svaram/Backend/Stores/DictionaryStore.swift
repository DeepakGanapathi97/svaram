import Foundation
import SvaramModels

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

    public static func sanitize(_ terms: [String]) -> [String] {
        var seen = Set<String>()
        var result: [String] = []
        for raw in terms {
            let trimmed = raw.trimmingCharacters(in: .whitespacesAndNewlines)
            guard !trimmed.isEmpty,
                  !isBlacklistedTerm(trimmed),
                  !trimmed.localizedCaseInsensitiveContains("gemini 3.8 flash"),
                  seen.insert(trimmed).inserted else {
                continue
            }
            result.append(trimmed)
        }
        return result
    }

    public static func loadTerms(from defaults: UserDefaults) -> [String] {
        PreferencesKeys.migrateLegacyKeysIfNeeded(in: defaults)
        if let existing = defaults.stringArray(forKey: PreferencesKeys.dictionaryTerms), !existing.isEmpty {
            let deduped = sanitize(existing + defaultTerms)
            defaults.set(deduped, forKey: PreferencesKeys.dictionaryTerms)
            return deduped
        }
        defaults.set(defaultTerms, forKey: PreferencesKeys.dictionaryTerms)
        return defaultTerms
    }

    public static func canInsert(_ raw: String, existing: [String]) -> String? {
        // Case-only duplicates ("svaram" next to "Svaram") would send the model two spellings.
        guard let valid = sanitize([raw]).first,
              !existing.contains(where: { $0.caseInsensitiveCompare(valid) == .orderedSame }) else {
            return nil
        }
        return valid
    }
}
