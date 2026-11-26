import SwiftUI

/// Output mode presets, prompt instruction editor, and macOS shortcut/TCC diagnostics cards.
public struct SettingsModeSectionView: View {
    @ObservedObject var appState: AppState
    @ObservedObject var accessibilityBridge: AccessibilityBridge
    @ObservedObject var audioService: AudioCaptureService

    public init(appState: AppState) {
        self.appState = appState
        self.accessibilityBridge = appState.accessibilityBridge
        self.audioService = appState.audioService
    }

    public var body: some View {
        VStack(alignment: .leading, spacing: 20) {
            outputStyleCard
            shortcutsAndDiagnosticsCard
        }
    }

    private var outputStyleCard: some View {
        let activePresets = ModeStylePreset.presets(for: appState.selectedMode)
        let currentPresetId = appState.selectedPresetId(for: appState.selectedMode)

        return VStack(alignment: .leading, spacing: 16) {
            VStack(alignment: .leading, spacing: 4) {
                Text("Default Output Style & Prompt Architecture")
                    .font(SvaramTheme.fontSans(size: 16, weight: .bold))
                    .foregroundStyle(SvaramTheme.textPrimary)
                Text("Choose how Svaram transforms spoken audio across modes. Customize formatting presets or edit Gemini system prompts.")
                    .font(SvaramTheme.fontSans(size: 12.5))
                    .foregroundStyle(SvaramTheme.textSecondary)
            }

            FlowLayout(horizontalSpacing: 8, verticalSpacing: 8) {
                ForEach(OutputMode.allCases) { mode in
                    let isSelected = (appState.selectedMode == mode)
                    Button {
                        withAnimation(.easeInOut(duration: 0.2)) {
                            appState.selectedMode = mode
                        }
                    } label: {
                        HStack(spacing: 6) {
                            Image(systemName: mode.iconName)
                                .font(.system(size: 12))
                            Text(mode.title)
                                .font(SvaramTheme.fontSans(size: 13, weight: isSelected ? .semibold : .medium))
                        }
                        .foregroundStyle(isSelected ? SvaramTheme.accentOnFill : SvaramTheme.textPrimary)
                        .padding(.horizontal, 14)
                        .padding(.vertical, 7)
                        .background(
                            Capsule().fill(isSelected ? SvaramTheme.accentPrimary : SvaramTheme.surfaceRaisedBg)
                        )
                        .overlay(
                            Capsule().strokeBorder(isSelected ? Color.clear : SvaramTheme.borderSubtle, lineWidth: 1)
                        )
                    }
                    .buttonStyle(.plain)
                }
            }

            if appState.selectedMode == .direct {
                DirectTranscriptCardView()
            } else if appState.selectedMode == .smartContextual {
                SmartContextualGuidelinesCardView()
            } else {
                HStack(spacing: 10) {
                    Button {
                        withAnimation(.easeInOut(duration: 0.2)) {
                            appState.isStylePresetsExpanded.toggle()
                        }
                    } label: {
                        HStack(spacing: 6) {
                            Image(systemName: "slider.horizontal.3")
                            Text("Style Presets (\(activePresets.count))")
                                .font(SvaramTheme.fontSans(size: 12.5, weight: .semibold))
                            Image(systemName: appState.isStylePresetsExpanded ? "chevron.up" : "chevron.down")
                                .font(.system(size: 10, weight: .bold))
                        }
                        .foregroundStyle(SvaramTheme.textPrimary)
                        .padding(.horizontal, 13)
                        .padding(.vertical, 7)
                        .background(SvaramTheme.surfaceRaisedBg, in: Capsule())
                        .overlay(Capsule().strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1))
                    }
                    .buttonStyle(.plain)

                    Button {
                        withAnimation(.easeInOut(duration: 0.2)) {
                            appState.isPromptEditorExpanded.toggle()
                        }
                    } label: {
                        HStack(spacing: 6) {
                            Image(systemName: "terminal")
                            Text("Customize Prompt")
                                .font(SvaramTheme.fontSans(size: 12.5, weight: .semibold))
                            Image(systemName: appState.isPromptEditorExpanded ? "chevron.up" : "chevron.down")
                                .font(.system(size: 10, weight: .bold))
                        }
                        .foregroundStyle(SvaramTheme.accentPrimary)
                        .padding(.horizontal, 13)
                        .padding(.vertical, 7)
                        .background(SvaramTheme.accentSubtle, in: Capsule())
                        .overlay(Capsule().strokeBorder(SvaramTheme.accentBorder, lineWidth: 1))
                    }
                    .buttonStyle(.plain)

                    Spacer()
                }

                if appState.isStylePresetsExpanded {
                    VStack(alignment: .leading, spacing: 8) {
                        HStack {
                            Text("\(appState.selectedMode.title) Style Options")
                                .font(SvaramTheme.fontSans(size: 12.5, weight: .semibold))
                                .foregroundStyle(SvaramTheme.textPrimary)
                            Spacer()
                            Text("Select a formatting style for '\(appState.selectedMode.title)'")
                                .font(SvaramTheme.fontSans(size: 11.5))
                                .foregroundStyle(SvaramTheme.textSecondary)
                        }
                        .padding(.top, 4)

                        ForEach(activePresets) { preset in
                            let isSelected = (currentPresetId == preset.id)
                            Button {
                                withAnimation(.easeInOut(duration: 0.2)) {
                                    appState.setPreset(preset.id, for: appState.selectedMode)
                                    appState.isStylePresetsExpanded = false
                                }
                            } label: {
                                HStack(alignment: .top, spacing: 12) {
                                    Image(systemName: isSelected ? "largecircle.fill.circle" : "circle")
                                        .font(.system(size: 15))
                                        .foregroundStyle(isSelected ? SvaramTheme.accentPrimary : SvaramTheme.textSecondary)
                                        .padding(.top, 2)

                                    VStack(alignment: .leading, spacing: 2) {
                                        HStack(spacing: 8) {
                                            Text(preset.title)
                                                .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                                                .foregroundStyle(SvaramTheme.textPrimary)
                                            Text(preset.badge)
                                                .font(SvaramTheme.fontSans(size: 10.5, weight: .semibold))
                                                .foregroundStyle(SvaramTheme.accentPrimary)
                                                .padding(.horizontal, 7)
                                                .padding(.vertical, 1.5)
                                                .background(SvaramTheme.accentSubtle, in: Capsule())
                                        }
                                        Text(preset.subtitle)
                                            .font(SvaramTheme.fontSans(size: 12))
                                            .foregroundStyle(SvaramTheme.textSecondary)
                                    }
                                    Spacer()

                                    if !isSelected {
                                        Text("Select")
                                            .font(SvaramTheme.fontSans(size: 11.5, weight: .semibold))
                                            .foregroundStyle(SvaramTheme.accentPrimary)
                                            .padding(.horizontal, 9)
                                            .padding(.vertical, 3.5)
                                            .background(SvaramTheme.accentSubtle, in: Capsule())
                                    }
                                }
                                .padding(10)
                                .background(
                                    RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
                                        .fill(isSelected ? SvaramTheme.accentSubtle : SvaramTheme.surfaceRaisedBg)
                                )
                            }
                            .buttonStyle(.plain)
                        }
                    }
                    .padding(.top, 2)
                }

                if appState.isPromptEditorExpanded {
                    VStack(alignment: .leading, spacing: 10) {
                        HStack {
                            Text("Customize Prompt Instructions (\(appState.selectedMode.title))")
                                .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                                .foregroundStyle(SvaramTheme.textPrimary)
                            Spacer()
                            Text("Controls Gemini system prompt for '\(appState.selectedMode.title)'")
                                .font(SvaramTheme.fontSans(size: 11.5))
                                .foregroundStyle(SvaramTheme.textMuted)
                        }

                        TextEditor(text: $appState.draftInstructionText)
                            .font(SvaramTheme.fontMono(size: 12))
                            .foregroundStyle(SvaramTheme.textPrimary)
                            .scrollContentBackground(.hidden)
                            .padding(10)
                            .frame(minHeight: 130)
                            .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                            .overlay(
                                RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
                                    .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
                            )

                        HStack(spacing: 10) {
                            Button {
                                appState.setInstruction(appState.draftInstructionText, for: appState.selectedMode)
                                appState.isPromptEditorExpanded = false
                            } label: {
                                Text("Save Format")
                                    .font(SvaramTheme.fontSans(size: 12.5, weight: .semibold))
                                    .foregroundStyle(SvaramTheme.accentOnFill)
                                    .padding(.horizontal, 14)
                                    .padding(.vertical, 7)
                                    .background(SvaramTheme.accentPrimary, in: Capsule())
                            }
                            .buttonStyle(.plain)

                            Button("Reset to Default") {
                                appState.resetInstruction(for: appState.selectedMode)
                            }
                            .font(SvaramTheme.fontSans(size: 12.5, weight: .medium))
                            .foregroundStyle(SvaramTheme.textSecondary)
                            .buttonStyle(.plain)

                            Spacer()

                            Button("Close") {
                                appState.isPromptEditorExpanded = false
                            }
                            .font(SvaramTheme.fontSans(size: 12.5))
                            .foregroundStyle(SvaramTheme.textMuted)
                            .buttonStyle(.plain)
                        }
                    }
                    .padding(.top, 4)
                }
            }
        }
        .padding(20)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    private var shortcutsAndDiagnosticsCard: some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Hands-Free Shortcut & macOS Integration")
                        .font(SvaramTheme.fontSans(size: 16, weight: .bold))
                        .foregroundStyle(SvaramTheme.textPrimary)
                    Text("Press hotkey once to speak hands-free, press again when done to format and paste")
                        .font(SvaramTheme.fontSans(size: 12.5))
                        .foregroundStyle(SvaramTheme.textSecondary)
                }
                Spacer()

                Button {
                    withAnimation(.easeInOut(duration: 0.2)) {
                        appState.isShortcutSettingsExpanded.toggle()
                    }
                } label: {
                    HStack(spacing: 5) {
                        Text(appState.isShortcutSettingsExpanded ? "Collapse" : "Diagnostics & Toggles")
                            .font(SvaramTheme.fontSans(size: 12, weight: .semibold))
                        Image(systemName: appState.isShortcutSettingsExpanded ? "chevron.up" : "chevron.down")
                            .font(.system(size: 10, weight: .bold))
                    }
                    .foregroundStyle(SvaramTheme.accentPrimary)
                    .padding(.horizontal, 12)
                    .padding(.vertical, 6)
                    .background(SvaramTheme.accentSubtle, in: Capsule())
                }
                .buttonStyle(.plain)
            }

            HStack(alignment: .center, spacing: 10) {
                FlowLayout(horizontalSpacing: 8, verticalSpacing: 8) {
                    ForEach(HotkeyOption.allCases) { option in
                        let isSelected = (appState.selectedHotkey == option)
                        Button {
                            appState.selectedHotkey = option
                        } label: {
                            HStack(spacing: 6) {
                                Image(systemName: "keyboard")
                                    .font(.system(size: 12))
                                Text(option.displayName)
                                    .font(SvaramTheme.fontSans(size: 13, weight: isSelected ? .semibold : .medium))
                            }
                            .foregroundStyle(isSelected ? SvaramTheme.accentOnFill : SvaramTheme.textPrimary)
                            .padding(.horizontal, 14)
                            .padding(.vertical, 7)
                            .background(
                                Capsule().fill(isSelected ? SvaramTheme.accentPrimary : SvaramTheme.surfaceRaisedBg)
                            )
                            .overlay(
                                Capsule().strokeBorder(isSelected ? Color.clear : SvaramTheme.borderSubtle, lineWidth: 1)
                            )
                        }
                        .buttonStyle(.plain)
                    }
                }

                Spacer(minLength: 8)

                Button {
                    appState.previewFloatingPill()
                } label: {
                    HStack(spacing: 5) {
                        Image(systemName: "rectangle.inset.filled")
                        Text("Preview Pill (5s)")
                            .font(SvaramTheme.fontSans(size: 12, weight: .semibold))
                    }
                    .foregroundStyle(SvaramTheme.textPrimary)
                    .padding(.horizontal, 12)
                    .padding(.vertical, 7)
                    .background(SvaramTheme.surfaceRaisedBg, in: Capsule())
                    .overlay(Capsule().strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1))
                }
                .buttonStyle(.plain)
            }

            if appState.isShortcutSettingsExpanded {
                Divider().overlay(SvaramTheme.borderSubtle)

                VStack(alignment: .leading, spacing: 10) {
                    Toggle("Auto-paste structured output into active window (⌘V)", isOn: $appState.autoPasteIntoActiveApp)
                    Toggle("Restore previous clipboard contents after auto-pasting", isOn: $appState.restoreClipboardAfterPaste)
                    Toggle("Show non-activating floating pill at bottom of screen", isOn: $appState.showFloatingPill)
                }
                .toggleStyle(.switch)
                .tint(SvaramTheme.accentPrimary)
                .font(SvaramTheme.fontSans(size: 13))
                .foregroundStyle(SvaramTheme.textPrimary)

                Divider().overlay(SvaramTheme.borderSubtle)

                VStack(alignment: .leading, spacing: 10) {
                    Text("macOS System Permissions & Diagnostics")
                        .font(SvaramTheme.fontSans(size: 13.5, weight: .bold))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    HStack(spacing: 12) {
                        permissionPill(
                            title: "Accessibility",
                            granted: accessibilityBridge.isAccessibilityTrusted
                        )
                        permissionPill(
                            title: "Post Events",
                            granted: accessibilityBridge.isPostEventTrusted
                        )
                        permissionPill(
                            title: "Microphone",
                            granted: audioService.micPermissionGranted
                        )
                        Spacer()

                        Button {
                            accessibilityBridge.refreshTrustStatus()
                            audioService.refreshPermissionStatus()
                        } label: {
                            Text("Refresh Status")
                                .font(SvaramTheme.fontSans(size: 11.5, weight: .semibold))
                        }
                        .buttonStyle(.bordered)
                        .controlSize(.small)
                    }

                    HStack(spacing: 8) {
                        Button("Reset & Re-Authorize TCC") {
                            accessibilityBridge.resetAndReauthorizeAccessibility()
                        }
                        .buttonStyle(.borderedProminent)
                        .tint(SvaramTheme.accentPrimary)
                        .controlSize(.small)

                        Button("Open System Settings ↗") {
                            accessibilityBridge.openAccessibilitySettings()
                        }
                        .buttonStyle(.bordered)
                        .controlSize(.small)

                        if !accessibilityBridge.lastPasteDiagnostic.isEmpty {
                            Text(accessibilityBridge.lastPasteDiagnostic)
                                .font(SvaramTheme.fontMono(size: 11))
                                .foregroundStyle(SvaramTheme.textMuted)
                                .lineLimit(1)
                        }
                    }

                    Text("Why toggle alone can fail after a rebuild: macOS System Settings sends code_requirement=<xpc_null> when toggling an existing row, keeping the old binary hash in TCC.db. Click 'Reset & Re-Authorize TCC' above once to bind to Svaram's stable designated requirement.")
                        .font(SvaramTheme.fontSans(size: 11.5))
                        .foregroundStyle(SvaramTheme.textMuted)
                }
            }
        }
        .padding(20)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
        .id("hands_free_shortcut_section")
    }

    private func permissionPill(title: String, granted: Bool) -> some View {
        HStack(spacing: 5) {
            Circle()
                .fill(granted ? SvaramTheme.statusSuccess : SvaramTheme.statusWarning)
                .frame(width: 7, height: 7)
            Text("\(title): \(granted ? "Granted" : "Needs Auth")")
                .font(SvaramTheme.fontSans(size: 11.5, weight: .medium))
                .foregroundStyle(SvaramTheme.textPrimary)
        }
        .padding(.horizontal, 10)
        .padding(.vertical, 5)
        .background(SvaramTheme.surfaceRaisedBg, in: Capsule())
    }
}
