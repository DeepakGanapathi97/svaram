import SwiftUI

/// Dictation card rendered in History and Record tabs using UDS tokens and MarkdownText.
public struct SvaramHistoryCard: View {
    public let record: DictationRecord
    public let currency: UsageCurrency
    public let usdToInrRate: Double
    public let isTransforming: Bool
    public let isEnhancing: Bool
    public let isCopied: Bool
    public let onSelectMode: (OutputMode) -> Void
    public let onToggleOriginal: () -> Void
    public let onCopy: () -> Void
    public let onReRecord: () -> Void
    public let onDelete: () -> Void

    public init(
        record: DictationRecord,
        currency: UsageCurrency,
        usdToInrRate: Double,
        isTransforming: Bool,
        isEnhancing: Bool,
        isCopied: Bool,
        onSelectMode: @escaping (OutputMode) -> Void,
        onToggleOriginal: @escaping () -> Void,
        onCopy: @escaping () -> Void,
        onReRecord: @escaping () -> Void,
        onDelete: @escaping () -> Void
    ) {
        self.record = record
        self.currency = currency
        self.usdToInrRate = usdToInrRate
        self.isTransforming = isTransforming
        self.isEnhancing = isEnhancing
        self.isCopied = isCopied
        self.onSelectMode = onSelectMode
        self.onToggleOriginal = onToggleOriginal
        self.onCopy = onCopy
        self.onReRecord = onReRecord
        self.onDelete = onDelete
    }

    public var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            metadataRow
            contentBody
            originalToggleRow
            modeSelectorRow
        }
        .padding(20)
        .background(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .fill(SvaramTheme.surfaceBg)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    private var metadataRow: some View {
        HStack(spacing: 8) {
            Text(record.formattedTimeAndDuration)
                .font(SvaramTheme.fontMono(size: 11.5))
                .foregroundStyle(SvaramTheme.textSecondary)

            if record.wordCount > 0 {
                Text("• \(record.wordCount) words")
                    .font(SvaramTheme.fontSans(size: 11.5, weight: .medium))
                    .foregroundStyle(SvaramTheme.textSecondary)

                if record.wordsPerMinute > 0 {
                    Text("(\(record.wordsPerMinute) WPM)")
                        .font(SvaramTheme.fontMono(size: 11, weight: .semibold))
                        .foregroundStyle(SvaramTheme.statusSuccess)
                }
            }

            if !record.targetAppName.isEmpty {
                Text("• \(record.targetAppName)")
                    .font(SvaramTheme.fontSans(size: 11.5, weight: .medium))
                    .foregroundStyle(SvaramTheme.textSecondary)
            }

            if let tag = record.actionTag, !tag.isEmpty {
                Text(tag)
                    .font(SvaramTheme.fontSans(size: 10.5, weight: .semibold))
                    .foregroundStyle(SvaramTheme.accentPrimary)
                    .padding(.horizontal, 8)
                    .padding(.vertical, 2)
                    .background(SvaramTheme.accentSubtle, in: Capsule())
            }

            Text("• \(record.formattedCost(currency: currency, usdToInrRate: usdToInrRate))")
                .font(SvaramTheme.fontMono(size: 11, weight: .medium))
                .foregroundStyle(SvaramTheme.textMuted)

            if record.latencyMs > 0 {
                let sec = Double(record.latencyMs) / 1000.0
                Text("• \(String(format: "%.1fs", sec))")
                    .font(SvaramTheme.fontMono(size: 11))
                    .foregroundStyle(SvaramTheme.textMuted)
            }

            Spacer()

            actionButtons
        }
    }

    private var actionButtons: some View {
        HStack(spacing: 12) {
            Button(action: onCopy) {
                HStack(spacing: 4) {
                    Image(systemName: isCopied ? "checkmark" : "doc.on.doc")
                        .font(.system(size: 12.5, weight: .medium))
                    if isCopied {
                        Text("Copied")
                            .font(SvaramTheme.fontSans(size: 11, weight: .semibold))
                    }
                }
                .foregroundStyle(isCopied ? SvaramTheme.statusSuccess : SvaramTheme.textPrimary)
            }
            .buttonStyle(.plain)
            .help("Copy output text")

            Button(action: onReRecord) {
                Image(systemName: isEnhancing ? "stop.circle.fill" : "mic.badge.plus")
                    .font(.system(size: 14, weight: .medium))
                    .foregroundStyle(isEnhancing ? SvaramTheme.statusError : SvaramTheme.accentPrimary)
            }
            .buttonStyle(.plain)
            .help(isEnhancing ? "Stop recording and enhance prompt" : "Enhance prompt with voice")

            Button(action: onDelete) {
                Image(systemName: "trash")
                    .font(.system(size: 13.5, weight: .medium))
                    .foregroundStyle(SvaramTheme.textSecondary)
            }
            .buttonStyle(.plain)
            .help("Delete dictation")
        }
    }

    @ViewBuilder
    private var contentBody: some View {
        if isTransforming {
            HStack(spacing: 10) {
                ProgressView().controlSize(.small)
                Text("Enhancing prompt...")
                    .font(SvaramTheme.fontSans(size: 13.5, weight: .medium))
                    .foregroundStyle(SvaramTheme.textSecondary)
            }
            .padding(.vertical, 8)
        } else if isEnhancing {
            HStack(spacing: 8) {
                Circle()
                    .fill(SvaramTheme.statusError)
                    .frame(width: 8, height: 8)
                Text("Listening... speak additional instructions or context to enhance this prompt")
                    .font(SvaramTheme.fontSans(size: 13, weight: .medium))
                    .foregroundStyle(SvaramTheme.accentPrimary)
            }
            .padding(.vertical, 6)
        } else {
            MarkdownText(
                record.displayedText,
                font: SvaramTheme.fontSans(size: 14, weight: .medium),
                color: SvaramTheme.textPrimary,
                lineSpacing: 4
            )
        }
    }

    private var originalToggleRow: some View {
        Button(action: onToggleOriginal) {
            Text(record.isShowingOriginal ? "Hide original" : "See original")
                .font(SvaramTheme.fontSans(size: 12))
                .underline()
                .foregroundStyle(SvaramTheme.textSecondary)
        }
        .buttonStyle(.plain)
    }

    private var modeSelectorRow: some View {
        FlowLayout(horizontalSpacing: 6, verticalSpacing: 6) {
            ForEach([OutputMode.smartContextual, .polish, .direct, .structuredPrompt, .keyPoints, .formal, .short, .long]) { mode in
                let isSelected = (!record.isShowingOriginal && record.activeMode == mode)
                Button {
                    onSelectMode(mode)
                } label: {
                    Text(mode.title)
                        .font(SvaramTheme.fontSans(size: 12.5, weight: isSelected ? .semibold : .medium))
                        .foregroundStyle(isSelected ? SvaramTheme.accentOnFill : SvaramTheme.textSecondary)
                        .padding(.horizontal, 12)
                        .padding(.vertical, 5)
                        .background(
                            Capsule().fill(isSelected ? SvaramTheme.accentPrimary : SvaramTheme.surfaceRaisedBg)
                        )
                        .overlay(
                            Capsule().strokeBorder(isSelected ? Color.clear : SvaramTheme.borderSubtle, lineWidth: 1)
                        )
                }
                .buttonStyle(.plain)
            }
        }
    }
}
