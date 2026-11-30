import SwiftUI
import SvaramModels
import SvaramState
import SvaramDesign
import SvaramComponents

/// Displays Svaram Cloud Service connection status and verification action in Preferences.
public struct CloudServiceCardView: View {
    @ObservedObject public var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        // A status line, not a setting: one row with a quiet check button.
        VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
            HStack(spacing: SvaramTokens.spaceSm) {
                Circle()
                    .fill(SvaramTokens.statusSuccess)
                    .frame(width: 6, height: 6)
                VStack(alignment: .leading, spacing: 2) {
                    Text(AppState.cloudServiceTitle)
                        .font(SvaramFonts.bodyStrong)
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text(AppState.cloudServiceStatusLabel)
                        .font(SvaramFonts.caption)
                        .foregroundStyle(SvaramTokens.textSecondary)
                }
                Spacer(minLength: SvaramTokens.spaceSm)
                Button {
                    appState.checkCloudConnection()
                } label: {
                    HStack(spacing: SvaramTokens.spaceXs) {
                        if appState.apiKeyVerificationState == .verifying {
                            ProgressView()
                                .controlSize(.small)
                                .scaleEffect(0.68)
                        }
                        Text(AppState.cloudConnectionButtonTitle)
                            .font(SvaramFonts.control)
                    }
                    .foregroundStyle(SvaramTokens.textPrimary)
                    .padding(.horizontal, SvaramTokens.spaceMd)
                    .frame(height: 30)
                    .overlay(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                            .strokeBorder(SvaramTokens.borderStrong, lineWidth: 1)
                    )
                }
                .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius)))
            }

            statusBanner
        }
        .svaramPreferencesCard(padding: SvaramTokens.spaceMd)
    }

    @ViewBuilder
    private var statusBanner: some View {
        switch appState.apiKeyVerificationState {
        case .idle:
            EmptyView()
        case .verifying:
            Text("Checking service connection")
                .font(SvaramFonts.caption)
                .foregroundStyle(SvaramTokens.textSecondary)
        case .valid:
            HStack(spacing: SvaramTokens.spaceSm) {
                SvaramIcon(.check, size: 12)
                Text(AppState.cloudConnectionReadyMessage)
                    .font(SvaramFonts.captionStrong)
            }
            .foregroundStyle(SvaramTokens.statusSuccessInk)
        case .invalid(let err):
            HStack(spacing: SvaramTokens.spaceSm) {
                SvaramIcon(.alert, size: 12)
                Text(err)
                    .font(SvaramFonts.captionStrong)
            }
            .foregroundStyle(SvaramTokens.statusErrorInk)
        }
    }
}
