import SwiftUI

/// HelpTab provides in-app guidance, shortcut tips, mode breakdowns, and privacy disclosures.
/// Replaces legacy "How It Works" tab per UX-18.
public struct HelpTab: View {
    @ObservedObject var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                Text("Help & Guide")
                    .font(.system(size: 28, weight: .regular))
                    .foregroundStyle(SvaramTheme.textPrimary)

                // 1. Hands-Free Dictation Shortcut
                cardSection(title: "Hands-Free Voice Typing", icon: "keyboard") {
                    VStack(alignment: .leading, spacing: 8) {
                        Text("1. Press **\(appState.selectedHotkey.displayName)** once anywhere on your Mac to start speaking.")
                        Text("2. Speak naturally — Svaram captures audio continuously without holding the key.")
                        Text("3. Press **\(appState.selectedHotkey.displayName)** again when finished to transcribe and paste.")
                        Text("4. Press **Esc** or click the **✕** button on the floating pill to cancel while recording.")
                    }
                    .font(.system(size: 13))
                    .foregroundStyle(SvaramTheme.textSecondary)
                }

                // 2. Smart Contextual Polishing
                cardSection(title: "Smart Contextual Polishing", icon: "wand.and.stars") {
                    VStack(alignment: .leading, spacing: 8) {
                        Text("Svaram automatically recognizes your frontmost application (IDE, Slack, Gmail, browser) and structures speech appropriately without requiring manual style changes.")
                        Text("• In coding IDEs, speech is structured into crisp prompts and requirements.")
                        Text("• In team chat apps (Slack, WhatsApp), speech is formatted naturally into clean chat messages.")
                        Text("• In email clients, text is formatted with proper professional paragraphing.")
                    }
                    .font(.system(size: 13))
                    .foregroundStyle(SvaramTheme.textSecondary)
                }

                // 3. Privacy & Ledger
                cardSection(title: "Privacy & Retention", icon: "lock.shield") {
                    VStack(alignment: .leading, spacing: 8) {
                        Text("• **Zero Voice Retention:** Raw audio is streamed for inference and never permanently stored.")
                        Text("• **Local History:** Your dictations remain on your Mac and are automatically purged according to your retention setting (\(appState.historyRetention.displayName)).")
                        Text("• **Direct Insertion:** Text is inserted directly at your cursor via macOS Accessibility.")
                    }
                    .font(.system(size: 13))
                    .foregroundStyle(SvaramTheme.textSecondary)
                }
            }
            .padding(28)
        }
    }

    private func cardSection<Content: View>(title: String, icon: String, @ViewBuilder content: @escaping () -> Content) -> some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack(spacing: 8) {
                Image(systemName: icon)
                    .font(.system(size: 15))
                    .foregroundStyle(SvaramTheme.accentText)

                Text(title)
                    .font(.system(size: 15, weight: .bold))
                    .foregroundStyle(SvaramTheme.textPrimary)
            }

            content()
        }
        .padding(20)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }
}
