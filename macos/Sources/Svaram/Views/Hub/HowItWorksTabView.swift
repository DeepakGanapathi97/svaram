import SwiftUI

/// Guide view opened via the top-right Help button, preserving all Svaram documentation in Warm Stone Light cards.
public struct HowItWorksTabView: View {
    @ObservedObject public var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                HStack {
                    VStack(alignment: .leading, spacing: 3) {
                        Text("How Svaram Works")
                            .font(SvaramFonts.sans(22, weight: .bold))
                            .foregroundStyle(SvaramTokens.textPrimary)
                        Text("Turn spoken thoughts into structured prompts or clean writing anywhere on your Mac.")
                            .font(SvaramFonts.sans(13, weight: .regular))
                            .foregroundStyle(SvaramTokens.textSecondary)
                    }
                    Spacer()
                    Button {
                        appState.selectedTab = .record
                    } label: {
                        Text("Back to Studio")
                            .font(SvaramFonts.sans(12, weight: .semibold))
                            .foregroundStyle(SvaramTokens.bgSurface)
                            .padding(.horizontal, 14)
                            .padding(.vertical, 7)
                            .background(Capsule().fill(SvaramTokens.textPrimary))
                    }
                    .buttonStyle(.plain)
                }

                guideCard(
                    icon: .mic,
                    title: "1. Quick Start: Hands-Free Dictation Anywhere",
                    body: "Place your cursor in any editor, chat app, or email field. Press your shortcut key (\(appState.selectedHotkey.displayName)) once to speak hands-free while the obsidian status pill animates live to your voice. Press the shortcut again or click Confirm on the pill to format and auto-paste at your cursor.",
                    badge: "Hands-Free Hotkey"
                )

                guideCard(
                    icon: .compass,
                    title: "2. Autonomous Smart Contextual Intelligence",
                    body: "Svaram reads your active app, focused window title, document name, and cursor selection (automatically excluding password fields) to tailor clean questions, agent directives, debug briefs, code reviews, team messages, or stakeholder emails.",
                    badge: "Default Mode"
                )

                guideCard(
                    icon: .terminal,
                    title: "3. Output Mode Matrix & Style Sub-Options",
                    body: "Pick any core mode in Studio or click its trailing dropdown chevron to choose a specialized register, such as Adaptive Spec, Direct Prompt, Dynamic Persona (Work as...), Deep Engineering Spec, Balanced Polish, or Executive.",
                    badge: "8 Modes"
                )

                guideCard(
                    icon: .bolt,
                    title: "4. Single-Pass Engine (Gemini 3.5 Flash-Lite)",
                    body: "Transcription and contextual formatting execute together inside a single multimodal Gemini call, eliminating multi-model waterfall hops while keeping battery use near zero on your Mac.",
                    badge: "Single-Pass"
                )

                guideCard(
                    icon: .history,
                    title: "5. Master-Detail Transcripts & Rewrites",
                    body: "Review previous dictations grouped by date in Transcripts, inspect verbatim spoken audio alongside formatted output, toggle or copy text with one click, and rewrite into any other mode without recording again.",
                    badge: "Non-Destructive"
                )

                guideCard(
                    icon: .book,
                    title: "6. Vocabulary & Token Billing Telemetry",
                    body: "Canonical product and code terms (\(AppState.defaultDictionaryTerms.joined(separator: ", "))) live in Vocabulary so Gemini spells proper nouns accurately. Monitor live cost in INR or USD alongside words per minute from Preferences or the top bar.",
                    badge: "Transparent"
                )
            }
            .padding(24)
            .frame(maxWidth: 920)
            .frame(maxWidth: .infinity)
        }
        .background(SvaramTokens.bgCanvas)
    }

    private func guideCard(icon: SvaramIconName, title: String, body: String, badge: String) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 8) {
                SvaramIcon(icon, size: 15, lineWidth: 1.9)
                    .foregroundStyle(SvaramTokens.accentPrimary)

                Text(title)
                    .font(SvaramFonts.sans(14, weight: .bold))
                    .foregroundStyle(SvaramTokens.textPrimary)

                Spacer()

                Text(badge)
                    .font(SvaramFonts.mono(10.5, weight: .semibold))
                    .foregroundStyle(SvaramTokens.accentAmberInk)
                    .padding(.horizontal, 9)
                    .padding(.vertical, 3)
                    .background(Capsule().fill(SvaramTokens.accentAmberWash))
            }

            Text(body)
                .font(SvaramFonts.sans(12.5, weight: .regular))
                .foregroundStyle(SvaramTokens.textSecondary)
                .lineSpacing(3.5)
                .fixedSize(horizontal: false, vertical: true)
        }
        .padding(18)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }
}
