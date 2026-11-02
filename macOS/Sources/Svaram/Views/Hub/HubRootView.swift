import SwiftUI

/// HubRootView is the modular root view for the Svaram hub window.
/// Assembles HubSidebar and the dedicated tabs adhering to Svaram tokens (< 100 lines).
public struct HubRootView: View {
    @ObservedObject var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        HStack(spacing: 0) {
            HubSidebar(appState: appState)

            Rectangle()
                .fill(SvaramTheme.borderSubtle)
                .frame(width: 1)

            detailContent
                .frame(maxWidth: .infinity, maxHeight: .infinity)
                .background(SvaramTheme.canvasBg)
        }
        .frame(minWidth: 880, minHeight: 600)
        .background(SvaramTheme.canvasBg)
        .onAppear {
            appState.audioService.refreshPermissionStatus()
            appState.accessibilityBridge.refreshTrustStatus()
        }
    }

    @ViewBuilder
    private var detailContent: some View {
        switch appState.selectedTab {
        case .record:
            RecordTab(appState: appState)
        case .history:
            HistoryTab(appState: appState)
        case .dictionaries:
            DictionaryTab(appState: appState)
        case .settings:
            SettingsTab(appState: appState)
        case .howItWorks:
            HelpTab(appState: appState)
        }
    }
}
