import SwiftUI
import SvaramModels
import SvaramState
import SvaramDesign
import SvaramComponents

/// Chooses the hub theme: follow macOS, or always light or dark. The floating pill stays dark.
public struct AppearanceCardView: View {
    @ObservedObject public var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        HStack(alignment: .center, spacing: SvaramTokens.spaceLg) {
            VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                Text("Appearance")
                    .font(SvaramFonts.cardTitle)
                    .foregroundStyle(SvaramTokens.textPrimary)
                Text("The floating pill stays dark so it is visible over any app")
                    .font(SvaramFonts.control)
                    .foregroundStyle(SvaramTokens.textSecondary)
            }
            Spacer(minLength: SvaramTokens.spaceLg)
            Picker("Appearance", selection: $appState.appearance) {
                ForEach(AppearancePreference.allCases) { option in
                    Text(option.title).tag(option)
                }
            }
            .pickerStyle(.segmented)
            .labelsHidden()
            .fixedSize()
        }
        .svaramPreferencesCard()
    }
}
