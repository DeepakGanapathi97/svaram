import SwiftUI

/// HubWindowView is a transitional wrapper delegating to HubRootView.
/// Split into modular views in Views/Hub/* and Views/Components/* per MAC-03.
public struct HubWindowView: View {
    @ObservedObject var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        HubRootView(appState: appState)
    }
}
