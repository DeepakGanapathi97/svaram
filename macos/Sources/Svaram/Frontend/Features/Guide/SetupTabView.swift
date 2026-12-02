import SwiftUI
import SvaramModels
import SvaramAudio
import SvaramState
import SvaramDesign
import SvaramComponents

/// First-launch setup: microphone, pasting permission, shortcut, Gemini API key, and a first dictation.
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
                    Text("Speak in any app and Svaram types it for you, formatted for where you are. Five quick steps.")
                        .font(SvaramFonts.body)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .fixedSize(horizontal: false, vertical: true)
                }

                VStack(spacing: 0) {
                    let steps = appState.setupSteps
                    let preEngineSteps = steps.filter { $0.id != .tryIt }
                    let tryItStep = steps.first(where: { $0.id == .tryIt })

                    ForEach(Array(preEngineSteps.enumerated()), id: \.element.id) { index, step in
                        stepRow(step, number: index + 1)
                        stepDivider
                    }

                    connectEngineRow(number: preEngineSteps.count + 1)

                    if let tryItStep {
                        stepDivider
                        stepRow(tryItStep, number: preEngineSteps.count + 2)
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
        .onAppear {
            appState.refreshAccessibilityTrustStatus()
            appState.refreshLocalEngineStatuses()
        }
    }

    private var stepDivider: some View {
        Rectangle().fill(SvaramTokens.borderHairline).frame(height: 1)
            .padding(.leading, 64)
    }

    // MARK: - Step rows

    private func stepRow(_ step: SetupStep, number: Int) -> some View {
        HStack(alignment: .center, spacing: SvaramTokens.spaceLg) {
            completionMarker(isComplete: step.isComplete, number: number)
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

    private func connectEngineRow(number: Int) -> some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceMd) {
            HStack(alignment: .center, spacing: SvaramTokens.spaceLg) {
                completionMarker(isComplete: appState.hasReadyEngine, number: number)
                VStack(alignment: .leading, spacing: 2) {
                    Text("Choose AI engine")
                        .font(SvaramFonts.bodyStrong)
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("Use built-in Apple features, open-source models, or Gemini for speech and formatting.")
                        .font(SvaramFonts.control)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .fixedSize(horizontal: false, vertical: true)
                }
                Spacer(minLength: SvaramTokens.spaceLg)
                Picker("AI engine", selection: $appState.transcriptionSource) {
                    ForEach(TranscriptionSource.allCases) { source in
                        Text(source.title).tag(source)
                    }
                }
                .pickerStyle(.segmented)
                .labelsHidden()
                .fixedSize()
            }

            switch appState.transcriptionSource {
            case .appleSpeech:
                VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                    HStack(spacing: SvaramTokens.spaceSm) {
                        Text(appState.appleSpeechStatus.statusText)
                            .font(SvaramFonts.control)
                            .foregroundStyle(appState.appleSpeechStatus.isReady ? SvaramTokens.statusSuccessInk : SvaramTokens.textSecondary)
                        Spacer()
                        if case .needsAssetDownload = appState.appleSpeechStatus {
                            Button {
                                appState.downloadSelectedAppleSpeechVoice()
                            } label: {
                                SvaramButtonLabel("Download voice")
                            }
                            .buttonStyle(.svaram)
                        }
                    }
                    if !appState.appleIntelligenceStatus.isReady {
                        Text("Turn on Apple Intelligence in System Settings for Smart and Rewrite formatting.")
                            .font(SvaramFonts.caption)
                            .foregroundStyle(SvaramTokens.textSecondary)
                    }
                }
                .padding(.leading, 44)

            case .localOpenSource:
                let starterEntry = appState.catalogModels.first(where: { $0.id == "canary-180m-flash" })
                    ?? appState.catalogModels.first(where: { $0.role == .asr })
                HStack(spacing: SvaramTokens.spaceSm) {
                    if let active = appState.activeLocalAsrEntry {
                        Text("Ready: \(active.name)")
                            .font(SvaramFonts.control)
                            .foregroundStyle(SvaramTokens.statusSuccessInk)
                    } else if let starterEntry {
                        Text("Download \(starterEntry.name) (\(starterEntry.formattedSize)) or open Preferences for all models.")
                            .font(SvaramFonts.control)
                            .foregroundStyle(SvaramTokens.textSecondary)
                            .fixedSize(horizontal: false, vertical: true)
                        Spacer()
                        if case .downloading(let fraction, _, _) = (appState.modelDownloadStates[starterEntry.id] ?? .idle) {
                            Text("\(Int((fraction * 100).rounded()))%")
                                .font(SvaramFonts.monoMetaStrong)
                                .foregroundStyle(SvaramTokens.textSecondary)
                            Button {
                                appState.cancelModelDownload(starterEntry.id)
                            } label: {
                                SvaramButtonLabel("Cancel")
                            }
                            .buttonStyle(.svaram)
                        } else {
                            Button {
                                appState.startModelDownload(starterEntry)
                            } label: {
                                SvaramButtonLabel("Download")
                            }
                            .buttonStyle(.svaram)
                        }
                    }
                    Button {
                        appState.selectedTab = .preferences
                    } label: {
                        SvaramButtonLabel("Open Preferences")
                    }
                    .buttonStyle(.svaram(.text))
                }
                .padding(.leading, 44)

            case .geminiCloud:
                if appState.isApiKeySaved {
                    HStack(spacing: SvaramTokens.spaceSm) {
                        Text(appState.maskedApiKey.isEmpty ? "Connected" : "Connected (\(appState.maskedApiKey))")
                            .font(SvaramFonts.monoMetaStrong)
                            .foregroundStyle(SvaramTokens.statusSuccessInk)
                        Spacer()
                        Button {
                            appState.replaceApiKey()
                        } label: {
                            SvaramButtonLabel("Replace")
                        }
                        .buttonStyle(.svaram)
                    }
                    .padding(.leading, 44)
                } else {
                    VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
                        GeminiKeyInputRow(appState: appState)
                        HStack(spacing: SvaramTokens.spaceSm) {
                            GeminiKeyStatusBanner(state: appState.apiKeyVerificationState)
                            Spacer()
                            Link(destination: AppState.geminiApiKeyPortalURL) {
                                HStack(spacing: SvaramTokens.spaceXs) {
                                    Text("Get free key")
                                        .font(SvaramFonts.captionStrong)
                                    SvaramIcon(.external, size: 11)
                                }
                                .foregroundStyle(SvaramTokens.accentInk)
                            }
                            .buttonStyle(.svaram(.text))
                        }
                    }
                    .padding(.leading, 44)
                }
            }
        }
        .padding(.horizontal, SvaramTokens.spaceXl)
        .padding(.vertical, SvaramTokens.spaceLg)
    }

    private func completionMarker(isComplete: Bool, number: Int) -> some View {
        ZStack {
            Circle()
                .fill(isComplete ? SvaramTokens.statusSuccessWash : SvaramTokens.bgRaised)
            if isComplete {
                SvaramIcon(.check, size: SvaramTokens.iconSizeSmall, lineWidth: 2)
                    .foregroundStyle(SvaramTokens.statusSuccessInk)
            } else {
                Text("\(number)")
                    .font(SvaramFonts.controlStrong.monospacedDigit())
                    .foregroundStyle(SvaramTokens.textSecondary)
            }
        }
        .frame(width: 28, height: 28)
        .accessibilityLabel(isComplete ? "Step \(number), done" : "Step \(number)")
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
