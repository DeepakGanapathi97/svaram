import SwiftUI
import SvaramDesign

/// Renders structured Markdown output (section headers, bullet lists, inline bold/code) cleanly for Warm Stone Light cards.
public struct MarkdownTextView: View {
    public let text: String
    public var bodySize: CGFloat

    public init(text: String, bodySize: CGFloat = 13) {
        self.text = text
        self.bodySize = bodySize
    }

    private enum Block {
        case sectionLabel(String, isPrimary: Bool)
        case bullet(String)
        case paragraph(String)
    }

    public var body: some View {
        let blocks = parseBlocks(text)
        VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
            ForEach(Array(blocks.enumerated()), id: \.offset) { _, block in
                switch block {
                case .sectionLabel(let heading, let isPrimary):
                    Text(heading)
                        .font(SvaramFonts.controlStrong)
                        .foregroundStyle(isPrimary ? SvaramTokens.accentAmberInk : SvaramTokens.textSecondary)
                        .padding(.top, SvaramTokens.spaceXs)

                case .bullet(let itemText):
                    HStack(alignment: .top, spacing: SvaramTokens.spaceSm) {
                        Circle()
                            .fill(SvaramTokens.textSecondary)
                            .frame(width: 4, height: 4)
                            .padding(.top, 8)

                        inlineAttributedText(itemText)
                            .font(SvaramFonts.sans(bodySize, weight: .regular))
                            .foregroundStyle(SvaramTokens.textPrimary)
                            .lineSpacing(4)
                            .fixedSize(horizontal: false, vertical: true)
                    }
                    .padding(.leading, SvaramTokens.spaceXs)

                case .paragraph(let line):
                    inlineAttributedText(line)
                        .font(SvaramFonts.sans(bodySize, weight: .regular))
                        .foregroundStyle(SvaramTokens.textPrimary)
                        .lineSpacing(4)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
        }
        .textSelection(.enabled)
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    private func inlineAttributedText(_ raw: String) -> Text {
        if let attr = try? AttributedString(markdown: raw, options: AttributedString.MarkdownParsingOptions(interpretedSyntax: .inlineOnlyPreservingWhitespace)) {
            return Text(attr)
        }
        return Text(raw)
    }

    private func parseBlocks(_ source: String) -> [Block] {
        var result: [Block] = []
        let lines = source.components(separatedBy: .newlines)

        for rawLine in lines {
            let trimmed = rawLine.trimmingCharacters(in: .whitespaces)
            if trimmed.isEmpty { continue }

            // Standalone Markdown heading (# Heading)
            if trimmed.hasPrefix("#") {
                let title = trimmed.drop(while: { $0 == "#" || $0 == " " })
                let clean = String(title).trimmingCharacters(in: CharacterSet(charactersIn: "*: "))
                let isPrimary = clean.localizedCaseInsensitiveContains("role") || clean.localizedCaseInsensitiveContains("objective")
                result.append(.sectionLabel(clean, isPrimary: isPrimary))
                continue
            }

            // Bold key prefix like **Role:** text or **Objective:** text
            if trimmed.hasPrefix("**"), let endRange = trimmed.range(of: ":**") {
                let key = String(trimmed[trimmed.index(trimmed.startIndex, offsetBy: 2)..<endRange.lowerBound])
                    .trimmingCharacters(in: .whitespaces)
                if !key.isEmpty {
                    let rest = String(trimmed[endRange.upperBound...]).trimmingCharacters(in: .whitespaces)
                    let isPrimary = key.localizedCaseInsensitiveContains("role") || key.localizedCaseInsensitiveContains("objective")
                    result.append(.sectionLabel(key, isPrimary: isPrimary))
                    if !rest.isEmpty {
                        result.append(.paragraph(rest))
                    }
                    continue
                }
            }

            // Bullet items
            if trimmed.hasPrefix("• ") || trimmed.hasPrefix("- ") || trimmed.hasPrefix("* ") {
                let item = String(trimmed.dropFirst(2)).trimmingCharacters(in: .whitespaces)
                result.append(.bullet(item))
                continue
            }

            result.append(.paragraph(trimmed))
        }

        if result.isEmpty && !source.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            return [.paragraph(source)]
        }
        return result
    }
}
