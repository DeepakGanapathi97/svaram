import SwiftUI

/// Interactive architecture, shortcuts, and mode guide.
public struct HowItWorksTabView: View {
    @ObservedObject var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 18) {
                VStack(alignment: .leading, spacing: 4) {
                    Text("How Svaram Works")
                        .font(SvaramTheme.fontDisplay(size: 28, weight: .bold))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    Text("Turn your natural spoken thoughts into clear, structured prompts or polished writing anywhere on your Mac.")
                        .font(SvaramTheme.fontSans(size: 14))
                        .foregroundStyle(SvaramTheme.textSecondary)
                }

                guideCard(
                    icon: "waveform.badge.mic",
                    title: "1. Quick Start — Hands-Free Dictation Anywhere",
                    body: "Place your cursor in any text field, code editor, chat app, or email client. Press your dedicated shortcut key (\(appState.selectedHotkey.displayName)) once to start speaking hands-free—even if you pause or think out loud. Svaram's floating pill displays your real-time audio waveform. Press the shortcut key again (or click ✓) when done to format and auto-paste at your cursor via ⌘V.",
                    highlight: "Hands-Free Hotkey"
                )

                guideCard(
                    icon: "sparkles",
                    title: "2. Autonomous Smart Contextual Intelligence",
                    body: """
                    Svaram reads your active app, focused window title, document name, and cursor selection (always skipping password fields) to choose the cleanest structure:

                    • AI Agents & IDEs (Cursor, Xcode, VS Code, Warp, Terminal): Keeps questions and direct commands fast and headerless; shapes deeper multi-step briefs or explicit "work as..." requests cleanly.
                    • Messaging & Email (Slack, WhatsApp, Mail, Gmail tabs): Natural team messages or crisp emails with technical symbol casing intact.
                    • Notes, Docs & Browsers: Detects GitHub PRs, Docs, Notion, and Linear context automatically without hallucinated fluff.
                    """,
                    highlight: "Default Mode"
                )

                guideCard(
                    icon: "bolt.fill",
                    title: "3. Single-Pass Managed Cloud or BYOK Pipeline",
                    body: "Speech audio is compressed in RAM to 24 kbps ADTS AAC and processed in a single pass via Gemini 3.5 Flash-Lite. Zero local setup is required via Svaram's Edge Proxy, or plug in your own Keychain-protected Gemini API key in Settings.",
                    highlight: "Single-Pass SSE"
                )

                guideCard(
                    icon: "wand.and.stars",
                    title: "4. Output Styles, History & Direct Verbatim",
                    body: "Switch output styles on any history card in one click (Smart Contextual, Polish, Direct, Structured Prompt, Key Points, Formal, Short, Long), enhance a saved prompt with follow-up voice instructions, or switch to Direct for verbatim 0-rewrite transcription.",
                    highlight: "8 Output Styles"
                )

                guideCard(
                    icon: "shield.checkerboard",
                    title: "5. Shortcuts, Auto-Cleanup & Privacy",
                    body: "Choose your hands-free hotkey (Right Option, Left Option, or Fn / Globe) and auto-cleanup window (1h, 24h, 7d, 30d). Password inputs are excluded at the Accessibility layer and URL query parameters are scrubbed automatically.",
                    highlight: "Privacy First"
                )
            }
            .padding(SvaramTheme.spaceXl)
        }
    }

    private func guideCard(icon: String, title: String, body: String, highlight: String? = nil) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 10) {
                Image(systemName: icon)
                    .font(.system(size: 16, weight: .semibold))
                    .foregroundStyle(SvaramTheme.accentPrimary)
                    .frame(width: 28, height: 28)
                    .background(SvaramTheme.accentSubtle, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))

                Text(title)
                    .font(SvaramTheme.fontSans(size: 15.5, weight: .bold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Spacer()

                if let highlight {
                    Text(highlight)
                        .font(SvaramTheme.fontSans(size: 11, weight: .semibold))
                        .foregroundStyle(SvaramTheme.accentPrimary)
                        .padding(.horizontal, 10)
                        .padding(.vertical, 3.5)
                        .background(SvaramTheme.accentSubtle, in: Capsule())
                }
            }

            MarkdownText(
                body,
                font: SvaramTheme.fontSans(size: 13.5),
                color: SvaramTheme.textSecondary,
                lineSpacing: 4
            )
        }
        .padding(20)
        .background(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .fill(SvaramTheme.surfaceBg)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }
}
