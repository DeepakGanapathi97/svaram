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
                    Text("Hold shortcut to speak and release to finish, or double-tap to lock")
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
                            .foregroundStyle(SvaramTokens.textOnSelected)
                        HotkeyChipLabel(appState.selectedHotkey, compact: true)
                            .font(SvaramFonts.monoMetaStrong)
                            .foregroundStyle(SvaramTokens.bgSurface)
                        SvaramIcon(.chevronDown, size: 12)
                            .foregroundStyle(SvaramTokens.hudTextMuted)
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
                        .fill(audioService.micPermissionGranted ? SvaramTokens.statusSuccess : SvaramTokens.accentStrong)
                        .frame(width: 6, height: 6)
                    Text(audioService.micPermissionGranted ? "Microphone ready" : "Microphone needed")
                        .font(SvaramFonts.captionStrong)
                        .foregroundStyle(audioService.micPermissionGranted ? SvaramTokens.statusSuccessInk : SvaramTokens.textPrimary)
                    if !audioService.micPermissionGranted {
                        Button("Allow") {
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
                        .fill(audioService.micPermissionGranted ? SvaramTokens.statusSuccessWash : SvaramTokens.bgInset)
                )
                .fixedSize()

                HStack(spacing: SvaramTokens.spaceXs) {
                    Circle()
                        .fill(appState.isAccessibilityTrusted ? SvaramTokens.statusSuccess : SvaramTokens.accentStrong)
                        .frame(width: 6, height: 6)
                    Text(appState.isAccessibilityTrusted ? "Pasting ready" : "Accessibility needed")
                        .font(SvaramFonts.captionStrong)
                        .foregroundStyle(appState.isAccessibilityTrusted ? SvaramTokens.statusSuccessInk : SvaramTokens.textPrimary)
                    if !appState.isAccessibilityTrusted {
                        Button("Allow") {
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
                        .fill(appState.isAccessibilityTrusted ? SvaramTokens.statusSuccessWash : SvaramTokens.bgInset)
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
                                .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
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
                    .foregroundStyle(SvaramTokens.textPrimary)
                    .padding(.horizontal, SvaramTokens.spaceSm)
                    .frame(height: 28)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                            .fill(SvaramTokens.bgInset)
                    )
                }
                .menuStyle(.button)
                .buttonStyle(.svaram)
                .menuIndicator(.hidden)
                .fixedSize()
            }

            VStack(spacing: 0) {
                compactListToggle("Paste the result into the active app", isOn: $appState.autoPasteIntoActiveApp)
                Rectangle().fill(SvaramTokens.borderHairline).frame(height: 1).padding(.horizontal, SvaramTokens.spaceMd)
                compactListToggle("Restore the clipboard after pasting", isOn: $appState.restoreClipboardAfterPaste)
                Rectangle().fill(SvaramTokens.borderHairline).frame(height: 1).padding(.horizontal, SvaramTokens.spaceMd)
                compactListToggle("Show the dictation pill at the bottom of the screen", isOn: $appState.showFloatingPill)
            }
            .background(
                RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                    .fill(SvaramTokens.bgInset)
            )
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                    .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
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
                .tint(SvaramTokens.accentStrong)
        }
        .padding(.horizontal, SvaramTokens.spaceMd)
        .padding(.vertical, SvaramTokens.spaceSm)
        .frame(maxWidth: .infinity, alignment: .leading)
    }
}
