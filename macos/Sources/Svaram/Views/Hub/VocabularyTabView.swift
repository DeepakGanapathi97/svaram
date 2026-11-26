import SwiftUI

/// Dictionaries & Vocabulary view preserving the Warm Stone Light pill add bar and clean divided list card.
public struct VocabularyTabView: View {
    @ObservedObject public var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 20) {
                HStack(alignment: .bottom) {
                    VStack(alignment: .leading, spacing: 4) {
                        Text("Dictionaries & Vocabulary")
                            .font(SvaramFonts.sans(22, weight: .bold))
                            .foregroundStyle(SvaramTokens.textPrimary)

                        Text("Add names, technical terms, project codenames, and domain vocabulary so Svaram always spells them accurately.")
                            .font(SvaramFonts.sans(12.5, weight: .regular))
                            .foregroundStyle(SvaramTokens.textSecondary)
                    }

                    Spacer()

                    Text("\(appState.dictionaryTerms.count) saved terms")
                        .font(SvaramFonts.mono(11.5, weight: .medium))
                        .foregroundStyle(SvaramTokens.textMuted)
                }

                // Pill Add Bar
                HStack(spacing: 12) {
                    Circle()
                        .fill(SvaramTokens.accentAmberWash)
                        .frame(width: 28, height: 28)
                        .overlay(
                            SvaramIcon(.plus, size: 13.5, lineWidth: 2.1)
                                .foregroundStyle(SvaramTokens.accentPrimary)
                        )

                    TextField("Add a custom word, name, or technical term...", text: $appState.newDictionaryWord)
                        .textFieldStyle(.plain)
                        .font(SvaramFonts.sans(13, weight: .regular))
                        .foregroundStyle(SvaramTokens.textPrimary)
                        .onSubmit {
                            addDictionaryWord()
                        }

                    Button {
                        addDictionaryWord()
                    } label: {
                        Text("Add")
                            .font(SvaramFonts.sans(12, weight: .semibold))
                            .foregroundStyle(SvaramTokens.bgSurface)
                            .padding(.horizontal, 18)
                            .padding(.vertical, 8)
                            .background(Capsule().fill(SvaramTokens.textPrimary))
                    }
                    .buttonStyle(.plain)
                }
                .padding(.horizontal, 12)
                .frame(height: 46)
                .background(Capsule().fill(SvaramTokens.bgSurface))
                .overlay(Capsule().strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1))

                // Terms List Card
                if appState.dictionaryTerms.isEmpty {
                    VStack(spacing: 8) {
                        Text("No custom terms added")
                            .font(SvaramFonts.sans(14, weight: .semibold))
                            .foregroundStyle(SvaramTokens.textPrimary)
                        Text("Add project codenames or technical identifiers above to improve speech recognition accuracy.")
                            .font(SvaramFonts.sans(12, weight: .regular))
                            .foregroundStyle(SvaramTokens.textSecondary)
                    }
                    .frame(maxWidth: .infinity)
                    .padding(36)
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
                                    .font(SvaramFonts.sans(13.5, weight: .semibold))
                                    .foregroundStyle(SvaramTokens.textPrimary)

                                Spacer()

                                Button {
                                    appState.removeDictionaryTerm(term)
                                } label: {
                                    SvaramIcon(.trash, size: 14, lineWidth: 1.85)
                                        .foregroundStyle(SvaramTokens.textMuted)
                                        .frame(width: 28, height: 28)
                                        .contentShape(Rectangle())
                                }
                                .buttonStyle(.plain)
                                .help("Remove term")
                            }
                            .padding(.horizontal, 20)
                            .padding(.vertical, 14)

                            if idx < appState.dictionaryTerms.count - 1 {
                                Divider()
                                    .overlay(SvaramTokens.borderSubtle.opacity(0.75))
                                    .padding(.horizontal, 20)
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
            .padding(24)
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
