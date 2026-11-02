// macOS/Sources/Svaram/Views/Hub/HubRootView.swift
// Root container for Svaram hub window: routes onboarding when unauthenticated, or main tabs (< 80 lines).

import SwiftUI

public struct HubRootView: View {
    @ObservedObject var appState: AppState
    @ObservedObject var authService: AuthService = .shared

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        Group {
            if !authService.isAuthenticated && !CommandLine.arguments.contains("--validate-ui") && !appState.isOnboardingDismissed {
                OnboardingHostView(appState: appState) {
                    appState.isOnboardingDismissed = true
                }
            } else {
                mainHubLayout
            }
        }
        .frame(minWidth: 880, minHeight: 600)
        .background(SvaramTheme.canvasBg)
        .onAppear {
            appState.audioService.refreshPermissionStatus()
            appState.accessibilityBridge.refreshTrustStatus()
        }
    }

    private var mainHubLayout: some View {
        HStack(spacing: 0) {
            HubSidebar(appState: appState)

            Rectangle()
                .fill(SvaramTheme.borderSubtle)
                .frame(width: 1)

            detailContent
                .frame(maxWidth: .infinity, maxHeight: .infinity)
                .background(SvaramTheme.canvasBg)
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
        case .wallet:
            WalletTab(appState: appState)
        case .settings:
            SettingsTab(appState: appState)
        case .howItWorks:
            HelpTab(appState: appState)
        }
    }
}
