// macOS/Sources/Svaram/Views/Onboarding/SignInView.swift
// Welcome brand moment, Google OAuth, and native Email/Password sign-in (UI/UX §6.1).

import SwiftUI
import SvaramCore

public struct SignInView: View {
    @ObservedObject var authService: AuthService = .shared

    public init() {}

    public var body: some View {
        ScrollView {
            VStack(spacing: 20) {
                Spacer(minLength: 24)

                // Brand Waveform Mark & Title
                VStack(spacing: 12) {
                    WaveformMark()
                        .frame(height: 32)

                    Text("Svaram")
                        .font(SvaramTheme.fontSerif(size: 34, weight: .bold))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    Text("Speak. Svaram writes it, right where you're typing.")
                        .font(SvaramTheme.fontSans(size: 14, weight: .regular))
                        .foregroundStyle(SvaramTheme.textMuted)
                        .multilineTextAlignment(.center)
                        .frame(maxWidth: 360)
                }

                // Founding Tier Badge
                HStack(spacing: 8) {
                    Circle()
                        .fill(SvaramTheme.accentFill)
                        .frame(width: 6, height: 6)

                    Text("10 free minutes included on sign-up")
                        .font(SvaramTheme.fontSans(size: 12, weight: .medium))
                        .foregroundStyle(SvaramTheme.accentText)
                }
                .padding(.horizontal, 12)
                .padding(.vertical, 6)
                .background(SvaramTheme.accentSubtle, in: Capsule())
                .overlay(
                    Capsule()
                        .strokeBorder(SvaramTheme.accentBorder, lineWidth: 1)
                )

                // Sign-In Actions Container
                VStack(spacing: 14) {
                    // Google OAuth Button
                    Button(action: {
                        authService.signInWithGoogle()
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
                                .font(SvaramTheme.fontSans(size: 13.5, weight: .semibold))
                        }
                        .frame(maxWidth: 280)
                        .padding(.vertical, 10)
                        .foregroundStyle(SvaramTheme.accentOnFill)
                        .background(SvaramTheme.accentFill, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                    }
                    .buttonStyle(.plain)
                    .disabled(authService.isBusy)

                    // Divider
                    HStack {
                        Rectangle()
                            .fill(SvaramTheme.borderSubtle)
                            .frame(height: 1)
                        Text("or")
                            .font(SvaramTheme.fontSans(size: 11, weight: .regular))
                            .foregroundStyle(SvaramTheme.textMuted)
                        Rectangle()
                            .fill(SvaramTheme.borderSubtle)
                            .frame(height: 1)
                    }
                    .frame(maxWidth: 280)

                    // Email / Password Form
                    VStack(spacing: 10) {
                        TextField("Email address", text: $authService.emailInput)
                            .textFieldStyle(.plain)
                            .font(SvaramTheme.fontSans(size: 13, weight: .regular))
                            .padding(.horizontal, 12)
                            .padding(.vertical, 8)
                            .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: 6))
                            .overlay(
                                RoundedRectangle(cornerRadius: 6)
                                    .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
                            )
                            .frame(maxWidth: 280)

                        SecureField("Password", text: $authService.passwordInput)
                            .textFieldStyle(.plain)
                            .font(SvaramTheme.fontSans(size: 13, weight: .regular))
                            .padding(.horizontal, 12)
                            .padding(.vertical, 8)
                            .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: 6))
                            .overlay(
                                RoundedRectangle(cornerRadius: 6)
                                    .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
                            )
                            .frame(maxWidth: 280)

                        // Submit Button
                        Button(action: {
                            Task {
                                if authService.isSignUpMode {
                                    await authService.signUpWithPassword(email: authService.emailInput, password: authService.passwordInput)
                                } else {
                                    await authService.signInWithPassword(email: authService.emailInput, password: authService.passwordInput)
                                }
                            }
                        }) {
                            HStack {
                                if authService.isBusy {
                                    ProgressView().controlSize(.small)
                                }
                                Text(authService.isSignUpMode ? "Create Account" : "Sign In with Email")
                                    .font(SvaramTheme.fontSans(size: 13, weight: .medium))
                            }
                            .frame(maxWidth: 280)
                            .padding(.vertical, 9)
                            .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: 6))
                            .overlay(
                                RoundedRectangle(cornerRadius: 6)
                                    .strokeBorder(SvaramTheme.borderStrong, lineWidth: 1)
                            )
                        }
                        .buttonStyle(.plain)
                        .disabled(authService.isBusy || authService.emailInput.isEmpty || authService.passwordInput.isEmpty)

                        // Toggle Mode Button
                        Button(action: {
                            authService.isSignUpMode.toggle()
                        }) {
                            Text(authService.isSignUpMode ? "Already have an account? Sign In" : "Don't have an account? Sign Up")
                                .font(SvaramTheme.fontSans(size: 11.5, weight: .regular))
                                .foregroundStyle(SvaramTheme.accentText)
                        }
                        .buttonStyle(.plain)
                        .padding(.top, 4)
                    }

                    // Error Message
                    if let error = authService.errorMessage {
                        Text(error)
                            .font(SvaramTheme.fontSans(size: 12, weight: .regular))
                            .foregroundStyle(SvaramTheme.statusError)
                            .multilineTextAlignment(.center)
                            .frame(maxWidth: 300)
                            .padding(.top, 4)
                    }

                    // Browser Fallback Link
                    Button(action: {
                        authService.openWebConnect()
                    }) {
                        Text("Sign in via Web Browser")
                            .font(SvaramTheme.fontSans(size: 11.5, weight: .regular))
                            .foregroundStyle(SvaramTheme.textSubtle)
                            .underline()
                    }
                    .buttonStyle(.plain)
                    .padding(.top, 6)
                }

                Spacer(minLength: 24)

                Text("Svaram · Proprietary Voice Typing")
                    .font(SvaramTheme.fontSans(size: 11, weight: .regular))
                    .foregroundStyle(SvaramTheme.textSubtle)
                    .padding(.bottom, 12)
            }
            .frame(maxWidth: .infinity)
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(SvaramTheme.canvasBg)
    }
}
