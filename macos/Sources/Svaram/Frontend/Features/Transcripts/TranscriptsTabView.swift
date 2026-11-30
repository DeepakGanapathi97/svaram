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

                TextField("Search", text: $appState.historySearchQuery)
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
                    .accessibilityLabel("Clear search")
                }
            }
            .padding(.horizontal, SvaramTokens.spaceMd)
            .frame(height: 32)
            .background(
                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                    .fill(SvaramTokens.bgInset)
            )
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                    .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
            )
            .padding(SvaramTokens.spaceMd)

            Rectangle().fill(SvaramTokens.borderHairline).frame(height: 1)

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
                                .font(SvaramFonts.captionStrong)
                                .foregroundStyle(SvaramTokens.textSecondary)
                                .padding(.horizontal, SvaramTokens.spaceLg + SvaramTokens.spaceXs)
                                .padding(.top, SvaramTokens.spaceLg)
                                .padding(.bottom, SvaramTokens.spaceXs)
                                .frame(maxWidth: .infinity, alignment: .leading)

                            ForEach(section.items) { record in
                                let isSelected = (activeRecord?.id == record.id)
                                Button {
                                    appState.selectedTranscriptRecordId = record.id
                                } label: {
                                    VStack(alignment: .leading, spacing: 2) {
                                        Text(singleLinePreview(record.displayedText))
                                            .font(isSelected ? SvaramFonts.bodyStrong : SvaramFonts.body)
                                            .foregroundStyle(SvaramTokens.textPrimary)
                                            .lineLimit(1)
                                        Text(rowMeta(record))
                                            .font(SvaramFonts.caption.monospacedDigit())
                                            .foregroundStyle(SvaramTokens.textMuted)
                                            .lineLimit(1)
                                    }
                                    .padding(.horizontal, SvaramTokens.spaceMd)
                                    .padding(.vertical, 10)
                                    .frame(maxWidth: .infinity, alignment: .leading)
                                    .background(
                                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                            .fill(isSelected ? SvaramTokens.bgRaised : Color.clear)
                                    )
                                }
                                .buttonStyle(.svaram)
                                .padding(.horizontal, SvaramTokens.spaceSm)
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
                .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
        )
    }

    private var detailInspectorPane: some View {
        VStack(alignment: .leading, spacing: 0) {
            if let record = activeRecord {
                let isTransforming = appState.isTransformingRecord(record.id)
                let isEnhancing = (appState.enhancingRecordId == record.id)
                let isCopied = (appState.copiedRecordId == record.id)

                // Detail header: title, one quiet meta line, actions
                HStack(alignment: .center, spacing: SvaramTokens.spaceMd) {
                    VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                        Text(appState.combinedModePresetTitle(for: record.activeMode))
                            .font(SvaramFonts.sectionTitle)
                            .foregroundStyle(SvaramTokens.textPrimary)
                        Text(detailMeta(record))
                            .font(SvaramFonts.caption.monospacedDigit())
                            .foregroundStyle(SvaramTokens.textMuted)
                            .lineLimit(1)
                    }

                    Spacer()

                    HStack(spacing: SvaramTokens.spaceSm) {
                        Button {
                            appState.copyRecord(record)
                        } label: {
                            SvaramButtonLabel(isCopied ? "Copied" : "Copy", icon: isCopied ? .check : .copy)
                        }
                        .buttonStyle(.svaram)

                        Button {
                            appState.toggleEnhancePrompt(for: record.id)
                        } label: {
                            SvaramButtonLabel(isEnhancing ? "Finish" : "Enhance", icon: .micPlus, kind: isEnhancing ? .capture : .primary)
                        }
                        .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius), tone: isEnhancing ? .surface : .inverse))
                        .help("Speak more to extend this result")

                        Button {
                            appState.pendingDeleteRecordId = record.id
                        } label: {
                            SvaramButtonLabel("Delete", icon: .trash)
                        }
                        .buttonStyle(.svaram)
                    }
                }
                .padding(.horizontal, SvaramTokens.spaceXl)
                .padding(.vertical, SvaramTokens.spaceLg)

                Rectangle().fill(SvaramTokens.borderHairline).frame(height: 1)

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
                                    .fill(SvaramTokens.accentBase)
                                    .frame(width: 6, height: 6)
                                Text("Listening for follow-up instructions")
                                    .font(SvaramFonts.bodyStrong)
                                    .foregroundStyle(SvaramTokens.accentInk)
                            }
                        } else {
                            MarkdownTextView(text: record.displayedText, bodySize: 14)
                        }

                        if !record.originalTranscript.isEmpty {
                            VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
                                HStack {
                                    Text("Original speech")
                                        .font(SvaramFonts.captionStrong)
                                        .foregroundStyle(SvaramTokens.textSecondary)
                                    Spacer()
                                    Button {
                                        appState.toggleShowOriginal(for: record.id)
                                    } label: {
                                        Text(record.isShowingOriginal ? "Show formatted" : "Show original")
                                            .font(SvaramFonts.control)
                                            .foregroundStyle(SvaramTokens.textSecondary)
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
                                            .fill(SvaramTokens.bgInset)
                                    )
                                    .overlay(
                                        RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                                            .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
                                    )
                            }
                            .padding(.top, SvaramTokens.spaceXs)
                        }
                    }
                    .padding(SvaramTokens.spaceXl)
                    .frame(maxWidth: 800, alignment: .leading)
                    .frame(maxWidth: .infinity, alignment: .leading)
                }

                Rectangle().fill(SvaramTokens.borderHairline).frame(height: 1)

                // Rewrite with the same mode picker as Studio
                HStack(spacing: SvaramTokens.spaceMd) {
                    Text("Rewrite as")
                        .font(SvaramFonts.control)
                        .foregroundStyle(SvaramTokens.textSecondary)
                    SvaramModePicker(
                        selection: Binding(
                            get: { record.activeMode },
                            set: { appState.selectOrGenerateVariant(for: record.id, mode: $0) }
                        ),
                        disabled: isTransforming || isEnhancing
                    )
                    Spacer()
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
                    Text("Pick a dictation on the left to read, copy or rewrite it")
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
                .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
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

    private func rowMeta(_ rec: DictationRecord) -> String {
        let time = rec.formattedTimeAndDuration.components(separatedBy: " | ").first ?? rec.formattedTimeAndDuration
        return [time, rec.targetAppName, rec.activeMode.title].filter { !$0.isEmpty }.joined(separator: " · ")
    }

    private func detailMeta(_ rec: DictationRecord) -> String {
        let cost = rec.formattedCost(currency: appState.selectedCurrency, usdToInrRate: appState.usdToInrRate)
        var parts = [rec.daySectionHeader, rec.formattedTimeAndDuration.replacingOccurrences(of: " | ", with: " · ")]
        if !rec.targetAppName.isEmpty { parts.append(rec.targetAppName) }
        parts.append("\(rec.wordCount) words")
        if rec.wordsPerMinute > 0 { parts.append("\(rec.wordsPerMinute) WPM") }
        parts.append(cost)
        return parts.joined(separator: " · ")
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
