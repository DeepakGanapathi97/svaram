import SwiftUI

/// Master-Detail Transcripts view grouping dictations by date on the left with a structured inspector and rewrite bar on the right.
public struct TranscriptsTabView: View {
    @ObservedObject public var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    private var records: [DictationRecord] {
        appState.filteredHistory
    }

    private var activeRecord: DictationRecord? {
        if let id = appState.selectedTranscriptRecordId,
           let matched = records.first(where: { $0.id == id }) {
            return matched
        }
        return records.first
    }

    public var body: some View {
        HStack(alignment: .top, spacing: 18) {
            masterListPane
                .frame(width: 340)
                .frame(maxHeight: .infinity)

            detailInspectorPane
                .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
        .padding(20)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(SvaramTokens.bgCanvas)
        .onAppear {
            if appState.selectedTranscriptRecordId == nil {
                appState.selectedTranscriptRecordId = records.first?.id
            }
        }
        .onChange(of: records.count) { _, _ in
            if let current = appState.selectedTranscriptRecordId, records.contains(where: { $0.id == current }) {
                return
            }
            appState.selectedTranscriptRecordId = records.first?.id
        }
    }

    private var masterListPane: some View {
        VStack(spacing: 0) {
            // Search Bar
            HStack(spacing: 8) {
                SvaramIcon(.search, size: 14, lineWidth: 1.9)
                    .foregroundStyle(SvaramTokens.textMuted)

                TextField("Search \(appState.history.count) transcripts...", text: $appState.historySearchQuery)
                    .textFieldStyle(.plain)
                    .font(SvaramFonts.sans(12.5, weight: .regular))
                    .foregroundStyle(SvaramTokens.textPrimary)

                if !appState.historySearchQuery.isEmpty {
                    Button {
                        appState.historySearchQuery = ""
                    } label: {
                        SvaramIcon(.close, size: 12.5, lineWidth: 2.0)
                            .foregroundStyle(SvaramTokens.textSecondary)
                    }
                    .buttonStyle(.plain)
                }
            }
            .padding(.horizontal, 12)
            .frame(height: 36)
            .background(
                RoundedRectangle(cornerRadius: 11, style: .continuous)
                    .fill(SvaramTokens.bgCanvas)
            )
            .overlay(
                RoundedRectangle(cornerRadius: 11, style: .continuous)
                    .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
            )
            .padding(14)

            Divider()
                .overlay(SvaramTokens.borderSubtle)

            if records.isEmpty {
                VStack(spacing: 10) {
                    Spacer()
                    SvaramIcon(.waveform, size: 28, lineWidth: 1.6)
                        .foregroundStyle(SvaramTokens.textMuted)
                    Text("No dictations found")
                        .font(SvaramFonts.sans(14, weight: .semibold))
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("Press \(appState.selectedHotkey.pillBadge) anywhere on your Mac to capture.")
                        .font(SvaramFonts.sans(12, weight: .regular))
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .multilineTextAlignment(.center)
                        .padding(.horizontal, 20)
                    Spacer()
                }
            } else {
                ScrollView {
                    LazyVStack(alignment: .leading, spacing: 0) {
                        ForEach(groupedSections(records), id: \.dateHeader) { section in
                            Text(section.dateHeader.uppercased())
                                .font(SvaramFonts.mono(10.5, weight: .bold))
                                .tracking(0.5)
                                .foregroundStyle(SvaramTokens.textMuted)
                                .padding(.horizontal, 16)
                                .padding(.vertical, 8)
                                .frame(maxWidth: .infinity, alignment: .leading)
                                .background(SvaramTokens.bgSurfaceSubtle)

                            Divider()
                                .overlay(SvaramTokens.borderSubtle)

                            ForEach(section.items) { record in
                                let isSelected = (activeRecord?.id == record.id)
                                Button {
                                    appState.selectedTranscriptRecordId = record.id
                                } label: {
                                    HStack(spacing: 0) {
                                        Rectangle()
                                            .fill(isSelected ? SvaramTokens.accentPrimary : Color.clear)
                                            .frame(width: 3)

                                        VStack(alignment: .leading, spacing: 5) {
                                            HStack {
                                                Text(rowTimestampApp(record))
                                                    .font(SvaramFonts.mono(11, weight: .semibold))
                                                    .foregroundStyle(isSelected ? SvaramTokens.accentAmberInk : SvaramTokens.textMuted)
                                                    .lineLimit(1)

                                                Spacer()

                                                if record.wordsPerMinute > 0 {
                                                    Text("\(record.wordsPerMinute) WPM")
                                                        .font(SvaramFonts.mono(10.5, weight: .semibold))
                                                        .foregroundStyle(isSelected ? SvaramTokens.statusSuccess : SvaramTokens.textMuted)
                                                        .padding(.horizontal, isSelected ? 6 : 0)
                                                        .padding(.vertical, isSelected ? 2 : 0)
                                                        .background(
                                                            RoundedRectangle(cornerRadius: 4, style: .continuous)
                                                                .fill(isSelected ? SvaramTokens.statusSuccessWash : Color.clear)
                                                        )
                                                }
                                            }

                                            Text(singleLinePreview(record.displayedText))
                                                .font(SvaramFonts.sans(12.5, weight: isSelected ? .semibold : .medium))
                                                .foregroundStyle(SvaramTokens.textPrimary)
                                                .lineLimit(1)

                                            Text("\(record.activeMode.title) · \(shortDuration(record.durationSeconds))")
                                                .font(SvaramFonts.sans(11, weight: .regular))
                                                .foregroundStyle(SvaramTokens.textSecondary)
                                        }
                                        .padding(.horizontal, 14)
                                        .padding(.vertical, 12)
                                        .frame(maxWidth: .infinity, alignment: .leading)
                                    }
                                    .background(isSelected ? SvaramTokens.accentAmberWash.opacity(0.45) : Color.clear)
                                }
                                .buttonStyle(.plain)

                                Divider()
                                    .overlay(SvaramTokens.borderSubtle.opacity(0.65))
                            }
                        }
                    }
                }
            }
        }
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    private var detailInspectorPane: some View {
        VStack(alignment: .leading, spacing: 0) {
            if let record = activeRecord {
                let isTransforming = appState.isTransformingRecord(record.id)
                let isEnhancing = (appState.enhancingRecordId == record.id)
                let isCopied = (appState.copiedRecordId == record.id)
                let presetTitle = appState.activePreset(for: record.activeMode)?.title
                    .components(separatedBy: "(").first?
                    .trimmingCharacters(in: .whitespaces) ?? ""

                // Detail Header
                HStack(alignment: .center, spacing: 12) {
                    VStack(alignment: .leading, spacing: 3) {
                        let costStr = record.formattedCost(currency: appState.selectedCurrency, usdToInrRate: appState.usdToInrRate)
                        Text("\(record.daySectionHeader) · \(record.formattedTimeAndDuration.replacingOccurrences(of: " | ", with: " · ")) · \(record.wordCount) words · \(record.wordsPerMinute) WPM · \(costStr)\(record.targetAppName.isEmpty ? "" : " · \(record.targetAppName)")")
                            .font(SvaramFonts.mono(11, weight: .regular))
                            .foregroundStyle(SvaramTokens.textMuted)
                            .lineLimit(1)

                        Text(presetTitle.isEmpty ? record.activeMode.title : "\(record.activeMode.title) · \(presetTitle)")
                            .font(SvaramFonts.sans(17, weight: .bold))
                            .foregroundStyle(SvaramTokens.textPrimary)
                    }

                    Spacer()

                    HStack(spacing: 8) {
                        Button {
                            appState.copyRecord(record)
                        } label: {
                            Text(isCopied ? "Copied" : "Copy")
                                .font(SvaramFonts.sans(12, weight: .medium))
                                .foregroundStyle(isCopied ? SvaramTokens.statusSuccess : SvaramTokens.textPrimary)
                                .padding(.horizontal, 12)
                                .padding(.vertical, 6.5)
                                .background(
                                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                                        .fill(SvaramTokens.bgSurfaceSubtle)
                                )
                                .overlay(
                                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                                        .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                                )
                        }
                        .buttonStyle(.plain)

                        Button {
                            appState.toggleEnhancePrompt(for: record.id)
                        } label: {
                            Text(isEnhancing ? "Finish Enhance" : "Re-dictate")
                                .font(SvaramFonts.sans(12, weight: .semibold))
                                .foregroundStyle(isEnhancing ? SvaramTokens.accentAmberInk : SvaramTokens.bgSurface)
                                .padding(.horizontal, 13)
                                .padding(.vertical, 6.5)
                                .background(
                                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                                        .fill(isEnhancing ? SvaramTokens.accentAmberWash : SvaramTokens.textPrimary)
                                )
                        }
                        .buttonStyle(.plain)

                        Button {
                            appState.pendingDeleteRecordId = record.id
                        } label: {
                            Text("Delete")
                                .font(SvaramFonts.sans(12, weight: .medium))
                                .foregroundStyle(SvaramTokens.statusError)
                                .padding(.horizontal, 12)
                                .padding(.vertical, 6.5)
                                .background(
                                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                                        .fill(SvaramTokens.statusErrorWash)
                                )
                                .overlay(
                                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                                        .strokeBorder(SvaramTokens.statusError.opacity(0.25), lineWidth: 1)
                                )
                        }
                        .buttonStyle(.plain)
                    }
                }
                .padding(.horizontal, 22)
                .padding(.vertical, 16)

                Divider()
                    .overlay(SvaramTokens.borderSubtle)

                ScrollView {
                    VStack(alignment: .leading, spacing: 18) {
                        if isTransforming {
                            HStack(spacing: 10) {
                                ProgressView()
                                    .controlSize(.small)
                                Text("Rewriting with Gemini 3.5 Flash-Lite...")
                                    .font(SvaramFonts.sans(13, weight: .medium))
                                    .foregroundStyle(SvaramTokens.textSecondary)
                            }
                            .padding(.vertical, 12)
                        } else if isEnhancing {
                            HStack(spacing: 8) {
                                Circle()
                                    .fill(SvaramTokens.accentAmber)
                                    .frame(width: 7, height: 7)
                                Text("Listening for voice follow-up enhancement...")
                                    .font(SvaramFonts.sans(13, weight: .medium))
                                    .foregroundStyle(SvaramTokens.accentPrimary)
                            }
                        } else {
                            MarkdownTextView(text: record.displayedText)
                        }

                        if !record.originalTranscript.isEmpty {
                            VStack(alignment: .leading, spacing: 8) {
                                HStack {
                                    Text("ORIGINAL SPOKEN AUDIO")
                                        .font(SvaramFonts.mono(10.5, weight: .bold))
                                        .tracking(0.6)
                                        .foregroundStyle(SvaramTokens.textMuted)
                                    Spacer()
                                    Button {
                                        appState.toggleShowOriginal(for: record.id)
                                    } label: {
                                        Text(record.isShowingOriginal ? "Show formatted output" : "Focus raw verbatim")
                                            .font(SvaramFonts.sans(11.5, weight: .medium))
                                            .foregroundStyle(SvaramTokens.accentPrimary)
                                    }
                                    .buttonStyle(.plain)
                                }

                                Text("\"\(record.originalTranscript)\"")
                                    .font(SvaramFonts.sans(12.5, weight: .regular))
                                    .foregroundStyle(SvaramTokens.textSecondary)
                                    .lineSpacing(3.5)
                                    .textSelection(.enabled)
                                    .padding(14)
                                    .frame(maxWidth: .infinity, alignment: .leading)
                                    .background(
                                        RoundedRectangle(cornerRadius: 12, style: .continuous)
                                            .fill(SvaramTokens.bgSurfaceSubtle)
                                    )
                                    .overlay(
                                        RoundedRectangle(cornerRadius: 12, style: .continuous)
                                            .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                                    )
                            }
                            .padding(.top, 4)
                        }
                    }
                    .padding(22)
                }

                Divider()
                    .overlay(SvaramTokens.borderSubtle)

                // Bottom Rewrite Mode Bar
                HStack(spacing: 10) {
                    Text("Rewrite in another mode:")
                        .font(SvaramFonts.sans(11.5, weight: .regular))
                        .foregroundStyle(SvaramTokens.textMuted)

                    Spacer()

                    ScrollView(.horizontal, showsIndicators: false) {
                        HStack(spacing: 6) {
                            ForEach([OutputMode.direct, .smartContextual, .structuredPrompt, .polish, .keyPoints, .formal, .short, .long]) { mode in
                                let isActive = (!record.isShowingOriginal && record.activeMode == mode)
                                Button {
                                    appState.selectOrGenerateVariant(for: record.id, mode: mode)
                                } label: {
                                    Text(mode.shortLabel)
                                        .font(SvaramFonts.sans(11.5, weight: isActive ? .semibold : .medium))
                                        .foregroundStyle(isActive ? SvaramTokens.bgSurface : SvaramTokens.textSecondary)
                                        .padding(.horizontal, 11)
                                        .padding(.vertical, 5.5)
                                        .background(
                                            Capsule()
                                                .fill(isActive ? SvaramTokens.textPrimary : SvaramTokens.bgSurfaceSubtle)
                                        )
                                        .overlay(
                                            Capsule()
                                                .strokeBorder(isActive ? Color.clear : SvaramTokens.borderSubtle, lineWidth: 1)
                                        )
                                }
                                .buttonStyle(.plain)
                            }
                        }
                    }
                }
                .padding(.horizontal, 22)
                .padding(.vertical, 12)
            } else {
                VStack(spacing: 10) {
                    Spacer()
                    SvaramBrandMark(size: 38)
                    Text("Select a transcript")
                        .font(SvaramFonts.sans(15, weight: .semibold))
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("Click any session on the left to inspect its structured output, verbatim speech, and rewrite options.")
                        .font(SvaramFonts.sans(12.5, weight: .regular))
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .multilineTextAlignment(.center)
                        .frame(maxWidth: 320)
                    Spacer()
                }
                .frame(maxWidth: .infinity, maxHeight: .infinity)
            }
        }
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    private struct DaySection {
        let dateHeader: String
        let items: [DictationRecord]
    }

    private func groupedSections(_ list: [DictationRecord]) -> [DaySection] {
        var out: [DaySection] = []
        for item in list {
            let header = item.daySectionHeader
            if let last = out.indices.last, out[last].dateHeader == header {
                out[last] = DaySection(dateHeader: header, items: out[last].items + [item])
            } else {
                out.append(DaySection(dateHeader: header, items: [item]))
            }
        }
        return out
    }

    private func rowTimestampApp(_ rec: DictationRecord) -> String {
        let time = rec.formattedTimeAndDuration.components(separatedBy: " | ").first ?? rec.formattedTimeAndDuration
        return rec.targetAppName.isEmpty ? time : "\(time) · \(rec.targetAppName)"
    }

    private func shortDuration(_ seconds: Double) -> String {
        let total = max(1, Int(round(seconds)))
        return String(format: "%02d:%02d", total / 60, total % 60)
    }

    private func singleLinePreview(_ text: String) -> String {
        let cleaned = text
            .replacingOccurrences(of: "**", with: "")
            .replacingOccurrences(of: "#", with: "")
            .components(separatedBy: .newlines)
            .map { $0.trimmingCharacters(in: .whitespaces) }
            .first(where: { !$0.isEmpty }) ?? text
        return cleaned
    }
}
