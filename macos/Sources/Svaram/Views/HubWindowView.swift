import SwiftUI

/// Root Hub Window router: pairs HubSidebarView with modular detail tabs using UDS tokens.
/// Adapts natively to macOS Light and Dark appearance without forced colorScheme overrides.
public struct HubWindowView: View {
    @ObservedObject var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        HStack(spacing: 0) {
            HubSidebarView(appState: appState)

            Rectangle()
                .fill(SvaramTheme.borderSubtle)
                .frame(width: 1)

            ZStack {
                SvaramTheme.canvasBg
                detailContentView
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
        .background(SvaramTheme.canvasBg)
        .frame(minWidth: 980, minHeight: 660)
        .confirmationDialog(
            "Delete this prompt from history?",
            isPresented: Binding(
                get: { appState.pendingDeleteRecordId != nil },
                set: { if !$0 { appState.pendingDeleteRecordId = nil } }
            ),
            titleVisibility: .visible
        ) {
            Button("Delete", role: .destructive) {
                if let id = appState.pendingDeleteRecordId {
                    appState.deleteHistoryRecord(id)
                }
                appState.pendingDeleteRecordId = nil
            }
            Button("Cancel", role: .cancel) {
                appState.pendingDeleteRecordId = nil
            }
        } message: {
            Text("This action cannot be undone.")
        }
    }

    @ViewBuilder
    private var detailContentView: some View {
        switch appState.selectedTab {
        case .record:
            RecordTabView(appState: appState)
        case .history:
            HistoryTabView(appState: appState)
        case .dictionaries:
            DictionariesTabView(appState: appState)
        case .settings:
            SettingsTabView(appState: appState)
        case .howItWorks:
            HowItWorksTabView(appState: appState)
        }
    }
}
