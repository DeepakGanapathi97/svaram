import SwiftUI
import SvaramModels
import SvaramAudio
import SvaramState
import SvaramDesign
import SvaramComponents

/// First-launch setup: microphone, pasting permission, shortcut, and a first dictation.
/// Opens on first launch and from the help button or Help menu afterwards.
public struct SetupTabView: View {
    @ObservedObject public var appState: AppState
    @ObservedObject public var audioService: AudioCaptureService

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
    }

    public var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: SvaramTokens.spaceXxl) {
                VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
                    SvaramBrandMark(size: 40)
                    Text("Set up Svaram")
                        .font(SvaramFonts.pageTitle)
                        .foregroundStyle(SvaramTokens.textPrimary)
                        .padding(.top, SvaramTokens.spaceSm)
                    Text("Speak in any app and Svaram types it for you, formatted for where you are. Four quick steps.")
                        .font(SvaramFonts.body)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .fixedSize(horizontal: false, vertical: true)
                }

                VStack(spacing: 0) {
                    let steps = appState.setupSteps
                    ForEach(Array(steps.enumerated()), id: \.element.id) { index, step in
                        stepRow(step, number: index + 1)
                        if index < steps.count - 1 {
                            Rectangle().fill(SvaramTokens.borderHairline).frame(height: 1)
                                .padding(.leading, 64)
                        }
                    }
                }
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                        .fill(SvaramTokens.bgSurface)
                )
                .overlay(
                    RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                        .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
                )

                HStack(spacing: SvaramTokens.spaceMd) {
                    Button {
                        appState.completeSetup()
                    } label: {
                        SvaramButtonLabel(appState.hasCompletedSetup ? "Back to Studio" : "Done", kind: .primary)
                    }
                    .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius), tone: .inverse))

                    if !appState.hasCompletedSetup {
                        Button {
                            appState.completeSetup()
                        } label: {
                            Text("Skip for now")
                                .font(SvaramFonts.control)
                                .foregroundStyle(SvaramTokens.textSecondary)
                        }
                        .buttonStyle(.svaram(.text))
                    }
                    Spacer()
                    Text("Reopen this anytime from the help button or the Help menu")
                        .font(SvaramFonts.caption)
                        .foregroundStyle(SvaramTokens.textMuted)
                }
            }
            .padding(.vertical, SvaramTokens.spaceXxxl)
            .padding(.horizontal, SvaramTokens.spaceXxl)
            .frame(maxWidth: 640, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .background(SvaramTokens.bgCanvas)
        .onAppear { appState.refreshAccessibilityTrustStatus() }
    }

    // MARK: - Step row

    private func stepRow(_ step: SetupStep, number: Int) -> some View {
        HStack(alignment: .center, spacing: SvaramTokens.spaceLg) {
            stepMarker(step, number: number)
            VStack(alignment: .leading, spacing: 2) {
                Text(step.title)
                    .font(SvaramFonts.bodyStrong)
                    .foregroundStyle(SvaramTokens.textPrimary)
                Text(step.detail)
                    .font(SvaramFonts.control)
                    .foregroundStyle(SvaramTokens.textSecondary)
                    .fixedSize(horizontal: false, vertical: true)
            }
            Spacer(minLength: SvaramTokens.spaceLg)
            stepAction(step)
        }
        .padding(.horizontal, SvaramTokens.spaceXl)
        .padding(.vertical, SvaramTokens.spaceLg)
    }

    private func stepMarker(_ step: SetupStep, number: Int) -> some View {
        ZStack {
            Circle()
                .fill(step.isComplete ? SvaramTokens.statusSuccessWash : SvaramTokens.bgRaised)
            if step.isComplete {
                SvaramIcon(.check, size: SvaramTokens.iconSizeSmall, lineWidth: 2)
                    .foregroundStyle(SvaramTokens.statusSuccessInk)
            } else {
                Text("\(number)")
                    .font(SvaramFonts.controlStrong.monospacedDigit())
                    .foregroundStyle(SvaramTokens.textSecondary)
            }
        }
        .frame(width: 28, height: 28)
        .accessibilityLabel(step.isComplete ? "Step \(number), done" : "Step \(number)")
    }

    @ViewBuilder
    private func stepAction(_ step: SetupStep) -> some View {
        switch step.id {
        case .microphone:
            if step.isComplete {
                doneLabel("Allowed")
            } else {
                Button {
                    Task { _ = await appState.requestMicrophonePermission() }
                } label: {
                    SvaramButtonLabel("Allow")
                }
                .buttonStyle(.svaram)
            }
        case .accessibility:
            if step.isComplete {
                doneLabel("Allowed")
            } else {
                Button {
                    appState.promptForAccessibilityPermission()
                } label: {
                    SvaramButtonLabel("Open Settings", icon: .external)
                }
                .buttonStyle(.svaram)
                .help("Turn on Svaram in Privacy & Security, then Accessibility")
            }
        case .shortcut:
            Menu {
                ForEach(HotkeyOption.allCases) { option in
                    Button(option.displayName) { appState.selectedHotkey = option }
                }
            } label: {
                HStack(spacing: 6) {
                    HotkeyChipLabel(appState.selectedHotkey, compact: true)
                        .font(SvaramFonts.control)
                    SvaramIcon(.chevronDown, size: 12)
                }
                .foregroundStyle(SvaramTokens.textPrimary)
                .padding(.horizontal, SvaramTokens.spaceMd)
                .frame(height: 32)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .fill(SvaramTokens.bgSurface)
                )
                .overlay(
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .strokeBorder(SvaramTokens.borderStrong, lineWidth: 1)
                )
            }
            .menuStyle(.button)
            .buttonStyle(.svaram)
            .menuIndicator(.hidden)
            .fixedSize()
        case .tryIt:
            if step.isComplete {
                doneLabel("Done")
            } else {
                Button {
                    appState.selectedTab = .studio
                    appState.toggleStudioDictation()
                } label: {
                    SvaramButtonLabel("Try in Studio", icon: .mic, kind: .capture)
                }
                .buttonStyle(.svaram)
                .disabled(audioService.isRecording)
            }
        }
    }

    private func doneLabel(_ text: String) -> some View {
        Text(text)
            .font(SvaramFonts.control)
            .foregroundStyle(SvaramTokens.statusSuccessInk)
    }
}
