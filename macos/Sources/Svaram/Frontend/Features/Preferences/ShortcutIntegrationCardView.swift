import SwiftUI
import SvaramModels
import SvaramAudio
import SvaramState
import SvaramDesign
import SvaramComponents

/// Configures global shortcut key, microphone & accessibility readiness badges, pill preview, and paste behavior toggles.
public struct ShortcutIntegrationCardView: View {
    @ObservedObject public var appState: AppState
    @ObservedObject public var audioService: AudioCaptureService

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
    }

    public var body: some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceMd) {
            HStack(alignment: .center, spacing: SvaramTokens.spaceSm) {
                VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                    Text("Shortcut")
                        .font(SvaramFonts.cardTitle)
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("Press shortcut once to speak, press again to paste")
                        .font(SvaramFonts.sans(12, weight: .regular))
                        .foregroundStyle(SvaramTokens.textSecondary)
                }

                Spacer()

                Menu {
                    ForEach(HotkeyOption.allCases) { hk in
                        Toggle(
                            hk.displayName,
                            isOn: Binding(
                                get: { appState.selectedHotkey == hk },
                                set: { _ in appState.selectedHotkey = hk }
                            )
                        )
                    }
                } label: {
                    HStack(spacing: SvaramTokens.spaceSm) {
                        SvaramIcon(.keyboard, size: 14)
                            .foregroundStyle(SvaramTokens.accentAmber)
                        HotkeyChipLabel(appState.selectedHotkey, compact: true)
                            .font(SvaramFonts.monoMetaStrong)
                            .foregroundStyle(SvaramTokens.bgSurface)
                        SvaramIcon(.chevronDown, size: 12)
                            .foregroundStyle(SvaramTokens.textOnObsidianMuted)
                    }
                    .padding(.horizontal, SvaramTokens.spaceMd)
                    .frame(height: 32)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                            .fill(SvaramTokens.textPrimary)
                    )
                }
                .menuStyle(.button)
                .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius), tone: .inverse))
                .menuIndicator(.hidden)
                .fixedSize()
            }

            SvaramWrapLayout(spacing: SvaramTokens.spaceSm, lineSpacing: SvaramTokens.spaceSm) {
                HStack(spacing: SvaramTokens.spaceXs) {
                    Circle()
                        .fill(audioService.micPermissionGranted ? SvaramTokens.statusSuccess : SvaramTokens.accentPrimary)
                        .frame(width: 6, height: 6)
                    Text(audioService.micPermissionGranted ? "Mic Ready" : "Mic Needed")
                        .font(SvaramFonts.captionStrong)
                        .foregroundStyle(audioService.micPermissionGranted ? SvaramTokens.statusSuccessInk : SvaramTokens.accentAmberInk)
                    if !audioService.micPermissionGranted {
                        Button("Grant") {
                            Task { _ = await appState.requestMicrophonePermission() }
                        }
                        .font(SvaramFonts.captionStrong)
                        .foregroundStyle(SvaramTokens.textPrimary)
                        .buttonStyle(.svaram(.text))
                    }
                }
                .padding(.horizontal, SvaramTokens.spaceSm)
                .frame(height: 28)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .fill(audioService.micPermissionGranted ? SvaramTokens.statusSuccessWash : SvaramTokens.accentAmberWash)
                )
                .fixedSize()

                HStack(spacing: SvaramTokens.spaceXs) {
                    Circle()
                        .fill(appState.isAccessibilityTrusted ? SvaramTokens.statusSuccess : SvaramTokens.accentPrimary)
                        .frame(width: 6, height: 6)
                    Text(appState.isAccessibilityTrusted ? "Paste Ready" : "Accessibility Needed")
                        .font(SvaramFonts.captionStrong)
                        .foregroundStyle(appState.isAccessibilityTrusted ? SvaramTokens.statusSuccessInk : SvaramTokens.accentAmberInk)
                    if !appState.isAccessibilityTrusted {
                        Button("Authorize") {
                            appState.promptForAccessibilityPermission()
                        }
                        .font(SvaramFonts.captionStrong)
                        .foregroundStyle(SvaramTokens.textPrimary)
                        .buttonStyle(.svaram(.text))
                    }
                }
                .padding(.horizontal, SvaramTokens.spaceSm)
                .frame(height: 28)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .fill(appState.isAccessibilityTrusted ? SvaramTokens.statusSuccessWash : SvaramTokens.accentAmberWash)
                )
                .fixedSize()

                Button {
                    appState.previewFloatingPill(duration: 5.0)
                } label: {
                    Text("Preview Pill")
                        .font(SvaramFonts.captionStrong)
                        .foregroundStyle(SvaramTokens.textPrimary)
                        .padding(.horizontal, SvaramTokens.spaceMd)
                        .frame(height: 28)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .fill(SvaramTokens.bgCanvas)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                        )
                }
                .buttonStyle(.svaram)
                .fixedSize()

                Menu {
                    Button("Check Permissions Again") {
                        appState.refreshAccessibilityTrustStatus()
                    }
                    Button("Reset Accessibility Permission") {
                        appState.resetAndReauthorizeAccessibility()
                    }
                    Divider()
                    Button("Open Accessibility Settings") {
                        appState.openAccessibilitySettings()
                    }
                } label: {
                    HStack(spacing: SvaramTokens.spaceXs) {
                        SvaramIcon(.shieldCheck, size: 12)
                        Text("Permissions")
                            .font(SvaramFonts.captionStrong)
                        SvaramIcon(.chevronDown, size: 12)
                    }
                    .foregroundStyle(SvaramTokens.accentAmberInk)
                    .padding(.horizontal, SvaramTokens.spaceSm)
                    .frame(height: 28)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                            .fill(SvaramTokens.accentAmberWash)
                    )
                }
                .menuStyle(.button)
                .buttonStyle(.svaram)
                .menuIndicator(.hidden)
                .fixedSize()
            }

            VStack(spacing: 0) {
                compactListToggle("Paste the result into the active app", isOn: $appState.autoPasteIntoActiveApp)
                Divider().overlay(SvaramTokens.borderSubtle.opacity(0.7)).padding(.horizontal, SvaramTokens.spaceMd)
                compactListToggle("Restore the clipboard after pasting", isOn: $appState.restoreClipboardAfterPaste)
                Divider().overlay(SvaramTokens.borderSubtle.opacity(0.7)).padding(.horizontal, SvaramTokens.spaceMd)
                compactListToggle("Show the dictation pill at the bottom of the screen", isOn: $appState.showFloatingPill)
            }
            .background(
                RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                    .fill(SvaramTokens.bgSurfaceSubtle)
            )
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                    .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
            )
        }
        .svaramPreferencesCard()
    }

    private func compactListToggle(_ title: String, isOn: Binding<Bool>) -> some View {
        // Label leads and every switch sits in one trailing column across rows.
        HStack(spacing: SvaramTokens.spaceLg) {
            Text(title)
                .font(SvaramFonts.control)
                .foregroundStyle(SvaramTokens.textPrimary)
            Spacer(minLength: SvaramTokens.spaceLg)
            Toggle(title, isOn: isOn)
                .labelsHidden()
                .toggleStyle(.switch)
                .controlSize(.small)
                .tint(SvaramTokens.accentPrimary)
        }
        .padding(.horizontal, SvaramTokens.spaceMd)
        .padding(.vertical, SvaramTokens.spaceSm)
        .frame(maxWidth: .infinity, alignment: .leading)
    }
}
