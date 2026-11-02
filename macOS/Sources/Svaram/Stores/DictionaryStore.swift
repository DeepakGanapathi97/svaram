import Foundation
import Combine

/// DictionaryStore manages user dictionary terms used to guide speech recognition and formatting.
/// Invariants: max 200 terms, max 48 characters per term, no duplicates.
@MainActor
public final class DictionaryStore: ObservableObject {
    @Published public var dictionaryTerms: [String] = [] {
        didSet {
            UserDefaults.standard.set(dictionaryTerms, forKey: "svara.dictionaryTerms")
        }
    }

    @Published public var newDictionaryWord: String = ""

    public init() {
        if let terms = UserDefaults.standard.stringArray(forKey: "svara.dictionaryTerms") {
            self.dictionaryTerms = terms
        } else {
            self.dictionaryTerms = ["Svaram", "Gemini 3.8 Flash", "Wispr Flow", "Antigravity", "macOS", "SwiftUI"]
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
