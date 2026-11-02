// macOS/Sources/Svaram/Views/Onboarding/PermissionsStepView.swift
// Step-by-step primer for Microphone, Accessibility, and hotkey setup (UI/UX §6.1).

import SwiftUI
import AppKit

public struct PermissionsStepView: View {
    @ObservedObject var appState: AppState
    public var onComplete: () -> Void

    public init(appState: AppState, onComplete: @escaping () -> Void) {
        self.appState = appState
        self.onComplete = onComplete
    }

    private var micGranted: Bool {
        appState.audioService.micPermissionGranted
    }

    private var accessibilityGranted: Bool {
        appState.accessibilityBridge.isAccessibilityTrusted
    }

    public var body: some View {
        VStack(spacing: 24) {
            VStack(spacing: 8) {
                Text("Setup Svaram")
                    .font(SvaramTheme.fontSerif(size: 28, weight: .bold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Text("Two system permissions allow Svaram to listen and insert text at your cursor.")
                    .font(SvaramTheme.fontSans(size: 13.5, weight: .regular))
                    .foregroundStyle(SvaramTheme.textMuted)
                    .multilineTextAlignment(.center)
            }
            .padding(.top, 24)

            VStack(spacing: 14) {
                // Microphone Card
                permissionRow(
                    icon: "mic.fill",
                    title: "Microphone Access",
                    description: "Records your speech only when you hold your dictation shortcut.",
                    isGranted: micGranted,
                    actionTitle: "Grant Microphone"
                ) {
                    Task {
                        _ = await appState.audioService.requestMicrophonePermission()
                    }
                }

                // Accessibility Card
                permissionRow(
                    icon: "keyboard.fill",
                    title: "Accessibility Permission",
                    description: "Enables typing formatted text directly into whatever application you have open.",
                    isGranted: accessibilityGranted,
                    actionTitle: "Open System Settings"
                ) {
                    if let url = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility") {
                        NSWorkspace.shared.open(url)
                    }
                }
            }
            .frame(maxWidth: 520)

            // Hotkey Selection
            VStack(alignment: .leading, spacing: 10) {
                Text("Dictation Shortcut")
                    .font(SvaramTheme.fontSans(size: 12.5, weight: .semibold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                HStack(spacing: 8) {
                    ForEach(HotkeyOption.allCases) { opt in
                        SvaramChip(
                            title: opt.displayName,
                            isSelected: appState.selectedHotkey == opt,
                            accessibilityHint: "Select \(opt.displayName)"
                        ) {
                            appState.selectedHotkey = opt
                        }
                    }
                }
            }
            .frame(maxWidth: 520, alignment: .leading)
            .padding(16)
            .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                    .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
            )

            Spacer()

            Button("Continue to Svaram") {
                onComplete()
            }
            .font(SvaramTheme.fontSans(size: 13.5, weight: .semibold))
            .padding(.horizontal, 28)
            .padding(.vertical, 10)
            .foregroundStyle(SvaramTheme.accentOnFill)
            .background(SvaramTheme.accentFill, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
            .buttonStyle(.plain)
            .padding(.bottom, 24)
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(SvaramTheme.canvasBg)
        .onAppear {
            appState.audioService.refreshPermissionStatus()
            appState.accessibilityBridge.refreshTrustStatus()
        }
    }

    private func permissionRow(
        icon: String,
        title: String,
        description: String,
        isGranted: Bool,
        actionTitle: String,
        action: @escaping () -> Void
    ) -> some View {
        HStack(spacing: 14) {
            Image(systemName: icon)
                .font(.system(size: 20))
                .foregroundStyle(isGranted ? SvaramTheme.statusSuccess : SvaramTheme.accentText)
                .frame(width: 36, height: 36)
                .background(isGranted ? SvaramTheme.statusSuccess.opacity(0.12) : SvaramTheme.accentSubtle, in: Circle())

            VStack(alignment: .leading, spacing: 3) {
                Text(title)
                    .font(SvaramTheme.fontSans(size: 13.5, weight: .semibold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Text(description)
                    .font(SvaramTheme.fontSans(size: 11.5, weight: .regular))
                    .foregroundStyle(SvaramTheme.textMuted)
            }

            Spacer()

            if isGranted {
                StatusBadge(
                    text: "Granted",
                    dotColor: SvaramTheme.statusSuccess
                )
            } else {
                Button(actionTitle) {
                    action()
                }
                .font(SvaramTheme.fontSans(size: 11.5, weight: .medium))
                .padding(.horizontal, 10)
                .padding(.vertical, 6)
                .foregroundStyle(SvaramTheme.accentOnFill)
                .background(SvaramTheme.accentFill, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                .buttonStyle(.plain)
            }
        }
        .padding(14)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }
}
