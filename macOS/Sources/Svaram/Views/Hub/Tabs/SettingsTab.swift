import SwiftUI

/// SettingsTab provides preferences for hotkeys, output styles, automation, and privacy.
/// Adheres to Clean Code Rule 1 (< 400 lines) and supports e2e testing contracts.
public struct SettingsTab: View {
    @ObservedObject var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                Text("Settings")
                    .font(.system(size: 28, weight: .regular))
                    .foregroundStyle(SvaramTheme.textPrimary)

                // 1. Hotkey Section
                hotkeySection

                // 2. Smart Contextual Polishing & Output Style
                polishingAndStyleSection

                // 3. Automation & Privacy Toggles
                automationTogglesSection

                // 4. History Retention Section
                retentionSection

                // 5. Account Section
                accountSection
            }
            .padding(28)
        }
    }

    private var hotkeySection: some View {
        VStack(alignment: .leading, spacing: 14) {
            SectionHeader(
                title: "Global Dictation Shortcut",
                subtitle: "Press once to start speaking, speak naturally, then press again to finish"
            )

            FlowLayout(horizontalSpacing: 10, verticalSpacing: 10) {
                ForEach(HotkeyOption.allCases) { hk in
                    SvaramChip(
                        title: hk.displayName,
                        iconName: "keyboard",
                        isSelected: appState.selectedHotkey == hk,
                        accessibilityHint: "Sets global hotkey to \(hk.displayName)"
                    ) {
                        appState.selectedHotkey = hk
                    }
                }
            }
        }
        .padding(20)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    private var polishingAndStyleSection: some View {
        VStack(alignment: .leading, spacing: 16) {
            Toggle(isOn: $appState.isSmartContextualPolishingEnabled) {
                VStack(alignment: .leading, spacing: 2) {
                    HStack(spacing: 8) {
                        Text("Smart Contextual Polishing")
                            .font(.system(size: 14, weight: .semibold))
                            .foregroundStyle(SvaramTheme.textPrimary)

                        StatusBadge(text: "Recommended", dotColor: SvaramTheme.statusLive)
                    }

                    Text("Automatically detects active app (IDE, chat, email, browser) and applies the optimal output format.")
                        .font(.system(size: 12))
                        .foregroundStyle(SvaramTheme.textMuted)
                }
            }
            .toggleStyle(.switch)

            if appState.isSmartContextualPolishingEnabled {
                // Real-time app adaptation strip
                VStack(alignment: .leading, spacing: 8) {
                    HStack(spacing: 8) {
                        Image(systemName: "curlybraces")
                            .font(.system(size: 11))
                            .foregroundStyle(SvaramTheme.accentText)
                        Text("IDEs & Coding Tools: Formats into structured AI prompt (RTS) or clean question")
                            .font(.system(size: 11.5))
                            .foregroundStyle(SvaramTheme.textSecondary)
                    }
                    HStack(spacing: 8) {
                        Image(systemName: "message.fill")
                            .font(.system(size: 11))
                            .foregroundStyle(SvaramTheme.accentText)
                        Text("Slack & Teams: Conversational chat message with fillers removed")
                            .font(.system(size: 11.5))
                            .foregroundStyle(SvaramTheme.textSecondary)
                    }
                    HStack(spacing: 8) {
                        Image(systemName: "envelope.fill")
                            .font(.system(size: 11))
                            .foregroundStyle(SvaramTheme.accentText)
                        Text("Gmail & Outlook: Executive email with clear paragraphs and flow")
                            .font(.system(size: 11.5))
                            .foregroundStyle(SvaramTheme.textSecondary)
                    }
                }
                .padding(12)
                .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))

                // Notice matching e2e test specification
                HStack(spacing: 12) {
                    Image(systemName: "wand.and.stars")
                        .font(.system(size: 16))
                        .foregroundStyle(SvaramTheme.accentText)

                    VStack(alignment: .leading, spacing: 2) {
                        Text("Output styles are managed automatically by Smart Polishing")
                            .font(.system(size: 12.5, weight: .semibold))
                            .foregroundStyle(SvaramTheme.textPrimary)

                        Text("Turn off Smart Polishing to choose manual formatting styles or custom presets.")
                            .font(.system(size: 11.5))
                            .foregroundStyle(SvaramTheme.textMuted)
                    }

                    Spacer()

                    Button("Turn Off") {
                        appState.isSmartContextualPolishingEnabled = false
                    }
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundStyle(SvaramTheme.accentText)
                    .buttonStyle(.plain)
                }
                .padding(12)
                .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
            } else {
                VStack(alignment: .leading, spacing: 12) {
                    HStack(spacing: 8) {
                        Image(systemName: "slider.horizontal.3")
                            .font(.system(size: 13))
                            .foregroundStyle(SvaramTheme.accentText)
                        Text("Manual Output Style:")
                            .font(.system(size: 12.5, weight: .semibold))
                            .foregroundStyle(SvaramTheme.textSecondary)
                    }

                    Text("Svaram will consistently apply your chosen style everywhere, ignoring active app context:")
                        .font(.system(size: 11.5))
                        .foregroundStyle(SvaramTheme.textMuted)

                    FlowLayout(horizontalSpacing: 8, verticalSpacing: 8) {
                        ForEach(OutputMode.allCases) { mode in
                            SvaramChip(
                                title: mode.title,
                                iconName: mode.iconName,
                                isSelected: appState.selectedMode == mode,
                                accessibilityHint: mode.summary
                            ) {
                                appState.selectedMode = mode
                            }
                        }
                    }

                    // Mode description card
                    HStack(spacing: 10) {
                        Image(systemName: appState.selectedMode.iconName)
                            .font(.system(size: 14))
                            .foregroundStyle(SvaramTheme.accentText)

                        Text(appState.selectedMode.summary)
                            .font(.system(size: 11.5))
                            .foregroundStyle(SvaramTheme.textSecondary)
                    }
                    .padding(10)
                    .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                }
            }
        }
        .padding(20)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    private var automationTogglesSection: some View {
        VStack(alignment: .leading, spacing: 16) {
            SectionHeader(
                title: "Automation & Display",
                subtitle: "Configure pasting behavior and visual feedback"
            )

            Toggle(isOn: $appState.autoPasteIntoActiveApp) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Auto-Paste into Frontmost App")
                        .font(.system(size: 13.5, weight: .medium))
                    Text("Directly simulates insertion into the active text field upon speech completion.")
                        .font(.system(size: 12))
                        .foregroundStyle(SvaramTheme.textMuted)
                }
            }
            .toggleStyle(.switch)

            Divider().background(SvaramTheme.borderSubtle)

            Toggle(isOn: $appState.showFloatingPill) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Show Floating Status Pill")
                        .font(.system(size: 13.5, weight: .medium))
                    Text("Displays non-activating HUD at the bottom of the screen while speaking.")
                        .font(.system(size: 12))
                        .foregroundStyle(SvaramTheme.textMuted)
                }
            }
            .toggleStyle(.switch)

            Divider().background(SvaramTheme.borderSubtle)

            Toggle(isOn: $appState.showDailyStatistics) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Show Daily Speech Usage Card")
                        .font(.system(size: 13.5, weight: .medium))
                    Text("Displays total recorded audio time, words, and sessions in the sidebar footer.")
                        .font(.system(size: 12))
                        .foregroundStyle(SvaramTheme.textMuted)
                }
            }
            .toggleStyle(.switch)

            Divider().background(SvaramTheme.borderSubtle)

            Toggle(isOn: $appState.restoreClipboardAfterPaste) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Restore Clipboard After Insertion")
                        .font(.system(size: 13.5, weight: .medium))
                    Text("Restores your prior copied content immediately after pasting dictation.")
                        .font(.system(size: 12))
                        .foregroundStyle(SvaramTheme.textMuted)
                }
            }
            .toggleStyle(.switch)
        }
        .padding(20)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    private var retentionSection: some View {
        VStack(alignment: .leading, spacing: 14) {
            SectionHeader(
                title: "Local History Retention",
                subtitle: "Expired dictations are automatically purged from this device"
            )

            HStack(spacing: 10) {
                ForEach(HistoryRetentionOption.allCases) { opt in
                    SvaramChip(
                        title: opt.displayName,
                        isSelected: appState.historyRetention == opt,
                        accessibilityHint: "Retains local history for \(opt.displayName)"
                    ) {
                        appState.historyRetention = opt
                    }
                }
            }
        }
        .padding(20)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    private var accountSection: some View {
        VStack(alignment: .leading, spacing: 14) {
            SectionHeader(
                title: "Account & Authorization",
                subtitle: "Managed hosted account credentials and authentication"
            )

            AccountStatusCard()
        }
        .padding(20)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }
}

private struct AccountStatusCard: View {
    @ObservedObject var authService: AuthService = .shared

    var body: some View {
        HStack(spacing: 14) {
            Image(systemName: authService.isAuthenticated ? "person.crop.circle.badge.checkmark" : "person.crop.circle.badge.xmark")
                .font(.system(size: 24))
                .foregroundStyle(authService.isAuthenticated ? SvaramTheme.accentText : SvaramTheme.textMuted)

            VStack(alignment: .leading, spacing: 3) {
                if authService.isAuthenticated {
                    Text(authService.currentUser?.email ?? "Signed In")
                        .font(SvaramTheme.fontSans(size: 13.5, weight: .semibold))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    Text("Connected to Svaram hosted wallet")
                        .font(SvaramTheme.fontSans(size: 11.5, weight: .regular))
                        .foregroundStyle(SvaramTheme.textMuted)
                } else {
                    Text("Not signed in")
                        .font(SvaramTheme.fontSans(size: 13.5, weight: .semibold))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    Text("Sign in with Google to enable dictation and access your minutes.")
                        .font(SvaramTheme.fontSans(size: 11.5, weight: .regular))
                        .foregroundStyle(SvaramTheme.textMuted)
                }
            }

            Spacer()

            if authService.isAuthenticated {
                Button("Sign Out") {
                    authService.signOut()
                }
                .font(SvaramTheme.fontSans(size: 12, weight: .medium))
                .foregroundStyle(SvaramTheme.textMuted)
                .padding(.horizontal, 12)
                .padding(.vertical, 7)
                .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                .buttonStyle(.plain)
            } else {
                Button("Sign In with Google") {
                    authService.signIn()
                }
                .font(SvaramTheme.fontSans(size: 12.5, weight: .semibold))
                .foregroundStyle(SvaramTheme.accentOnFill)
                .padding(.horizontal, 14)
                .padding(.vertical, 8)
                .background(SvaramTheme.accentFill, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                .buttonStyle(.plain)
            }
        }
        .padding(14)
        .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
    }
}
