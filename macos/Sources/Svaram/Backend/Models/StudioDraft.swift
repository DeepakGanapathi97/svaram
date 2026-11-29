import Foundation

/// Where a dictation's result goes: pasted into the app the user is in, or into Studio's draft.
public enum DictationTarget: String, Sendable, Equatable {
    case external
    case studio
}

/// Pure text rules for inserting dictated text into Studio's draft (UTF-16 offsets, as NSTextView reports them).
public enum StudioDraftEditor {
    /// Replaces the selection (or inserts at the cursor) with `text`, adding a separating space where words
    /// would otherwise touch. With no valid selection the text is appended as a new paragraph.
    public static func insert(_ text: String, into draft: String, selection: NSRange?) -> (draft: String, cursor: Int) {
        let addition = text.trimmingCharacters(in: .whitespacesAndNewlines)
        let ns = draft as NSString
        guard let selection, selection.location != NSNotFound, NSMaxRange(selection) <= ns.length else {
            let base = draft.trimmingCharacters(in: .whitespacesAndNewlines)
            let combined = base.isEmpty ? addition : base + "\n\n" + addition
            return (combined, (combined as NSString).length)
        }

        var piece = addition
        if selection.location > 0 {
            let before = ns.substring(with: NSRange(location: selection.location - 1, length: 1))
            if let scalar = before.unicodeScalars.first, !CharacterSet.whitespacesAndNewlines.contains(scalar) {
                piece = " " + piece
            }
        }
        let afterIndex = NSMaxRange(selection)
        if afterIndex < ns.length {
            let after = ns.substring(with: NSRange(location: afterIndex, length: 1))
            if let scalar = after.unicodeScalars.first,
               !CharacterSet.whitespacesAndNewlines.contains(scalar),
               !CharacterSet.punctuationCharacters.contains(scalar) {
                piece += " "
            }
        }
        let updated = ns.replacingCharacters(in: selection, with: piece)
        return (updated, selection.location + (piece as NSString).length)
    }
}
