import SwiftUI
import SvaramModels
import SvaramState
import SvaramDesign
import SvaramComponents

/// Configures automatic local transcript history retention window and manual bulk clearing.
public struct HistoryRetentionCardView: View {
    @ObservedObject public var appState: AppState
    @StateObject private var confirmClear = PreferencesConfirmationModel()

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
                        confirmClear.isConfirming = true
                    } label: {
                        SvaramButtonLabel("Clear All")
                    }
                    .buttonStyle(.svaram)
                }
            }

            SvaramSegmentedTrack {
                ForEach(HistoryRetentionOption.allCases) { option in
                    Button {
                        appState.historyRetention = option
                    } label: {
                        SvaramSegmentLabel(option.displayName, isSelected: appState.historyRetention == option)
                    }
                    .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius - 2)))
                }
            }
            .fixedSize()

            Rectangle().fill(SvaramTokens.borderHairline).frame(height: 1)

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
        .confirmationDialog("Delete all \(appState.history.count) transcripts?", isPresented: $confirmClear.isConfirming) {
            Button("Delete All", role: .destructive) { appState.clearHistory() }
            Button("Cancel", role: .cancel) {}
        } message: {
            Text("This cannot be undone.")
        }
    }
}
