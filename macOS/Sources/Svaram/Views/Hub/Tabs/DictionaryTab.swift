import SwiftUI

/// DictionaryTab manages user-defined vocabulary terms used during speech recognition.
/// Uses FlowLayout (BUG-05) and enforces UX-09 accessibility labels.
public struct DictionaryTab: View {
    @ObservedObject var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                // Header
                VStack(alignment: .leading, spacing: 4) {
                    Text("Vocabulary Dictionary")
                        .font(.system(size: 28, weight: .regular))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    Text("Teach Svaram uncommon proper nouns, product names, acronyms, and technical jargon.")
                        .font(.system(size: 13))
                        .foregroundStyle(SvaramTheme.textMuted)
                }

                // Add Term Box
                HStack(spacing: 10) {
                    TextField("Add specialized term (e.g., Supabase, Vercel, Svaram)...", text: $appState.newDictionaryWord)
                        .textFieldStyle(.plain)
                        .font(.system(size: 13))
                        .padding(10)
                        .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                        .overlay(
                            RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
                                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
                        )
                        .onSubmit {
                            addTerm()
                        }

                    Button {
                        addTerm()
                    } label: {
                        HStack(spacing: 5) {
                            Image(systemName: "plus")
                            Text("Add Term")
                        }
                        .font(.system(size: 13, weight: .semibold))
                        .foregroundStyle(SvaramTheme.accentOnFill)
                        .padding(.horizontal, 14)
                        .padding(.vertical, 10)
                        .background(SvaramTheme.accentFill, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                    }
                    .buttonStyle(.plain)
                    .disabled(appState.newDictionaryWord.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                }

                // Dictionary Terms using FlowLayout (BUG-05 resolution)
                VStack(alignment: .leading, spacing: 14) {
                    HStack {
                        Text("Active Dictionary Terms (\(appState.dictionaryTerms.count) / 200)")
                            .font(.system(size: 13, weight: .semibold))
                            .foregroundStyle(SvaramTheme.textSecondary)

                        Spacer()
                    }

                    if appState.dictionaryTerms.isEmpty {
                        Text("No dictionary terms added yet. Type a term above and press Add.")
                            .font(.system(size: 12.5))
                            .foregroundStyle(SvaramTheme.textMuted)
                            .padding(.vertical, 16)
                    } else {
                        FlowLayout(horizontalSpacing: 8, verticalSpacing: 8) {
                            ForEach(appState.dictionaryTerms, id: \.self) { term in
                                termChip(term)
                            }
                        }
                    }
                }
                .padding(20)
                .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
                .overlay(
                    RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                        .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
                )
            }
            .padding(28)
        }
    }

    private func termChip(_ term: String) -> some View {
        HStack(spacing: 6) {
            Text(term)
                .font(.system(size: 12.5, weight: .medium))
                .foregroundStyle(SvaramTheme.textPrimary)

            Button {
                removeTerm(term)
            } label: {
                Image(systemName: "xmark")
                    .font(.system(size: 9, weight: .bold))
                    .foregroundStyle(SvaramTheme.textMuted)
            }
            .buttonStyle(.plain)
            .accessibilityLabel(Text("Remove \(term) from dictionary"))
        }
        .padding(.horizontal, 10)
        .padding(.vertical, 6)
        .background(SvaramTheme.surfaceRaisedBg, in: Capsule())
        .overlay(
            Capsule().strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    private func addTerm() {
        let clean = appState.newDictionaryWord.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !clean.isEmpty else { return }
        appState.env.dictionary.addTerm(clean)
        appState.newDictionaryWord = ""
    }

    private func removeTerm(_ term: String) {
        appState.env.dictionary.removeTerm(term)
    }
}
