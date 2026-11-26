import SwiftUI

/// Searchable dictation history timeline organized by day with Markdown rendering.
public struct HistoryTabView: View {
    @ObservedObject var appState: AppState
    @ObservedObject var audioService: AudioCaptureService

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
    }

    public var body: some View {
        VStack(alignment: .leading, spacing: 20) {
            HStack {
                Text("Dictation History")
                    .font(SvaramTheme.fontDisplay(size: 28, weight: .bold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Spacer()

                if audioService.isRecording {
                    HStack(spacing: 8) {
                        Button {
                            appState.finishVoiceSession()
                        } label: {
                            HStack(spacing: 6) {
                                Circle().fill(SvaramTheme.statusError).frame(width: 8, height: 8)
                                Text("Done Speaking")
                                    .font(SvaramTheme.fontSans(size: 12, weight: .semibold))
                            }
                            .foregroundStyle(SvaramTheme.statusError)
                            .padding(.horizontal, 12)
                            .padding(.vertical, 6)
                            .background(SvaramTheme.statusError.opacity(0.14), in: Capsule())
                        }
                        .buttonStyle(.plain)

                        Button {
                            appState.cancelVoiceSession()
                        } label: {
                            HStack(spacing: 4) {
                                Image(systemName: "xmark")
                                    .font(.system(size: 10, weight: .bold))
                                Text("Close")
                                    .font(SvaramTheme.fontSans(size: 12, weight: .semibold))
                            }
                            .foregroundStyle(SvaramTheme.textPrimary)
                            .padding(.horizontal, 12)
                            .padding(.vertical, 6)
                            .background(SvaramTheme.surfaceRaisedBg, in: Capsule())
                        }
                        .buttonStyle(.plain)
                    }
                }
            }

            HStack(spacing: 10) {
                Image(systemName: "magnifyingglass")
                    .font(.system(size: 14, weight: .medium))
                    .foregroundStyle(SvaramTheme.textSecondary)

                TextField("Search for a previous dictation...", text: $appState.historySearchQuery)
                    .textFieldStyle(.plain)
                    .font(SvaramTheme.fontSans(size: 14))
                    .foregroundStyle(SvaramTheme.textPrimary)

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
            .padding(.horizontal, 16)
            .padding(.vertical, 11)
            .background(
                RoundedRectangle(cornerRadius: SvaramTheme.pillRadius, style: .continuous)
                    .fill(SvaramTheme.surfaceBg)
            )
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTheme.pillRadius, style: .continuous)
                    .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
            )

            ScrollView {
                LazyVStack(alignment: .leading, spacing: 20) {
                    if appState.filteredHistory.isEmpty {
                        emptyStateView
                    } else {
                        let sections = groupedHistorySections(appState.filteredHistory)
                        ForEach(sections, id: \.title) { section in
                            VStack(alignment: .leading, spacing: 12) {
                                Text(section.title)
                                    .font(SvaramTheme.fontSans(size: 14, weight: .semibold))
                                    .foregroundStyle(SvaramTheme.textPrimary)
                                    .padding(.top, 4)

                                ForEach(section.records) { record in
                                    SvaramHistoryCard(
                                        record: record,
                                        currency: appState.selectedCurrency,
                                        usdToInrRate: appState.usdToInrRate,
                                        isTransforming: appState.isTransformingRecord(record.id),
                                        isEnhancing: appState.enhancingRecordId == record.id,
                                        isCopied: appState.copiedRecordId == record.id,
                                        onSelectMode: { mode in appState.selectOrGenerateVariant(for: record.id, mode: mode) },
                                        onToggleOriginal: { appState.toggleShowOriginal(for: record.id) },
                                        onCopy: { appState.copyRecord(record) },
                                        onReRecord: { appState.toggleEnhancePrompt(for: record.id) },
                                        onDelete: { appState.pendingDeleteRecordId = record.id }
                                    )
                                }
                            }
                        }
                    }
                }
                .padding(.bottom, 24)
            }
        }
        .padding(.horizontal, SvaramTheme.spaceXl)
        .padding(.top, 28)
    }

    private var emptyStateView: some View {
        VStack(spacing: 12) {
            Image(systemName: "waveform")
                .font(.system(size: 32))
                .foregroundStyle(SvaramTheme.accentPrimary)
            Text("No dictations found")
                .font(SvaramTheme.fontSans(size: 16, weight: .semibold))
                .foregroundStyle(SvaramTheme.textPrimary)
            Text("Press \(appState.selectedHotkey.displayName) anywhere on your Mac to record your voice and paste directly into your active text box.")
                .font(SvaramTheme.fontSans(size: 13))
                .foregroundStyle(SvaramTheme.textSecondary)
                .multilineTextAlignment(.center)
                .frame(maxWidth: 420)
        }
        .frame(maxWidth: .infinity)
        .padding(.vertical, 60)
    }

    private struct HistoryDaySection {
        let title: String
        let records: [DictationRecord]
    }

    private func groupedHistorySections(_ records: [DictationRecord]) -> [HistoryDaySection] {
        let calendar = Calendar.current
        var order: [String] = []
        var map: [String: [DictationRecord]] = [:]

        for rec in records {
            let label: String
            if calendar.isDateInToday(rec.timestamp) {
                label = "Today"
            } else if calendar.isDateInYesterday(rec.timestamp) {
                label = "Yesterday"
            } else {
                label = rec.daySectionHeader
            }
            if map[label] == nil {
                order.append(label)
                map[label] = []
            }
            map[label]?.append(rec)
        }

        return order.map { HistoryDaySection(title: $0, records: map[$0] ?? []) }
    }
}
