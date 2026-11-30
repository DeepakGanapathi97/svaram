import SwiftUI
import SvaramModels
import SvaramState
import SvaramDesign

/// Root Hub window assembling Svaram's Top Command Bar and Warm Stone Light workspace tabs.
public struct HubWindowView: View {
    @ObservedObject public var appState: AppState
    /// The app window shows the bar as native toolbar items; snapshots draw it inline.
    private let showsTopBar: Bool

    public init(appState: AppState, showsTopBar: Bool = true) {
        self.appState = appState
        self.showsTopBar = showsTopBar
    }

    public var body: some View {
        VStack(spacing: 0) {
            if showsTopBar {
                TopCommandBarView(appState: appState)
            }

            Group {
                switch appState.selectedTab {
                case .studio:
                    StudioTabView(appState: appState)
                case .transcripts:
                    TranscriptsTabView(appState: appState)
                case .vocabulary:
                    VocabularyTabView(appState: appState)
                case .preferences:
                    PreferencesTabView(appState: appState)
                case .guide:
                    SetupTabView(appState: appState)
                }
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
        .background(SvaramTokens.bgCanvas)
        .onAppear {
            SvaramFonts.registerBundledFonts()
        }
        .alert("Delete Dictation?", isPresented: deleteConfirmationBinding) {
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

    private var deleteConfirmationBinding: Binding<Bool> {
        Binding(
            get: { appState.pendingDeleteRecordId != nil },
            set: { if !$0 { appState.pendingDeleteRecordId = nil } }
        )
    }
}
