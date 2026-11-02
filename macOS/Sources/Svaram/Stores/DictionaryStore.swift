import Foundation
import Combine

/// DictionaryStore manages user dictionary terms used to guide speech recognition and formatting.
/// Invariants: max 200 terms, max 48 characters per term, no duplicates.
@MainActor
public final class DictionaryStore: ObservableObject {
    private let defaults: UserDefaults

    @Published public var dictionaryTerms: [String] = [] {
        didSet {
            defaults.set(dictionaryTerms, forKey: "svara.dictionaryTerms")
        }
    }

    @Published public var newDictionaryWord: String = ""

    public init(userDefaults: UserDefaults = .standard) {
        self.defaults = userDefaults
        if let terms = defaults.stringArray(forKey: "svara.dictionaryTerms") {
            self.dictionaryTerms = terms
        } else {
            #if DEBUG
            self.dictionaryTerms = ["Svaram", "Antigravity", "macOS", "SwiftUI", "Playwright"]
            #else
            // BUG-06: Release builds start with an empty dictionary
            self.dictionaryTerms = []
            #endif
        }
    }

    public func addTerm(_ term: String) {
        let clean = term.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !clean.isEmpty else { return }
        // Rule: max 48 characters per term
        let bounded = String(clean.prefix(48))
        guard !dictionaryTerms.contains(where: { $0.caseInsensitiveCompare(bounded) == .orderedSame }) else { return }
        // Rule: max 200 terms total
        if dictionaryTerms.count >= 200 {
            dictionaryTerms.removeFirst()
        }
        dictionaryTerms.append(bounded)
        newDictionaryWord = ""
    }

    public func removeTerm(at index: Int) {
        guard index >= 0 && index < dictionaryTerms.count else { return }
        dictionaryTerms.remove(at: index)
    }

    public func removeTerm(_ term: String) {
        dictionaryTerms.removeAll { $0 == term }
    }
}
