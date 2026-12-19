import SwiftUI
import SvaramModels
import SvaramState
import SvaramDesign
import SvaramComponents

private struct StudioKeycapFrame<Content: View>: View {
    @ViewBuilder let content: () -> Content

    var body: some View {
        content()
            .font(SvaramFonts.captionStrong)
            .foregroundStyle(SvaramTokens.textSecondary)
            .padding(.horizontal, 6)
            .frame(height: 20)
            .background(
                RoundedRectangle(cornerRadius: SvaramTokens.microRadius, style: .continuous)
                    .fill(SvaramTokens.bgSurface)
            )
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTokens.microRadius, style: .continuous)
                    .strokeBorder(SvaramTokens.borderStrong, lineWidth: 1)
            )
    }
}

/// Small keycap for shortcut hints.
struct StudioKeycap: View {
    let label: String

    init(_ label: String) {
        self.label = label
    }

    var body: some View {
        StudioKeycapFrame {
            Text(label)
        }
    }
}

/// Dynamic keycap reflecting the user's active global hotkey.
struct StudioHotkeyKeycap: View {
    let hotkey: HotkeyOption

    init(_ hotkey: HotkeyOption) {
        self.hotkey = hotkey
    }

    var body: some View {
        StudioKeycapFrame {
            HotkeyChipLabel(hotkey, compact: true)
        }
    }
}

/// Studio's right rail: the latest dictations (open in Transcripts, insert into the draft, or copy).
struct StudioRecentRail: View {
    @ObservedObject var appState: AppState

    private var recent: [DictationRecord] { Array(appState.history.prefix(8)) }

    var body: some View {
        VStack(spacing: 0) {
            HStack {
                Text("Recent")
                    .font(SvaramFonts.cardTitle)
                    .foregroundStyle(SvaramTokens.textPrimary)
                Spacer()
                Button {
                    appState.selectedTab = .transcripts
                } label: {
                    HStack(spacing: 2) {
                        Text("See all")
                        SvaramIcon(.chevronRight, size: 12)
                    }
                    .font(SvaramFonts.control)
                    .foregroundStyle(SvaramTokens.textSecondary)
                }
                .buttonStyle(.svaram(.text))
            }
            .padding(.horizontal, SvaramTokens.spaceLg)
            .frame(height: 57)

            Rectangle().fill(SvaramTokens.borderHairline).frame(height: 1)

            if recent.isEmpty {
                VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                    Text("No dictations yet")
                        .font(SvaramFonts.bodyStrong)
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("Everything you dictate, here or in other apps, shows up here.")
                        .font(SvaramFonts.control)
                        .foregroundStyle(SvaramTokens.textSecondary)
                }
                .padding(SvaramTokens.spaceLg)
                .frame(maxWidth: .infinity, alignment: .leading)
                Spacer(minLength: 0)
            } else {
                ScrollView {
                    VStack(spacing: 0) {
                        ForEach(Array(recent.enumerated()), id: \.element.id) { index, record in
                            recentRow(record)
                            if index < recent.count - 1 {
                                Rectangle().fill(SvaramTokens.borderHairline).frame(height: 1)
                                    .padding(.horizontal, SvaramTokens.spaceLg)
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
        .clipShape(RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
        )
    }

    private func recentRow(_ record: DictationRecord) -> some View {
        let isCopied = appState.copiedRecordId == record.id
        return VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
            Text(preview(record.displayedText))
                .font(SvaramFonts.control)
                .foregroundStyle(SvaramTokens.textPrimary)
                .lineLimit(2)
                .fixedSize(horizontal: false, vertical: true)
            HStack(spacing: SvaramTokens.spaceXs) {
                Text(meta(record))
                    .font(SvaramFonts.caption.monospacedDigit())
                    .foregroundStyle(SvaramTokens.textMuted)
                    .lineLimit(1)
                Spacer(minLength: SvaramTokens.spaceSm)
                Button {
                    appState.insertIntoStudioDraft(record.displayedText)
                } label: {
                    Text("Insert")
                        .font(SvaramFonts.captionStrong)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .padding(.horizontal, 6)
                        .frame(height: 24)
                }
                .buttonStyle(.svaram(.rounded(SvaramTokens.microRadius + 2)))
                .help("Insert into the draft at the cursor")
                Button {
                    appState.copyRecord(record)
                } label: {
                    SvaramIcon(isCopied ? .check : .copy, size: SvaramTokens.iconSizeSmall)
                        .foregroundStyle(isCopied ? SvaramTokens.statusSuccessInk : SvaramTokens.textSecondary)
                        .frame(width: 24, height: 24)
                }
                .buttonStyle(.svaram)
                .help("Copy")
                .accessibilityLabel(isCopied ? "Copied" : "Copy")
            }
        }
        .padding(.horizontal, SvaramTokens.spaceLg)
        .padding(.vertical, SvaramTokens.spaceMd)
        .contentShape(Rectangle())
        .onTapGesture {
            appState.selectedTranscriptRecordId = record.id
            appState.selectedTab = .transcripts
        }
        .help("Open in Transcripts")
    }

    private func meta(_ record: DictationRecord) -> String {
        let time = record.formattedTimeAndDuration.components(separatedBy: " | ").first ?? ""
        return [time, record.targetAppName].filter { !$0.isEmpty }.joined(separator: " · ")
    }

    private func preview(_ text: String) -> String {
        text.replacingOccurrences(of: "\n", with: " ").trimmingCharacters(in: .whitespacesAndNewlines)
    }
}
