import SwiftUI
import SvaramState
import SvaramDesign

/// Two-column Warm Stone Preferences view coordinating cloud status, prompt presets, usage telemetry, shortcut setup, and retention controls.
public struct PreferencesTabView: View {
    @ObservedObject public var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        ScrollViewReader { proxy in
            ScrollView {
                HStack(alignment: .top, spacing: SvaramTokens.spaceLg) {
                    VStack(spacing: SvaramTokens.spaceLg) {
                        CloudServiceCardView(appState: appState)
                        PromptModesCardView(appState: appState)
                        AppearanceCardView(appState: appState)
                    }
                    .frame(minWidth: 0, maxWidth: .infinity)

                    VStack(spacing: SvaramTokens.spaceLg) {
                        UsageEstimatorCardView(appState: appState)
                            .id("usage_cost_estimator_section")
                        ShortcutIntegrationCardView(appState: appState)
                            .id("hands_free_shortcut_section")
                        HistoryRetentionCardView(appState: appState)
                    }
                    .frame(minWidth: 0, maxWidth: .infinity)
                }
                .padding(SvaramTokens.spaceXl)
            }
            .background(SvaramTokens.bgCanvas)
            .onChange(of: appState.scrollToShortcutSettingsTrigger) { _, _ in
                scrollTo("hands_free_shortcut_section", using: proxy, delay: 0.08)
            }
            .onChange(of: appState.scrollToUsageSettingsTrigger) { _, _ in
                scrollTo("usage_cost_estimator_section", using: proxy, delay: 0.08)
            }
            .onAppear {
                if appState.draftInstructionText.isEmpty {
                    appState.editingMode = appState.selectedMode
                    appState.draftInstructionText = appState.instruction(for: appState.editingMode)
                }
                if appState.scrollToShortcutSettingsTrigger > 0 {
                    scrollTo("hands_free_shortcut_section", using: proxy, delay: 0.12)
                } else if appState.scrollToUsageSettingsTrigger > 0 {
                    scrollTo("usage_cost_estimator_section", using: proxy, delay: 0.12)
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
