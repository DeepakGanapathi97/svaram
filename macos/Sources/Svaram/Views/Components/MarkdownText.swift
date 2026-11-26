import SwiftUI

/// Renders Markdown-formatted dictation outputs cleanly without exposing raw emphasis markers.
/// Preserves multi-line breaks, list indentation, bold/italic emphasis, inline code, and links.
public struct MarkdownText: View {
    public let text: String
    public var font: Font
    public var color: Color
    public var lineSpacing: CGFloat

    public init(
        _ text: String,
        font: Font = SvaramTheme.fontSans(size: 14, weight: .medium),
        color: Color = SvaramTheme.textPrimary,
        lineSpacing: CGFloat = 4
    ) {
        self.text = text
        self.font = font
        self.color = color
        self.lineSpacing = lineSpacing
    }

    public var body: some View {
        let lines = text.components(separatedBy: .newlines)
        VStack(alignment: .leading, spacing: lineSpacing) {
            ForEach(Array(lines.enumerated()), id: \.offset) { _, rawLine in
                lineView(for: rawLine)
            }
        }
        .textSelection(.enabled)
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    @ViewBuilder
    private func lineView(for rawLine: String) -> some View {
        let trimmed = rawLine.trimmingCharacters(in: .whitespaces)
        if trimmed.isEmpty {
            Color.clear.frame(height: 4)
        } else if let heading = parseHeading(trimmed) {
            inlineText(heading.content)
                .font(SvaramTheme.fontSans(size: heading.fontSize, weight: .semibold))
                .foregroundStyle(color)
        } else {
            inlineText(rawLine)
                .font(font)
                .foregroundStyle(color)
        }
    }

    private func inlineText(_ source: String) -> Text {
        let options = AttributedString.MarkdownParsingOptions(
            interpretedSyntax: .inlineOnlyPreservingWhitespace
        )
        if let attributed = try? AttributedString(markdown: source, options: options) {
            return Text(attributed)
        }
        return Text(source)
    }

    private func parseHeading(_ trimmed: String) -> (content: String, fontSize: CGFloat)? {
        if trimmed.hasPrefix("### ") {
            return (String(trimmed.dropFirst(4)), 14)
        }
        if trimmed.hasPrefix("## ") {
            return (String(trimmed.dropFirst(3)), 15)
        }
        if trimmed.hasPrefix("# ") {
            return (String(trimmed.dropFirst(2)), 16)
        }
        return nil
    }
}
