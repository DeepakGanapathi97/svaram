import SwiftUI

/// Custom vocabulary & Indian English / Hinglish spelling anchor manager.
public struct DictionariesTabView: View {
    @ObservedObject var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 18) {
                Text("Dictionaries")
                    .font(SvaramTheme.fontDisplay(size: 28, weight: .bold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Text("Add names, Hinglish/Indian English terms, technical vocabulary, and project codenames so Svaram spells them accurately.")
                    .font(SvaramTheme.fontSans(size: 14))
                    .foregroundStyle(SvaramTheme.textSecondary)

                HStack(spacing: 10) {
                    TextField("Add a custom word, name, or technical term...", text: $appState.newDictionaryWord)
                        .textFieldStyle(.plain)
                        .font(SvaramTheme.fontSans(size: 14))
                        .foregroundStyle(SvaramTheme.textPrimary)
                        .padding(.horizontal, 14)
                        .padding(.vertical, 10)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTheme.controlRadius, style: .continuous)
                                .fill(SvaramTheme.surfaceBg)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: SvaramTheme.controlRadius, style: .continuous)
                                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
                        )
                        .onSubmit {
                            addDictionaryWord()
                        }

                    Button {
                        addDictionaryWord()
                    } label: {
                        Text("Add")
                            .font(SvaramTheme.fontSans(size: 13.5, weight: .semibold))
                            .foregroundStyle(SvaramTheme.accentOnFill)
                            .padding(.horizontal, 18)
                            .padding(.vertical, 10)
                            .background(
                                RoundedRectangle(cornerRadius: SvaramTheme.controlRadius, style: .continuous)
                                    .fill(SvaramTheme.accentPrimary)
                            )
                    }
                    .buttonStyle(.plain)
                    .disabled(appState.newDictionaryWord.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                }

                FlowLayout(horizontalSpacing: 10, verticalSpacing: 10) {
                    ForEach(appState.dictionaryTerms, id: \.self) { term in
                        HStack(spacing: 8) {
                            Text(term)
                                .font(SvaramTheme.fontSans(size: 13, weight: .medium))
                                .foregroundStyle(SvaramTheme.textPrimary)

                            Button {
                                appState.removeDictionaryTerm(term)
                            } label: {
                                Image(systemName: "xmark.circle.fill")
                                    .font(.system(size: 13))
                                    .foregroundStyle(SvaramTheme.textMuted)
                            }
                            .buttonStyle(.plain)
                        }
                        .padding(.horizontal, 12)
                        .padding(.vertical, 7)
                        .background(
                            Capsule().fill(SvaramTheme.surfaceBg)
                        )
                        .overlay(
                            Capsule().strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
                        )
                    }
                }
            }
            .padding(SvaramTheme.spaceXl)
        }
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
