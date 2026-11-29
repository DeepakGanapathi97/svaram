import SwiftUI
import SvaramModels
import SvaramState
import SvaramDesign
import SvaramComponents

/// Configures automatic local transcript history retention window and manual bulk clearing.
public struct HistoryRetentionCardView: View {
    @ObservedObject public var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceMd) {
            HStack {
                VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                    Text("Transcript History")
                        .font(SvaramFonts.cardTitle)
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("Transcripts older than the selected period are deleted automatically.")
                        .font(SvaramFonts.sans(12, weight: .regular))
                        .foregroundStyle(SvaramTokens.textSecondary)
                }

                Spacer()

                if !appState.history.isEmpty {
                    Button {
                        appState.clearHistory()
                    } label: {
                        Text("Clear All (\(appState.history.count))")
                            .font(SvaramFonts.captionStrong)
                            .monospacedDigit()
                            .foregroundStyle(SvaramTokens.statusErrorInk)
                            .padding(.horizontal, SvaramTokens.spaceMd)
                            .frame(height: 32)
                            .background(
                                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                    .fill(SvaramTokens.statusErrorWash)
                            )
                            .overlay(
                                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                    .strokeBorder(SvaramTokens.statusError.opacity(0.22), lineWidth: 1)
                            )
                    }
                    .buttonStyle(.svaram)
                }
            }

            HStack(spacing: SvaramTokens.spaceSm) {
                ForEach(HistoryRetentionOption.allCases) { option in
                    let isSelected = (appState.historyRetention == option)
                    Button {
                        appState.historyRetention = option
                    } label: {
                        Text(option.displayName)
                            .font(isSelected ? SvaramFonts.controlStrong : SvaramFonts.control)
                            .foregroundStyle(isSelected ? SvaramTokens.textPrimary : SvaramTokens.textSecondary)
                            .padding(.horizontal, SvaramTokens.spaceMd)
                            .frame(height: 32)
                            .background(
                                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                    .fill(isSelected ? SvaramTokens.bgSurfaceRaised : SvaramTokens.bgSurfaceSubtle)
                            )
                            .overlay(
                                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                    .strokeBorder(isSelected ? SvaramTokens.borderStrong : SvaramTokens.borderSubtle, lineWidth: 1)
                            )
                    }
                    .buttonStyle(.svaram)
                }
            }

            Divider()
                .overlay(SvaramTokens.borderSubtle.opacity(0.65))

            HStack {
                Text("Stored only on this Mac")
                    .font(SvaramFonts.caption)
                    .foregroundStyle(SvaramTokens.textMuted)
                Spacer()
                Text("\(appState.history.count) transcripts")
                    .font(SvaramFonts.monoMetaStrong)
                    .foregroundStyle(SvaramTokens.textSecondary)
            }
        }
        .svaramPreferencesCard()
    }
}
