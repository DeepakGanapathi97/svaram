import SwiftUI
import AppKit
import SvaramDesign

/// Plain-text editor for Studio's draft. Wraps NSTextView so the cursor and selection can be reported
/// (dictation inserts there), with Inter at the reading size and colors that follow light and dark mode.
struct StudioEditorView: NSViewRepresentable {
    @Binding var text: String
    var selection: NSRange?
    var onSelectionChange: (NSRange) -> Void

    func makeCoordinator() -> Coordinator {
        Coordinator(self)
    }

    func makeNSView(context: Context) -> NSScrollView {
        let scrollView = NSTextView.scrollableTextView()
        scrollView.drawsBackground = false
        scrollView.borderType = .noBorder
        scrollView.hasVerticalScroller = true
        scrollView.autohidesScrollers = true

        guard let textView = scrollView.documentView as? NSTextView else { return scrollView }
        textView.delegate = context.coordinator
        textView.isRichText = false
        textView.allowsUndo = true
        textView.drawsBackground = false
        textView.isAutomaticQuoteSubstitutionEnabled = false
        textView.isAutomaticDashSubstitutionEnabled = false
        textView.isAutomaticTextReplacementEnabled = false
        textView.textContainerInset = NSSize(width: SvaramTokens.spaceLg, height: SvaramTokens.spaceLg)
        textView.textContainer?.lineFragmentPadding = 0 // text starts exactly on the toolbar's edge
        textView.textColor = SvaramTokens.nsTextPrimary
        textView.insertionPointColor = SvaramTokens.nsAccentStrong
        textView.typingAttributes = Self.typingAttributes
        textView.string = text
        textView.setAccessibilityLabel("Studio draft")
        return scrollView
    }

    func updateNSView(_ scrollView: NSScrollView, context: Context) {
        context.coordinator.parent = self
        guard let textView = scrollView.documentView as? NSTextView else { return }
        if textView.string != text {
            // Replace through the text view so dictation, Format, Insert and Clear are undoable (Cmd+Z).
            context.coordinator.isApplyingModelUpdate = true
            let fullRange = NSRange(location: 0, length: (textView.string as NSString).length)
            if textView.shouldChangeText(in: fullRange, replacementString: text) {
                textView.replaceCharacters(in: fullRange, with: text)
                textView.didChangeText()
            } else {
                textView.string = text
            }
            textView.setSelectedRange(Self.clamped(selection, length: (text as NSString).length))
            textView.scrollRangeToVisible(textView.selectedRange())
            context.coordinator.isApplyingModelUpdate = false
        }
        textView.typingAttributes = Self.typingAttributes
        if let storage = textView.textStorage, storage.length > 0 {
            storage.setAttributes(Self.typingAttributes, range: NSRange(location: 0, length: storage.length))
        }
    }

    private static func clamped(_ range: NSRange?, length: Int) -> NSRange {
        guard let range, range.location != NSNotFound, NSMaxRange(range) <= length else {
            return NSRange(location: length, length: 0)
        }
        return range
    }

    @MainActor
    static var typingAttributes: [NSAttributedString.Key: Any] {
        SvaramFonts.registerBundledFonts()
        let paragraph = NSMutableParagraphStyle()
        paragraph.minimumLineHeight = SvaramFonts.readingLineHeight
        paragraph.maximumLineHeight = SvaramFonts.readingLineHeight
        let font = NSFont(name: "Inter-Regular", size: 14) ?? NSFont.systemFont(ofSize: 14)
        return [
            .font: font,
            .foregroundColor: SvaramTokens.nsTextPrimary,
            .paragraphStyle: paragraph
        ]
    }

    final class Coordinator: NSObject, NSTextViewDelegate {
        var parent: StudioEditorView
        var isApplyingModelUpdate = false

        init(_ parent: StudioEditorView) {
            self.parent = parent
        }

        func textDidChange(_ notification: Notification) {
            guard !isApplyingModelUpdate, let textView = notification.object as? NSTextView else { return }
            parent.text = textView.string
            parent.onSelectionChange(textView.selectedRange())
        }

        func textViewDidChangeSelection(_ notification: Notification) {
            guard !isApplyingModelUpdate, let textView = notification.object as? NSTextView else { return }
            parent.onSelectionChange(textView.selectedRange())
        }
    }
}
