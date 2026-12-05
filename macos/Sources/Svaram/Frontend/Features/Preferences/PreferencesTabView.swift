import SwiftUI
import SvaramState
import SvaramDesign

/// Two-column Warm Stone Preferences view coordinating shortcut setup, output modes, AI engine, optional Gemini key, retention, and appearance controls.
public struct PreferencesTabView: View {
    @ObservedObject public var appState: AppState

    /// Keeps cards readable when the window is very wide or full screen.
    static let maxContentWidth: CGFloat = 1180

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        ScrollViewReader { proxy in
            ScrollView {
                // Most-used settings first: shortcut and output modes on the left,
                // AI engine, Gemini API key, transcript retention, and appearance on the right.
                HStack(alignment: .top, spacing: SvaramTokens.spaceLg) {
                    VStack(spacing: SvaramTokens.spaceLg) {
                        ShortcutIntegrationCardView(appState: appState)
                            .id("hands_free_shortcut_section")
                        PromptModesCardView(appState: appState)
                    }
                    .frame(minWidth: 0, maxWidth: .infinity)

                    VStack(spacing: SvaramTokens.spaceLg) {
                        LocalEnginesCardView(appState: appState)
                        if appState.transcriptionSource == .geminiCloud {
                            GeminiKeyCardView(appState: appState)
                        }
                        HistoryRetentionCardView(appState: appState)
                        AppearanceCardView(appState: appState)
                    }
                    .frame(minWidth: 0, maxWidth: .infinity)
                }
                .frame(maxWidth: Self.maxContentWidth)
                .frame(maxWidth: .infinity)
                .padding(SvaramTokens.spaceXl)
            }
            .background(SvaramTokens.bgCanvas)
            .onChange(of: appState.scrollToShortcutSettingsTrigger) { _, _ in
                scrollTo("hands_free_shortcut_section", using: proxy, delay: 0.08)
            }
            .onAppear {
                if appState.draftInstructionText.isEmpty {
                    appState.editingMode = appState.selectedMode
                    appState.draftInstructionText = appState.instruction(for: appState.editingMode)
                }
                if appState.scrollToShortcutSettingsTrigger > 0 {
                    scrollTo("hands_free_shortcut_section", using: proxy, delay: 0.12)
                }
            }
        }
    }

    private func scrollTo(_ id: String, using proxy: ScrollViewProxy, delay: TimeInterval) {
        DispatchQueue.main.asyncAfter(deadline: .now() + delay) {
            withAnimation(SvaramMotion.easeOut(SvaramMotion.smoothDuration)) {
                proxy.scrollTo(id, anchor: .top)
            }
        }
    }
}

extension View {
    func svaramPreferencesCard(padding: CGFloat = SvaramTokens.spaceLg) -> some View {
        self
            .padding(padding)
            .background(
                RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                    .fill(SvaramTokens.bgSurface)
            )
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                    .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
            )
    }
}
