import SwiftUI
import SvaramModels
import SvaramState
import SvaramDesign
import SvaramComponents

/// Transcripts view grouping dictations by date on the left with a structured inspector and rewrite bar on the right.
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
        HStack(alignment: .top, spacing: SvaramTokens.spaceLg) {
            masterListPane
                .frame(width: 340)
                .frame(maxHeight: .infinity)

            detailInspectorPane
                .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
        .padding(SvaramTokens.spaceXl)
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
            HStack(spacing: SvaramTokens.spaceSm) {
                SvaramIcon(.search, size: 14)
                    .foregroundStyle(SvaramTokens.textMuted)

                TextField("Search \(appState.history.count) transcripts", text: $appState.historySearchQuery)
                    .textFieldStyle(.plain)
                    .font(SvaramFonts.body)
                    .foregroundStyle(SvaramTokens.textPrimary)

                if !appState.historySearchQuery.isEmpty {
                    Button {
                        appState.historySearchQuery = ""
                    } label: {
                        SvaramIcon(.close, size: 12)
                            .foregroundStyle(SvaramTokens.textSecondary)
                    }
                    .buttonStyle(.svaram(.text))
                }
            }
            .padding(.horizontal, SvaramTokens.spaceMd)
            .frame(height: 36)
            .background(
                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                    .fill(SvaramTokens.bgCanvas)
            )
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                    .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
            )
            .padding(SvaramTokens.spaceMd)

            Divider()
                .overlay(SvaramTokens.borderSubtle)

            if records.isEmpty {
                VStack(spacing: SvaramTokens.spaceMd) {
                    Spacer()
                    SvaramIcon(.waveform, size: 24)
                        .foregroundStyle(SvaramTokens.textMuted)
                    Text("No dictations found")
                        .font(SvaramFonts.cardTitle)
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("Press \(appState.selectedHotkey.pillBadge) anywhere on your Mac to capture")
                        .font(SvaramFonts.control)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .multilineTextAlignment(.center)
                        .padding(.horizontal, SvaramTokens.spaceXl)
                    Spacer()
                }
            } else {
                ScrollView {
                    LazyVStack(alignment: .leading, spacing: 0) {
                        ForEach(groupedSections(records), id: \.dateHeader) { section in
                            Text(section.dateHeader)
                                .font(SvaramFonts.monoMetaStrong)
                                .foregroundStyle(SvaramTokens.textMuted)
                                .padding(.horizontal, SvaramTokens.spaceLg)
                                .padding(.vertical, SvaramTokens.spaceSm)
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

                                        VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                                            HStack {
                                                Text(rowTimestampApp(record))
                                                    .font(SvaramFonts.monoMetaStrong)
                                                    .foregroundStyle(isSelected ? SvaramTokens.accentAmberInk : SvaramTokens.textMuted)
                                                    .lineLimit(1)

                                                Spacer()

                                                if record.wordsPerMinute > 0 {
                                                    Text("\(record.wordsPerMinute) WPM")
                                                        .font(SvaramFonts.monoMetaStrong)
                                                        .foregroundStyle(isSelected ? SvaramTokens.statusSuccessInk : SvaramTokens.textMuted)
                                                }
                                            }

                                            Text(singleLinePreview(record.displayedText))
                                                .font(isSelected ? SvaramFonts.controlStrong : SvaramFonts.control)
                                                .foregroundStyle(SvaramTokens.textPrimary)
                                                .lineLimit(1)

                                            Text("\(record.activeMode.title) · \(shortDuration(record.durationSeconds))")
                                                .font(SvaramFonts.caption)
                                                .foregroundStyle(SvaramTokens.textSecondary)
                                        }
                                        .padding(.horizontal, SvaramTokens.spaceLg)
                                        .padding(.vertical, SvaramTokens.spaceMd)
                                        .frame(maxWidth: .infinity, alignment: .leading)
                                    }
                                    .background(isSelected ? SvaramTokens.accentAmberWash.opacity(0.45) : Color.clear)
                                }
                                .buttonStyle(.svaram(.rounded(0)))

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

                // Detail Header
                HStack(alignment: .center, spacing: SvaramTokens.spaceMd) {
                    VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                        let costStr = record.formattedCost(currency: appState.selectedCurrency, usdToInrRate: appState.usdToInrRate)
                        Text("\(record.daySectionHeader) · \(record.formattedTimeAndDuration.replacingOccurrences(of: " | ", with: " · ")) · \(record.wordCount) words · \(record.wordsPerMinute) WPM · \(costStr)")
                            .font(SvaramFonts.monoMeta)
                            .foregroundStyle(SvaramTokens.textMuted)
                            .lineLimit(1)

                        HStack(spacing: SvaramTokens.spaceSm) {
                            Text(appState.combinedModePresetTitle(for: record.activeMode))
                                .font(SvaramFonts.sectionTitle)
                                .foregroundStyle(SvaramTokens.textPrimary)

                            if !record.targetAppName.isEmpty {
                                Text(record.targetAppName)
                                    .font(SvaramFonts.captionStrong)
                                    .foregroundStyle(SvaramTokens.textSecondary)
                                    .padding(.horizontal, SvaramTokens.spaceSm)
                                    .padding(.vertical, SvaramTokens.spaceXs)
                                    .background(
                                        RoundedRectangle(cornerRadius: SvaramTokens.microRadius, style: .continuous)
                                            .fill(SvaramTokens.bgCanvas)
                                    )
                            }
                        }
                    }

                    Spacer()

                    HStack(spacing: SvaramTokens.spaceSm) {
                        Button {
                            appState.copyRecord(record)
                        } label: {
                            Text(isCopied ? "Copied" : "Copy")
                                .font(SvaramFonts.control)
                                .foregroundStyle(isCopied ? SvaramTokens.statusSuccessInk : SvaramTokens.textPrimary)
                                .padding(.horizontal, SvaramTokens.spaceMd)
                                .frame(height: 32)
                                .background(
                                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                        .fill(SvaramTokens.bgSurfaceSubtle)
                                )
                                .overlay(
                                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                        .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                                )
                        }
                        .buttonStyle(.svaram)

                        Button {
                            appState.toggleEnhancePrompt(for: record.id)
                        } label: {
                            Text(isEnhancing ? "Finish Enhance" : "Enhance")
                                .font(SvaramFonts.controlStrong)
                                .foregroundStyle(isEnhancing ? SvaramTokens.accentAmberInk : SvaramTokens.bgSurface)
                                .padding(.horizontal, SvaramTokens.spaceMd)
                                .frame(height: 32)
                                .background(
                                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                        .fill(isEnhancing ? SvaramTokens.accentAmberWash : SvaramTokens.textPrimary)
                                )
                        }
                        .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius), tone: isEnhancing ? .surface : .inverse))

                        Button {
                            appState.pendingDeleteRecordId = record.id
                        } label: {
                            Text("Delete")
                                .font(SvaramFonts.control)
                                .foregroundStyle(SvaramTokens.statusErrorInk)
                                .padding(.horizontal, SvaramTokens.spaceMd)
                                .frame(height: 32)
                                .background(
                                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                        .fill(SvaramTokens.statusErrorWash)
                                )
                                .overlay(
                                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                        .strokeBorder(SvaramTokens.statusError.opacity(0.25), lineWidth: 1)
                                )
                        }
                        .buttonStyle(.svaram)
                    }
                }
                .padding(.horizontal, SvaramTokens.spaceXl)
                .padding(.vertical, SvaramTokens.spaceLg)

                Divider()
                    .overlay(SvaramTokens.borderSubtle)

                ScrollView {
                    VStack(alignment: .leading, spacing: SvaramTokens.spaceLg) {
                        if isTransforming {
                            HStack(spacing: SvaramTokens.spaceSm) {
                                ProgressView()
                                    .controlSize(.small)
                                Text("Rewriting transcript")
                                    .font(SvaramFonts.bodyStrong)
                                    .foregroundStyle(SvaramTokens.textSecondary)
                            }
                            .padding(.vertical, SvaramTokens.spaceMd)
                        } else if isEnhancing {
                            HStack(spacing: SvaramTokens.spaceSm) {
                                Circle()
                                    .fill(SvaramTokens.accentAmber)
                                    .frame(width: 6, height: 6)
                                Text("Listening for follow-up instructions")
                                    .font(SvaramFonts.bodyStrong)
                                    .foregroundStyle(SvaramTokens.accentAmberInk)
                            }
                        } else {
                            MarkdownTextView(text: record.displayedText, bodySize: 13)
                        }

                        if !record.originalTranscript.isEmpty {
                            VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
                                HStack {
                                    Text("Original speech")
                                        .font(SvaramFonts.monoMetaStrong)
                                        .foregroundStyle(SvaramTokens.textMuted)
                                    Spacer()
                                    Button {
                                        appState.toggleShowOriginal(for: record.id)
                                    } label: {
                                        Text(record.isShowingOriginal ? "Show formatted" : "Show original")
                                            .font(SvaramFonts.control)
                                            .foregroundStyle(SvaramTokens.accentAmberInk)
                                    }
                                    .buttonStyle(.svaram(.text))
                                }

                                Text("\"\(record.originalTranscript)\"")
                                    .font(SvaramFonts.body)
                                    .foregroundStyle(SvaramTokens.textSecondary)
                                    .lineSpacing(4)
                                    .textSelection(.enabled)
                                    .padding(SvaramTokens.spaceLg)
                                    .frame(maxWidth: .infinity, alignment: .leading)
                                    .background(
                                        RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                                            .fill(SvaramTokens.bgSurfaceSubtle)
                                    )
                                    .overlay(
                                        RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                                            .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                                    )
                            }
                            .padding(.top, SvaramTokens.spaceXs)
                        }
                    }
                    .padding(SvaramTokens.spaceXl)
                }

                Divider()
                    .overlay(SvaramTokens.borderSubtle)

                // Bottom Rewrite Mode Bar
                HStack(spacing: SvaramTokens.spaceMd) {
                    Text("Rewrite as")
                        .font(SvaramFonts.captionStrong)
                        .foregroundStyle(SvaramTokens.textMuted)

                    Spacer()

                    ScrollView(.horizontal, showsIndicators: false) {
                        HStack(spacing: SvaramTokens.spaceSm) {
                            ForEach([OutputMode.direct, .smartContextual, .structuredPrompt, .polish, .keyPoints, .formal, .short, .long]) { mode in
                                let isActive = (!record.isShowingOriginal && record.activeMode == mode)
                                Button {
                                    appState.selectOrGenerateVariant(for: record.id, mode: mode)
                                } label: {
                                    Text(mode.shortLabel)
                                        .font(isActive ? SvaramFonts.controlStrong : SvaramFonts.control)
                                        .foregroundStyle(isActive ? SvaramTokens.textPrimary : SvaramTokens.textSecondary)
                                        .padding(.horizontal, SvaramTokens.spaceMd)
                                        .frame(height: 28)
                                        .background(
                                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                                .fill(isActive ? SvaramTokens.bgSurfaceRaised : SvaramTokens.bgSurfaceSubtle)
                                        )
                                        .overlay(
                                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                                .strokeBorder(isActive ? SvaramTokens.borderStrong : SvaramTokens.borderSubtle, lineWidth: 1)
                                        )
                                }
                                .buttonStyle(.svaram)
                            }
                        }
                    }
                }
                .padding(.horizontal, SvaramTokens.spaceXl)
                .padding(.vertical, SvaramTokens.spaceMd)
            } else {
                VStack(spacing: SvaramTokens.spaceMd) {
                    Spacer()
                    SvaramBrandMark(size: 40)
                    Text("Select a transcript")
                        .font(SvaramFonts.sectionTitle)
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("Click any session on the left to inspect its structured output, verbatim speech, and rewrite options")
                        .font(SvaramFonts.body)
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
