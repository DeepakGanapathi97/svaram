import SwiftUI
import SvaramModels
import SvaramState
import SvaramDesign
import SvaramComponents

/// Configures the user's Gemini API key in Keychain, verifies connectivity, and selects the active model.
public struct GeminiKeyCardView: View {
    @ObservedObject public var appState: AppState
    @StateObject private var confirmRemove = PreferencesConfirmationModel()

    public init(appState: AppState) {
        self.appState = appState
    }

    private var isVerifying: Bool {
        appState.apiKeyVerificationState == .verifying
    }

    public var body: some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceMd) {
            HStack(alignment: .top, spacing: SvaramTokens.spaceMd) {
                VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                    Text(AppState.geminiKeyTitle)
                        .font(SvaramFonts.cardTitle)
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text(AppState.geminiKeySubtitle)
                        .font(SvaramFonts.control)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .fixedSize(horizontal: false, vertical: true)
                }

                Spacer(minLength: SvaramTokens.spaceSm)

                Link(destination: AppState.geminiApiKeyPortalURL) {
                    HStack(spacing: SvaramTokens.spaceXs) {
                        Text("Get free key")
                            .font(SvaramFonts.controlStrong)
                        SvaramIcon(.external, size: 12)
                    }
                    .foregroundStyle(SvaramTokens.accentInk)
                }
                .buttonStyle(.svaram(.text))
                .help("Open Google AI Studio in your browser")
            }

            if appState.isApiKeySaved {
                savedKeySection
                modelSelectionRow
            } else {
                GeminiKeyInputRow(appState: appState)
            }

            GeminiKeyStatusBanner(state: appState.apiKeyVerificationState)

            Text("Your key stays in macOS Keychain.")
                .font(SvaramFonts.caption)
                .foregroundStyle(SvaramTokens.textMuted)
                .fixedSize(horizontal: false, vertical: true)
        }
        .svaramPreferencesCard()
        .confirmationDialog("Remove saved Gemini API key?", isPresented: $confirmRemove.isConfirming) {
            Button("Remove Key", role: .destructive) { appState.replaceApiKey() }
            Button("Cancel", role: .cancel) {}
        } message: {
            Text("You can add a new Gemini API key anytime in Preferences or Setup.")
        }
    }

    private var savedKeySection: some View {
        HStack(spacing: SvaramTokens.spaceSm) {
            Circle()
                .fill(SvaramTokens.statusSuccess)
                .frame(width: 6, height: 6)

            Text(AppState.geminiKeyReadyStatus)
                .font(SvaramFonts.controlStrong)
                .foregroundStyle(SvaramTokens.textPrimary)

            if !appState.maskedApiKey.isEmpty {
                Text(appState.maskedApiKey)
                    .font(SvaramFonts.monoMetaStrong)
                    .foregroundStyle(SvaramTokens.textSecondary)
            }

            Spacer(minLength: SvaramTokens.spaceSm)

            Button {
                appState.replaceApiKey()
            } label: {
                SvaramButtonLabel("Replace")
            }
            .buttonStyle(.svaram)

            Button {
                confirmRemove.isConfirming = true
            } label: {
                SvaramButtonLabel("Remove")
            }
            .buttonStyle(.svaram)
        }
        .padding(.horizontal, SvaramTokens.spaceMd)
        .padding(.vertical, SvaramTokens.spaceSm)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .fill(SvaramTokens.bgInset)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
        )
    }

    private var modelSelectionRow: some View {
        HStack(spacing: SvaramTokens.spaceSm) {
            Text("Model")
                .font(SvaramFonts.controlStrong)
                .foregroundStyle(SvaramTokens.textPrimary)

            Spacer(minLength: SvaramTokens.spaceSm)

            if appState.fetchedRemoteModels.isEmpty {
                Button {
                    appState.verifyAndSaveApiKey()
                } label: {
                    SvaramButtonLabel(isVerifying ? "Checking" : "Refresh models", icon: .refresh)
                }
                .buttonStyle(.svaram)
                .disabled(isVerifying)
            }

            Menu {
                ForEach(appState.selectableGeminiModels, id: \.self) { modelId in
                    Toggle(
                        GeminiModelInfo.displayName(for: modelId),
                        isOn: Binding(
                            get: { appState.effectiveModelId == modelId },
                            set: { _ in appState.selectModel(modelId) }
                        )
                    )
                }
            } label: {
                HStack(spacing: SvaramTokens.spaceSm) {
                    Text(GeminiModelInfo.displayName(for: appState.effectiveModelId))
                        .font(SvaramFonts.controlStrong)
                        .foregroundStyle(SvaramTokens.textPrimary)
                        .lineLimit(1)
                    SvaramIcon(.chevronDown, size: 12)
                        .foregroundStyle(SvaramTokens.textSecondary)
                }
                .padding(.horizontal, SvaramTokens.spaceMd)
                .frame(height: 32)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .fill(SvaramTokens.bgSurface)
                )
                .overlay(
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .strokeBorder(SvaramTokens.borderStrong, lineWidth: 1)
                )
            }
            .menuStyle(.button)
            .buttonStyle(.svaram)
            .menuIndicator(.hidden)
            .fixedSize()
        }
    }
}

/// Shared key entry field, Paste button, and Save-and-verify control used in Preferences and Setup.
struct GeminiKeyInputRow: View {
    @ObservedObject var appState: AppState

    private var isVerifying: Bool {
        appState.apiKeyVerificationState == .verifying
    }

    var body: some View {
        HStack(spacing: SvaramTokens.spaceSm) {
            HStack(spacing: SvaramTokens.spaceSm) {
                SvaramIcon(.lock, size: SvaramTokens.iconSizeSmall)
                    .foregroundStyle(SvaramTokens.textMuted)
                SecureField("Paste your Gemini API key", text: $appState.apiKey)
                    .textFieldStyle(.plain)
                    .font(SvaramFonts.control)
                    .foregroundStyle(SvaramTokens.textPrimary)
                    .onSubmit {
                        appState.verifyAndSaveApiKey()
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
                    .strokeBorder(SvaramTokens.borderStrong, lineWidth: 1)
            )

            Button {
                appState.pasteApiKeyFromClipboard()
            } label: {
                SvaramButtonLabel("Paste", icon: .clipboard)
            }
            .buttonStyle(.svaram)
            .disabled(isVerifying)

            Button {
                appState.verifyAndSaveApiKey()
            } label: {
                SvaramButtonLabel(isVerifying ? "Checking" : "Save and verify", kind: .primary)
            }
            .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius), tone: .inverse))
            .disabled(isVerifying)
        }
    }
}

/// Shared verification progress, success, and error banner for Gemini key entry.
struct GeminiKeyStatusBanner: View {
    let state: AppState.VerificationState

    var body: some View {
        switch state {
        case .idle:
            EmptyView()
        case .verifying:
            HStack(spacing: SvaramTokens.spaceSm) {
                ProgressView()
                    .controlSize(.small)
                    .scaleEffect(0.7)
                Text("Checking API key")
                    .font(SvaramFonts.caption)
                    .foregroundStyle(SvaramTokens.textSecondary)
            }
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
                    .fixedSize(horizontal: false, vertical: true)
            }
            .foregroundStyle(SvaramTokens.statusErrorInk)
        }
    }
}
