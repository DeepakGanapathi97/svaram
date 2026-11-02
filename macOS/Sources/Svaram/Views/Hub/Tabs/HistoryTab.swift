import SwiftUI

/// HistoryTab provides the searchable timeline of user dictations with formatting variants,
/// MarkdownText rendering (BUG-04), and FlowLayout variant selectors (BUG-05).
public struct HistoryTab: View {
    @ObservedObject var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 20) {
                // Header & Search
                headerSection

                let records = appState.filteredHistory
                if records.isEmpty {
                    emptyHistoryView
                } else {
                    LazyVStack(spacing: 16) {
                        ForEach(records) { record in
                            historyCard(record)
                        }
                    }
                }
            }
            .padding(28)
        }
    }

    private var headerSection: some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack {
                Text("Dictation History")
                    .font(.system(size: 28, weight: .regular))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Spacer()

                if !appState.history.isEmpty {
                    Button("Clear All") {
                        appState.clearHistory()
                    }
                    .font(.system(size: 12))
                    .foregroundStyle(SvaramTheme.textMuted)
                    .buttonStyle(.plain)
                }
            }

            // Search Bar
            HStack(spacing: 8) {
                Image(systemName: "magnifyingglass")
                    .font(.system(size: 13))
                    .foregroundStyle(SvaramTheme.textMuted)

                TextField("Search dictations by text or app name...", text: $appState.historySearchQuery)
                    .textFieldStyle(.plain)
                    .font(.system(size: 13))

                if !appState.historySearchQuery.isEmpty {
                    Button {
                        appState.historySearchQuery = ""
                    } label: {
                        Image(systemName: "xmark.circle.fill")
                            .foregroundStyle(SvaramTheme.textMuted)
                    }
                    .buttonStyle(.plain)
                }
            }
            .padding(10)
            .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
                    .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
            )
        }
    }

    private var emptyHistoryView: some View {
        VStack(spacing: 14) {
            Image(systemName: "clock.arrow.circlepath")
                .font(.system(size: 38))
                .foregroundStyle(SvaramTheme.textMuted)

            Text("No dictations found")
                .font(.system(size: 16, weight: .semibold))
                .foregroundStyle(SvaramTheme.textPrimary)

            Text("Press \(appState.selectedHotkey.displayName) anywhere on your Mac to dictate and paste directly into any application.")
                .font(.system(size: 13))
                .foregroundStyle(SvaramTheme.textMuted)
                .multilineTextAlignment(.center)
                .frame(maxWidth: 380)
        }
        .frame(maxWidth: .infinity, minHeight: 280)
        .padding(32)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    private func historyCard(_ record: DictationRecord) -> some View {
        VStack(alignment: .leading, spacing: 14) {
            // Card Header
            HStack(spacing: 8) {
                StatusBadge(text: record.targetAppName, dotColor: SvaramTheme.statusLive)

                Text("•")
                    .foregroundStyle(SvaramTheme.textMuted)

                Text(record.formattedTimeAndDuration)
                    .font(.system(size: 11.5))
                    .foregroundStyle(SvaramTheme.textMuted)

                Spacer()

                // Original transcript toggle
                Button {
                    appState.toggleShowOriginal(for: record.id)
                } label: {
                    Text(record.isShowingOriginal ? "Show Polished" : "Show Original")
                        .font(.system(size: 11.5, weight: .medium))
                        .foregroundStyle(SvaramTheme.accentText)
                }
                .buttonStyle(.plain)

                // Copy Button with checkmark confirmation
                Button {
                    appState.copyRecord(record)
                } label: {
                    HStack(spacing: 4) {
                        Image(systemName: appState.copiedRecordId == record.id ? "checkmark" : "doc.on.doc")
                        Text(appState.copiedRecordId == record.id ? "Copied" : "Copy")
                    }
                    .font(.system(size: 11.5, weight: .semibold))
                    .foregroundStyle(appState.copiedRecordId == record.id ? SvaramTheme.statusSuccess : SvaramTheme.textSecondary)
                    .padding(.horizontal, 9)
                    .padding(.vertical, 4.5)
                    .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: 6))
                }
                .buttonStyle(.plain)
                .accessibilityLabel(Text("Copy dictation text"))

                // Delete Button
                Button {
                    appState.deleteHistoryRecord(record.id)
                } label: {
                    Image(systemName: "trash")
                        .font(.system(size: 12))
                        .foregroundStyle(SvaramTheme.textMuted)
                }
                .buttonStyle(.plain)
                .accessibilityLabel(Text("Delete record"))
            }

            // Dictation Content: Rendered with MarkdownText (BUG-04 resolution)
            MarkdownText(record.displayedText)
                .textSelection(.enabled)

            // Formatting Variant Chips using FlowLayout (BUG-05 resolution)
            if !record.isShowingOriginal {
                Divider()
                    .background(SvaramTheme.borderSubtle)

                VStack(alignment: .leading, spacing: 8) {
                    Text("Transform style:")
                        .font(.system(size: 11, weight: .medium))
                        .foregroundStyle(SvaramTheme.textMuted)

                    FlowLayout(horizontalSpacing: 6, verticalSpacing: 6) {
                        ForEach(OutputMode.allCases) { mode in
                            let isCurrent = (record.activeMode == mode)
                            SvaramChip(
                                title: mode.title,
                                iconName: mode.iconName,
                                isSelected: isCurrent,
                                accessibilityHint: "Transform this note to \(mode.title)"
                            ) {
                                appState.selectOrGenerateVariant(for: record.id, mode: mode)
                            }
                        }
                    }
                }
            }
        }
        .padding(18)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }
}
