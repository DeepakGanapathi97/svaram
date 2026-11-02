// macOS/Sources/Svaram/Views/Onboarding/SignInView.swift
// Welcome brand moment and native Google sign-in trigger (UI/UX §6.1).

import SwiftUI
import SvaramCore

public struct SignInView: View {
    @ObservedObject var authService: AuthService = .shared

    public init() {}

    public var body: some View {
        VStack(spacing: 28) {
            Spacer()

            // Brand Waveform Mark & Title
            VStack(spacing: 16) {
                WaveformMark()
                    .frame(height: 36)

                Text("Svaram")
                    .font(SvaramTheme.fontSerif(size: 38, weight: .bold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Text("Speak. Svaram writes it, right where you're typing.")
                    .font(SvaramTheme.fontSans(size: 15, weight: .regular))
                    .foregroundStyle(SvaramTheme.textMuted)
                    .multilineTextAlignment(.center)
                    .frame(maxWidth: 380)
            }

            // Founding Tier Badge
            HStack(spacing: 8) {
                Circle()
                    .fill(SvaramTheme.accentFill)
                    .frame(width: 6, height: 6)

                Text("10 free minutes included on sign-up")
                    .font(SvaramTheme.fontSans(size: 12.5, weight: .medium))
                    .foregroundStyle(SvaramTheme.accentText)
            }
            .padding(.horizontal, 14)
            .padding(.vertical, 7)
            .background(SvaramTheme.accentSubtle, in: Capsule())
            .overlay(
                Capsule()
                    .strokeBorder(SvaramTheme.accentBorder, lineWidth: 1)
            )

            // Primary Action: Continue with Google
            VStack(spacing: 12) {
                Button(action: {
                    authService.signIn()
                }) {
                    HStack(spacing: 10) {
                        if authService.isBusy {
                            ProgressView()
                                .controlSize(.small)
                        } else {
                            Image(systemName: "person.badge.key.fill")
                                .font(.system(size: 14, weight: .medium))
                        }

                        Text("Continue with Google")
                            .font(SvaramTheme.fontSans(size: 14, weight: .semibold))
                    }
                    .frame(maxWidth: 280)
                    .padding(.vertical, 12)
                    .foregroundStyle(SvaramTheme.accentOnFill)
                    .background(SvaramTheme.accentFill, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                }
                .buttonStyle(.plain)
                .disabled(authService.isBusy)

                if let error = authService.errorMessage {
                    Text(error)
                        .font(SvaramTheme.fontSans(size: 12, weight: .regular))
                        .foregroundStyle(SvaramTheme.statusError)
                        .multilineTextAlignment(.center)
                        .frame(maxWidth: 320)
                }

                Text("A browser window will open to authorize your account.")
                    .font(SvaramTheme.fontSans(size: 11.5, weight: .regular))
                    .foregroundStyle(SvaramTheme.textSubtle)
            }

            Spacer()

            Text("Svaram · Proprietary Voice Typing")
                .font(SvaramTheme.fontSans(size: 11, weight: .regular))
                .foregroundStyle(SvaramTheme.textSubtle)
                .padding(.bottom, 16)
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(SvaramTheme.canvasBg)
    }
}
