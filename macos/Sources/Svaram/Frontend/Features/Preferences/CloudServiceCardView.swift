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
        VStack(alignment: .leading, spacing: SvaramTokens.spaceMd) {
            VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                Text(AppState.cloudServiceTitle)
                    .font(SvaramFonts.cardTitle)
                    .foregroundStyle(SvaramTokens.textPrimary)
                Text(AppState.cloudServiceSubtitle)
                    .font(SvaramFonts.sans(12, weight: .regular))
                    .foregroundStyle(SvaramTokens.textSecondary)
            }

            HStack(spacing: SvaramTokens.spaceSm) {
                Circle()
                    .fill(SvaramTokens.statusSuccess)
                    .frame(width: 6, height: 6)

                Text(AppState.cloudServiceStatusLabel)
                    .font(SvaramFonts.controlStrong)
                    .foregroundStyle(SvaramTokens.textPrimary)

                Spacer()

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
                            .font(SvaramFonts.controlStrong)
                    }
                    .foregroundStyle(SvaramTokens.bgSurface)
                    .padding(.horizontal, SvaramTokens.spaceMd)
                    .frame(height: 32)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                            .fill(SvaramTokens.textPrimary)
                    )
                }
                .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius), tone: .inverse))
            }
            .padding(.horizontal, SvaramTokens.spaceMd)
            .padding(.vertical, SvaramTokens.spaceSm)
            .background(
                RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                    .fill(SvaramTokens.bgSurfaceSubtle)
            )
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                    .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
            )

            statusBanner
        }
        .svaramPreferencesCard()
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
