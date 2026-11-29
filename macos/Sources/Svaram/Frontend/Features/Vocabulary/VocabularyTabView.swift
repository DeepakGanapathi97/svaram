import SwiftUI
import SvaramState
import SvaramDesign
import SvaramComponents

/// Dictionaries & Vocabulary view with aligned add control bar and divided term list card.
public struct VocabularyTabView: View {
    @ObservedObject public var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: SvaramTokens.spaceXl) {
                HStack(alignment: .bottom) {
                    VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                        Text("Vocabulary")
                            .font(SvaramFonts.pageTitle)
                            .foregroundStyle(SvaramTokens.textPrimary)

                        Text("Add names, technical terms, project codenames, and domain vocabulary so Svaram spells them accurately.")
                            .font(SvaramFonts.body)
                            .foregroundStyle(SvaramTokens.textSecondary)
                    }

                    Spacer()

                    Text("\(appState.dictionaryTerms.count) saved terms")
                        .font(SvaramFonts.monoMetaStrong)
                        .foregroundStyle(SvaramTokens.textMuted)
                }

                // Add Term Bar (Nested radius: 16 outer - 8 padding = 8 inner controls)
                HStack(spacing: SvaramTokens.spaceMd) {
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .fill(SvaramTokens.accentAmberWash)
                        .frame(width: 32, height: 32)
                        .overlay(
                            SvaramIcon(.plus, size: 14)
                                .foregroundStyle(SvaramTokens.accentAmberInk)
                        )

                    TextField("Add term, name, or technical identifier", text: $appState.newDictionaryWord)
                        .textFieldStyle(.plain)
                        .font(SvaramFonts.body)
                        .foregroundStyle(SvaramTokens.textPrimary)
                        .onSubmit {
                            addDictionaryWord()
                        }

                    Button {
                        addDictionaryWord()
                    } label: {
                        Text("Add")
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
                .padding(SvaramTokens.spaceSm)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                        .fill(SvaramTokens.bgSurface)
                )
                .overlay(
                    RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                        .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                )

                // Terms List Card
                if appState.dictionaryTerms.isEmpty {
                    VStack(spacing: SvaramTokens.spaceSm) {
                        Text("No custom terms added")
                            .font(SvaramFonts.cardTitle)
                            .foregroundStyle(SvaramTokens.textPrimary)
                        Text("Add project codenames or technical identifiers above to improve speech recognition accuracy.")
                            .font(SvaramFonts.body)
                            .foregroundStyle(SvaramTokens.textSecondary)
                    }
                    .frame(maxWidth: .infinity)
                    .padding(SvaramTokens.spaceXxxl)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                            .fill(SvaramTokens.bgSurface)
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                            .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                    )
                } else {
                    VStack(alignment: .leading, spacing: 0) {
                        ForEach(Array(appState.dictionaryTerms.enumerated()), id: \.element) { idx, term in
                            HStack {
                                Text(term)
                                    .font(SvaramFonts.bodyStrong)
                                    .foregroundStyle(SvaramTokens.textPrimary)

                                Spacer()

                                Button {
                                    appState.removeDictionaryTerm(term)
                                } label: {
                                    SvaramIcon(.trash, size: 16)
                                        .foregroundStyle(SvaramTokens.textMuted)
                                        .frame(width: 32, height: 32)
                                        .contentShape(Rectangle())
                                }
                                .buttonStyle(.svaram(.text))
                                .help("Remove term")
                            }
                            .padding(.horizontal, SvaramTokens.spaceXl)
                            .padding(.vertical, SvaramTokens.spaceMd)

                            if idx < appState.dictionaryTerms.count - 1 {
                                Divider()
                                    .overlay(SvaramTokens.borderSubtle.opacity(0.75))
                                    .padding(.horizontal, SvaramTokens.spaceXl)
                            }
                        }
                    }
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
            .padding(SvaramTokens.spaceXxl)
            .frame(maxWidth: 860)
            .frame(maxWidth: .infinity)
        }
        .background(SvaramTokens.bgCanvas)
    }

    private func addDictionaryWord() {
        let raw = appState.newDictionaryWord
        if appState.addDictionaryTerm(raw)
            || AppState.isBlacklistedTerm(raw)
            || raw.localizedCaseInsensitiveContains("gemini 3.8 flash") {
            appState.newDictionaryWord = ""
        }
    }
}
