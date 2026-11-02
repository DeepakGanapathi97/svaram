// macOS/Sources/Svaram/Views/Onboarding/WaitingForApprovalView.swift
// Waiting for access approval screen for founding cohort waitlist (UI/UX §6.1 / FND-14).

import SwiftUI
import SvaramCore

public struct WaitingForApprovalView: View {
    @ObservedObject var authService: AuthService = .shared

    public init() {}

    private var userEmail: String {
        if case .pendingApproval(let email) = authService.authStatus {
            return email
        }
        return authService.currentUser?.email ?? "your Google account"
    }

    public var body: some View {
        VStack(spacing: 24) {
            Spacer()

            Image(systemName: "clock.badge.checkmark")
                .font(.system(size: 44))
                .foregroundStyle(SvaramTheme.accentFill)

            VStack(spacing: 10) {
                Text("You're on the list")
                    .font(SvaramTheme.fontSerif(size: 30, weight: .bold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Text("We're admitting founding users in daily cohorts to guarantee real-time latency and reliability.")
                    .font(SvaramTheme.fontSans(size: 14, weight: .regular))
                    .foregroundStyle(SvaramTheme.textMuted)
                    .multilineTextAlignment(.center)
                    .frame(maxWidth: 420)
            }

            // User Info Card
            HStack(spacing: 12) {
                Image(systemName: "person.circle.fill")
                    .font(.system(size: 20))
                    .foregroundStyle(SvaramTheme.accentText)

                VStack(alignment: .leading, spacing: 2) {
                    Text("Authorized Account")
                        .font(SvaramTheme.fontSans(size: 11, weight: .medium))
                        .foregroundStyle(SvaramTheme.textSubtle)

                    Text(userEmail)
                        .font(SvaramTheme.fontMono(size: 12.5, weight: .medium))
                        .foregroundStyle(SvaramTheme.textPrimary)
                }

                Spacer()

                StatusBadge(
                    text: "Pending",
                    dotColor: SvaramTheme.statusWarning
                )
            }
            .padding(16)
            .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                    .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
            )
            .frame(maxWidth: 440)

            // Polling Notice
            HStack(spacing: 8) {
                ProgressView()
                    .controlSize(.small)

                Text("Checking status automatically every 30 seconds")
                    .font(SvaramTheme.fontSans(size: 12, weight: .regular))
                    .foregroundStyle(SvaramTheme.textSubtle)
            }

            HStack(spacing: 12) {
                Button("Check Now") {
                    Task {
                        await authService.fetchUserProfile()
                    }
                }
                .font(SvaramTheme.fontSans(size: 12.5, weight: .semibold))
                .padding(.horizontal, 16)
                .padding(.vertical, 8)
                .foregroundStyle(SvaramTheme.accentOnFill)
                .background(SvaramTheme.accentFill, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                .buttonStyle(.plain)

                Button("Sign Out") {
                    authService.signOut()
                }
                .font(SvaramTheme.fontSans(size: 12.5, weight: .regular))
                .padding(.horizontal, 16)
                .padding(.vertical, 8)
                .foregroundStyle(SvaramTheme.textMuted)
                .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                .buttonStyle(.plain)
            }
            .padding(.top, 8)

            Spacer()
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(SvaramTheme.canvasBg)
    }
}
