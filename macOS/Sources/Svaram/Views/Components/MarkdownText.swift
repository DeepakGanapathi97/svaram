import SwiftUI

/// MarkdownText parses and displays formatted markdown without exposing raw formatting syntax (BUG-04).
/// Supports bold (**), italic (*), code (`), links, and lists.
public struct MarkdownText: View {
    public let text: String
    public var font: Font
    public var color: Color

    public init(_ text: String, font: Font = .system(size: 13.5), color: Color = SvaramTheme.textPrimary) {
        self.text = text
        self.font = font
        self.color = color
    }

    public var body: some View {
        if let attributed = try? AttributedString(
            markdown: text,
            options: AttributedString.MarkdownParsingOptions(interpretedSyntax: .inlineOnlyPreservingWhitespace)
        ) {
            Text(attributed)
                .font(font)
                .foregroundStyle(color)
        } else {
            Text(text)
                .font(font)
                .foregroundStyle(color)
        }
    }
}
