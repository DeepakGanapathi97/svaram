import SwiftUI
import SvaramModels
import SvaramAudio
import SvaramState
import SvaramDesign
import SvaramComponents

/// Primary Studio workspace combining the Acoustic Capture deck, Output Modes, Quick Format bar, and Latest Output inspector.
public struct StudioTabView: View {
    @ObservedObject public var appState: AppState
    @ObservedObject public var audioService: AudioCaptureService

    private let columns = [
        GridItem(.flexible(), spacing: SvaramTokens.spaceSm),
        GridItem(.flexible(), spacing: SvaramTokens.spaceSm)
    ]

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
    }

    public var body: some View {
        HStack(alignment: .top, spacing: SvaramTokens.spaceLg) {
            // Left Pane: Acoustic Capture + Output Modes + Quick Format Bar
            VStack(spacing: SvaramTokens.spaceLg) {
                acousticCaptureCard
                outputModesCard
                quickPasteTransformCard
            }
            .frame(width: 416)

            // Right Pane: Latest Output & Original Speech Inspector
            latestOutputInspectorCard
                .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
        .padding(SvaramTokens.spaceXl)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(SvaramTokens.bgCanvas)
    }

    // MARK: - 1. Acoustic Capture Card (Obsidian Hardware Deck)
    private var acousticCaptureCard: some View {
        let isLive = audioService.isRecording
        return VStack(spacing: SvaramTokens.spaceLg) {
            HStack {
                HStack(spacing: SvaramTokens.spaceSm) {
                    Circle()
                        .fill(isLive ? SvaramTokens.accentAmber : SvaramTokens.statusSuccessBright)
                        .frame(width: 6, height: 6)
                    Text(isLive ? "Recording" : "Ready")
                        .font(SvaramFonts.monoMetaStrong)
                        .foregroundStyle(SvaramTokens.textOnObsidianMuted)
                }

                Spacer()
            }

            // Center Acoustic Meter Bay
            VStack(spacing: SvaramTokens.spaceMd) {
                AcousticLiveBarsView(
                    levels: audioService.waveformLevels,
                    isActive: isLive,
                    barCount: 8,
                    barWidth: 5,
                    barSpacing: 7,
                    maxHeight: 36,
                    restingHeight: 6,
                    highlightIndex: 4
                )
                .padding(.horizontal, SvaramTokens.spaceXxl)
                .padding(.vertical, SvaramTokens.spaceMd)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                        .fill(SvaramTokens.bgObsidianBay)
                )
                .overlay(
                    RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                        .strokeBorder(isLive ? SvaramTokens.accentAmber.opacity(0.65) : SvaramTokens.borderObsidian, lineWidth: 1)
                )

                VStack(spacing: SvaramTokens.spaceXs) {
                    if isLive {
                        Text("Listening hands-free · Speak naturally")
                            .font(SvaramFonts.control)
                            .foregroundStyle(SvaramTokens.textOnObsidian)
                        Text("Press \(appState.selectedHotkey.pillBadge) again when finished to format & paste")
                            .font(SvaramFonts.monoMeta)
                            .foregroundStyle(SvaramTokens.textOnObsidianMuted)
                    } else {
                        Text("Standing by · Press \(appState.selectedHotkey.pillBadge) anywhere to talk")
                            .font(SvaramFonts.control)
                            .foregroundStyle(SvaramTokens.textOnObsidian)
                        Text("Audio meter activates when capture begins")
                            .font(SvaramFonts.monoMeta)
                            .foregroundStyle(SvaramTokens.textOnObsidianMuted)
                    }
                }
            }
            .padding(.vertical, SvaramTokens.spaceXs)

            // Capture Controls
            HStack(spacing: SvaramTokens.spaceSm) {
                Button {
                    if isLive {
                        appState.finishVoiceSession()
                    } else {
                        appState.toggleVoiceSessionFromUI()
                    }
                } label: {
                    HStack(spacing: SvaramTokens.spaceSm) {
                        SvaramIcon(isLive ? .check : .mic, size: 16)
                        Text(isLive ? "Done Speaking & Paste" : "Start Studio Capture")
                            .font(SvaramFonts.controlStrong)
                    }
                    .foregroundStyle(SvaramTokens.textOnAccent)
                    .frame(maxWidth: .infinity)
                    .frame(height: 40)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                            .fill(SvaramTokens.accentAmber)
                    )
                }
                .buttonStyle(.svaram(.rounded(SvaramTokens.controlRadius)))

                if isLive {
                    Button {
                        appState.cancelVoiceSession()
                    } label: {
                        HStack(spacing: SvaramTokens.spaceXs) {
                            SvaramIcon(.close, size: 14)
                            Text("Cancel")
                                .font(SvaramFonts.control)
                        }
                        .foregroundStyle(SvaramTokens.textOnObsidian)
                        .padding(.horizontal, SvaramTokens.spaceMd)
                        .frame(height: 40)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                                .fill(SvaramTokens.bgObsidianControl)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                                .strokeBorder(SvaramTokens.borderObsidianStrong, lineWidth: 1)
                        )
                    }
                    .buttonStyle(.svaram(.rounded(SvaramTokens.controlRadius), tone: .hud))
                }

                Text(formattedTimer(isLive ? audioService.recordingDuration : 0))
                    .font(SvaramFonts.monoBodyStrong)
                    .foregroundStyle(isLive ? SvaramTokens.accentAmberBright : SvaramTokens.textOnObsidianMuted)
                    .padding(.horizontal, SvaramTokens.spaceMd)
                    .frame(height: 40)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                            .fill(SvaramTokens.bgObsidianControl)
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                            .strokeBorder(SvaramTokens.borderObsidianStrong, lineWidth: 1)
                    )
            }
        }
        .padding(SvaramTokens.spaceLg)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgObsidian)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderObsidian, lineWidth: 1)
        )
    }

    // MARK: - 2. Output Modes Grid with Split Preset Popovers
    private var outputModesCard: some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceMd) {
            HStack {
                Text("Output Modes")
                    .font(SvaramFonts.cardTitle)
                    .foregroundStyle(SvaramTokens.textPrimary)
                Spacer()
            }

            LazyVGrid(columns: columns, spacing: SvaramTokens.spaceSm) {
                ForEach(OutputMode.allCases) { mode in
                    OutputModeMatrixTile(
                        mode: mode,
                        isSelected: appState.selectedMode == mode,
                        activePresetId: appState.selectedPresetId(for: mode),
                        activePopoverMode: $appState.activePresetPopoverMode,
                        onSelectMode: {
                            appState.selectedMode = mode
                        },
                        onSelectPreset: { presetId in
                            appState.selectedMode = mode
                            appState.setPreset(presetId, for: mode)
                        },
                        onCustomize: {
                            appState.selectedMode = mode
                            appState.editingMode = mode
                            appState.draftInstructionText = appState.instruction(for: mode)
                            appState.isPromptEditorExpanded = true
                            appState.selectedTab = .preferences
                        }
                    )
                }
            }
        }
        .padding(SvaramTokens.spaceLg)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    // MARK: - 3. Quick Paste & Format Input
    private var quickPasteTransformCard: some View {
        HStack(spacing: SvaramTokens.spaceSm) {
            TextField("Paste notes to format without speaking", text: $appState.quickComposeText)
                .textFieldStyle(.plain)
                .font(SvaramFonts.body)
                .foregroundStyle(SvaramTokens.textPrimary)
                .padding(.horizontal, SvaramTokens.spaceSm)
                .onSubmit {
                    appState.createCardFromQuickText()
                }

            Button {
                appState.createCardFromQuickText()
            } label: {
                HStack(spacing: SvaramTokens.spaceXs) {
                    if appState.isQuickTransforming {
                        ProgressView()
                            .controlSize(.small)
                            .scaleEffect(0.75)
                    }
                    Text(appState.isQuickTransforming ? "Formatting" : "Format")
                        .font(SvaramFonts.controlStrong)
                }
                .foregroundStyle(SvaramTokens.accentAmberInk)
                .padding(.horizontal, SvaramTokens.spaceMd)
                .frame(height: 32)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .fill(SvaramTokens.accentAmberWash)
                )
                .overlay(
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .strokeBorder(SvaramTokens.accentPrimary.opacity(0.35), lineWidth: 1)
                )
            }
            .buttonStyle(.svaram)
            .disabled(appState.isQuickTransforming)
        }
        .padding(SvaramTokens.spaceSm)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    // MARK: - 4. Latest Output & Original Speech Inspector
    private var latestOutputInspectorCard: some View {
        VStack(alignment: .leading, spacing: 0) {
            if let latest = appState.history.first {
                let isTransforming = appState.isTransformingRecord(latest.id)
                let isEnhancing = (appState.enhancingRecordId == latest.id)
                let isCopied = (appState.copiedRecordId == latest.id)

                // Top Header Bar
                HStack(spacing: SvaramTokens.spaceSm) {
                    Text("Latest Output")
                        .font(SvaramFonts.cardTitle)
                        .foregroundStyle(SvaramTokens.textPrimary)

                    Text(latest.formattedTimeAndDuration.replacingOccurrences(of: " | ", with: " · ") + (latest.wordCount > 0 ? " · \(latest.wordCount) words" : ""))
                        .font(SvaramFonts.monoMeta)
                        .foregroundStyle(SvaramTokens.textMuted)

                    if latest.wordsPerMinute > 0 {
                        Text("\(latest.wordsPerMinute) WPM")
                            .font(SvaramFonts.monoMetaStrong)
                            .foregroundStyle(SvaramTokens.statusSuccessInk)
                            .padding(.horizontal, SvaramTokens.spaceSm)
                            .padding(.vertical, SvaramTokens.spaceXs)
                            .background(
                                RoundedRectangle(cornerRadius: SvaramTokens.microRadius, style: .continuous)
                                    .fill(SvaramTokens.statusSuccessWash)
                            )
                    }

                    if !latest.targetAppName.isEmpty {
                        Text(latest.targetAppName)
                            .font(SvaramFonts.captionStrong)
                            .foregroundStyle(SvaramTokens.textSecondary)
                            .padding(.horizontal, SvaramTokens.spaceSm)
                            .padding(.vertical, SvaramTokens.spaceXs)
                            .background(
                                RoundedRectangle(cornerRadius: SvaramTokens.microRadius, style: .continuous)
                                    .fill(SvaramTokens.bgCanvas)
                            )
                    }

                    Spacer()

                    Button {
                        appState.copyRecord(latest)
                    } label: {
                        HStack(spacing: SvaramTokens.spaceXs) {
                            SvaramIcon(isCopied ? .check : .copy, size: 14)
                            Text(isCopied ? "Copied" : "Copy")
                                .font(SvaramFonts.control)
                        }
                        .foregroundStyle(isCopied ? SvaramTokens.statusSuccessInk : SvaramTokens.textPrimary)
                        .padding(.horizontal, SvaramTokens.spaceMd)
                        .frame(height: 32)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .fill(SvaramTokens.bgSurfaceSubtle)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                        )
                    }
                    .buttonStyle(.svaram)

                    Button {
                        appState.toggleEnhancePrompt(for: latest.id)
                    } label: {
                        HStack(spacing: SvaramTokens.spaceXs) {
                            SvaramIcon(isEnhancing ? .waveform : .micPlus, size: 14)
                                .foregroundStyle(isEnhancing ? SvaramTokens.accentAmberInk : SvaramTokens.accentAmber)
                            Text(isEnhancing ? "Finish Enhance" : "Enhance")
                                .font(SvaramFonts.controlStrong)
                        }
                        .foregroundStyle(isEnhancing ? SvaramTokens.accentAmberInk : SvaramTokens.bgSurface)
                        .padding(.horizontal, SvaramTokens.spaceMd)
                        .frame(height: 32)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .fill(isEnhancing ? SvaramTokens.accentAmberWash : SvaramTokens.textPrimary)
                        )
                    }
                    .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius), tone: isEnhancing ? .surface : .inverse))
                }
                .padding(.horizontal, SvaramTokens.spaceXl)
                .padding(.vertical, SvaramTokens.spaceMd)

                Divider()
                    .overlay(SvaramTokens.borderSubtle)

                ScrollView {
                    VStack(alignment: .leading, spacing: SvaramTokens.spaceXl) {
                        if isTransforming {
                            HStack(spacing: SvaramTokens.spaceSm) {
                                ProgressView()
                                    .controlSize(.small)
                                Text("Formatting speech")
                                    .font(SvaramFonts.bodyStrong)
                                    .foregroundStyle(SvaramTokens.textSecondary)
                            }
                            .padding(.vertical, SvaramTokens.spaceMd)
                        } else if isEnhancing {
                            HStack(spacing: SvaramTokens.spaceSm) {
                                Circle()
                                    .fill(SvaramTokens.accentAmber)
                                    .frame(width: 6, height: 6)
                                Text("Listening for follow-up instructions to refine this output")
                                    .font(SvaramFonts.bodyStrong)
                                    .foregroundStyle(SvaramTokens.accentAmberInk)
                            }
                            .padding(.vertical, SvaramTokens.spaceSm)
                        } else {
                            MarkdownTextView(text: latest.displayedText, bodySize: 13)
                        }

                        if !latest.originalTranscript.isEmpty && latest.originalTranscript != latest.displayedText {
                            Divider()
                                .overlay(SvaramTokens.borderSubtle)

                            VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
                                Text("Original speech")
                                    .font(SvaramFonts.monoMetaStrong)
                                    .foregroundStyle(SvaramTokens.textMuted)

                                Text("\"\(latest.originalTranscript)\"")
                                    .font(SvaramFonts.body)
                                    .foregroundStyle(SvaramTokens.textSecondary)
                                    .lineSpacing(4)
                                    .textSelection(.enabled)
                                    .padding(SvaramTokens.spaceLg)
                                    .frame(maxWidth: .infinity, alignment: .leading)
                                    .background(
                                        RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                                            .fill(SvaramTokens.bgSurfaceSubtle)
                                    )
                                    .overlay(
                                        RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                                            .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                                    )
                            }
                        }
                    }
                    .padding(SvaramTokens.spaceXl)
                }
            } else {
                VStack(spacing: SvaramTokens.spaceMd) {
                    Spacer()
                    SvaramBrandMark(size: 40)
                    Text("Ready for your first dictation")
                        .font(SvaramFonts.sectionTitle)
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("Press \(appState.selectedHotkey.pillBadge) anywhere on your Mac, or click Start Studio Capture on the left")
                        .font(SvaramFonts.body)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .multilineTextAlignment(.center)
                        .frame(maxWidth: 340)
                    Spacer()
                }
                .frame(maxWidth: .infinity, maxHeight: .infinity)
            }
        }
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    private func formattedTimer(_ seconds: TimeInterval) -> String {
        let total = max(0, Int(seconds.rounded(.down)))
        let mins = total / 60
        let secs = total % 60
        return String(format: "%02d:%02d", mins, secs)
    }
}
