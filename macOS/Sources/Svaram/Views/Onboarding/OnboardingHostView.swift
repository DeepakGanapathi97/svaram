// macOS/Sources/Svaram/Views/Onboarding/OnboardingHostView.swift
// Coordinates the sign-in, waiting list, and permissions steps for first-time launch.

import SwiftUI

public struct OnboardingHostView: View {
    @ObservedObject var appState: AppState
    @ObservedObject var authService: AuthService = .shared
    public var onFinished: () -> Void

    public init(appState: AppState, onFinished: @escaping () -> Void) {
        self.appState = appState
        self.onFinished = onFinished
    }

    public var body: some View {
        Group {
            switch authService.authStatus {
            case .signedOut, .signingIn:
                SignInView()
            case .pendingApproval:
                WaitingForApprovalView()
            case .signedIn:
                PermissionsStepView(appState: appState) {
                    onFinished()
                }
            }
        }
        .frame(minWidth: 800, minHeight: 560)
    }
}
