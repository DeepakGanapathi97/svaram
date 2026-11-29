import SwiftUI
import SvaramState
import SvaramDesign
import SvaramComponents

/// Guide view opened via the top-right Help button in Warm Stone Light cards.
public struct HowItWorksTabView: View {
    @ObservedObject public var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: SvaramTokens.spaceLg) {
                HStack(alignment: .bottom) {
                    VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                        Text("How Svaram Works")
                            .font(SvaramFonts.pageTitle)
                            .foregroundStyle(SvaramTokens.textPrimary)
                        Text("Turn spoken thoughts into structured prompts or clean writing anywhere on your Mac.")
                            .font(SvaramFonts.body)
                            .foregroundStyle(SvaramTokens.textSecondary)
                    }
                    Spacer()
                    Button {
                        appState.selectedTab = .studio
                    } label: {
                        Text("Back to Studio")
                            .font(SvaramFonts.controlStrong)
                            .foregroundStyle(SvaramTokens.bgSurface)
                            .padding(.horizontal, SvaramTokens.spaceLg)
                            .frame(height: 32)
                            .background(
                                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                    .fill(SvaramTokens.textPrimary)
                            )
                    }
                    .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius), tone: .inverse))
                }

                guideCard(
                    icon: .mic,
                    title: "1. Quick Start: Hands-Free Dictation Anywhere",
                    body: "Place your cursor in any editor, chat app, or email field. Press your shortcut key (\(appState.selectedHotkey.displayName)) once to speak hands-free while the pill at the bottom of the screen follows your voice. Press the shortcut again or click Done on the pill to format and auto-paste at your cursor.",
                    badge: "Hands-Free Hotkey"
                )

                guideCard(
                    icon: .compass,
                    title: "2. Smart Contextual Formatting",
                    body: "Svaram reads your active app, focused window title, document name, and cursor selection (automatically excluding password fields) to tailor clean questions, agent directives, debug briefs, code reviews, team messages, or stakeholder emails.",
                    badge: "Default Mode"
                )

                guideCard(
                    icon: .terminal,
                    title: "3. Output Modes and Styles",
                    body: "Pick any core mode in Studio or click its trailing chevron to choose a specialized register, such as Adaptive Spec, Direct Prompt, Explicit Persona, Deep Engineering Spec, Balanced Polish, or Executive.",
                    badge: "8 Modes"
                )

                guideCard(
                    icon: .bolt,
                    title: "4. One Step From Voice to Text",
                    body: "Transcription and contextual formatting execute together in one cloud pass, eliminating multi-step delays while keeping battery use near zero on your Mac.",
                    badge: "One Step"
                )

                guideCard(
                    icon: .history,
                    title: "5. Transcripts and Rewrites",
                    body: "Review previous dictations grouped by date in Transcripts, inspect original spoken speech alongside formatted output, toggle or copy text with one click, and rewrite into any other mode without recording again.",
                    badge: "Non-Destructive"
                )

                guideCard(
                    icon: .book,
                    title: "6. Vocabulary and Usage",
                    body: "Add names, product terms, and codenames to Vocabulary so Svaram spells them correctly. Today's usage and speaking pace appear in Preferences and the top bar.",
                    badge: "Transparent"
                )
            }
            .padding(SvaramTokens.spaceXxl)
            .frame(maxWidth: 920)
            .frame(maxWidth: .infinity)
        }
        .background(SvaramTokens.bgCanvas)
    }

    private func guideCard(icon: SvaramIconName, title: String, body: String, badge: String) -> some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
            HStack(spacing: SvaramTokens.spaceSm) {
                SvaramIcon(icon, size: 16)
                    .foregroundStyle(SvaramTokens.accentPrimary)

                Text(title)
                    .font(SvaramFonts.cardTitle)
                    .foregroundStyle(SvaramTokens.textPrimary)

                Spacer()

                Text(badge)
                    .font(SvaramFonts.monoMetaStrong)
                    .foregroundStyle(SvaramTokens.accentAmberInk)
                    .padding(.horizontal, SvaramTokens.spaceSm)
                    .padding(.vertical, SvaramTokens.spaceXs)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.microRadius, style: .continuous)
                            .fill(SvaramTokens.accentAmberWash)
                    )
            }

            Text(body)
                .font(SvaramFonts.body)
                .foregroundStyle(SvaramTokens.textSecondary)
                .lineSpacing(4)
                .fixedSize(horizontal: false, vertical: true)
        }
        .padding(SvaramTokens.spaceLg)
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
