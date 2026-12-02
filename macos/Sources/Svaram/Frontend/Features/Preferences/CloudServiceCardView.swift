import SwiftUI
import SvaramModels
import SvaramState
import SvaramDesign
import SvaramComponents

/// Temporary Preferences status card until the Gemini API key card replaces it.
public struct CloudServiceCardView: View {
    @ObservedObject public var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
            HStack(spacing: SvaramTokens.spaceSm) {
                Circle()
                    .fill(appState.isApiKeySaved ? SvaramTokens.statusSuccess : SvaramTokens.textMuted)
                    .frame(width: 6, height: 6)
                VStack(alignment: .leading, spacing: 2) {
                    Text("Gemini API key")
                        .font(SvaramFonts.bodyStrong)
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text(appState.isApiKeySaved ? "API key saved" : "No API key yet")
                        .font(SvaramFonts.caption)
                        .foregroundStyle(SvaramTokens.textSecondary)
                }
                Spacer(minLength: SvaramTokens.spaceSm)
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
            Text("Checking API key")
                .font(SvaramFonts.caption)
                .foregroundStyle(SvaramTokens.textSecondary)
        case .valid:
            HStack(spacing: SvaramTokens.spaceSm) {
                SvaramIcon(.check, size: 12)
                Text("API key verified")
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
