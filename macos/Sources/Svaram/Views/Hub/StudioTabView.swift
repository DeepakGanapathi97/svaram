import SwiftUI

/// Primary Studio workspace combining the Acoustic Capture deck, Output Mode Matrix with split popovers, and Latest Output inspector.
public struct StudioTabView: View {
    @ObservedObject public var appState: AppState
    @ObservedObject public var audioService: AudioCaptureService

    private let columns = [
        GridItem(.flexible(), spacing: 8),
        GridItem(.flexible(), spacing: 8)
    ]

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
    }

    public var body: some View {
        HStack(alignment: .top, spacing: 18) {
            // Left Pane: Acoustic Capture + Output Mode Matrix + Quick Transform Bar
            VStack(spacing: 14) {
                acousticCaptureCard
                outputModeMatrixCard
                quickPasteTransformCard
            }
            .frame(width: 416)

            // Right Pane: Latest Output & Original Spoken Words Inspector
            latestOutputInspectorCard
                .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
        .padding(20)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(SvaramTokens.bgCanvas)
    }

    // MARK: - 1. Acoustic Capture Card (Calm Idle Standby vs Live Reactive Capture)
    private var acousticCaptureCard: some View {
        let isLive = audioService.isRecording
        return VStack(spacing: 16) {
            HStack {
                HStack(spacing: 7) {
                    Circle()
                        .fill(isLive ? SvaramTokens.accentAmber : SvaramTokens.statusSuccess)
                        .frame(width: 7, height: 7)
                    Text(isLive ? "ACOUSTIC CAPTURE · LIVE" : "ACOUSTIC CAPTURE · IDLE")
                        .font(SvaramFonts.mono(10.5, weight: .semibold))
                        .tracking(0.6)
                        .foregroundStyle(SvaramTokens.textOnObsidianMuted)
                }

                Spacer()

                Text("GEMINI 3.5 FLASH-LITE")
                    .font(SvaramFonts.mono(10.5, weight: .medium))
                    .foregroundStyle(SvaramTokens.textOnObsidianMuted)
            }

            // Center Acoustic Meter Bay
            VStack(spacing: 10) {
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
                .padding(.horizontal, 22)
                .padding(.vertical, 13)
                .background(
                    RoundedRectangle(cornerRadius: 14, style: .continuous)
                        .fill(SvaramTokens.bgObsidianBay)
                )
                .overlay(
                    RoundedRectangle(cornerRadius: 14, style: .continuous)
                        .strokeBorder(isLive ? SvaramTokens.accentAmber.opacity(0.65) : SvaramTokens.borderObsidian, lineWidth: 1)
                )

                VStack(spacing: 2) {
                    if isLive {
                        Text("Listening hands-free · Speak naturally")
                            .font(SvaramFonts.sans(12, weight: .medium))
                            .foregroundStyle(SvaramTokens.textOnObsidian)
                        Text("Press \(appState.selectedHotkey.pillBadge) again when finished to format & paste")
                            .font(SvaramFonts.mono(10.5, weight: .regular))
                            .foregroundStyle(SvaramTokens.textOnObsidianMuted)
                    } else {
                        Text("Standing by · Press \(appState.selectedHotkey.pillBadge) anywhere to talk")
                            .font(SvaramFonts.sans(12, weight: .medium))
                            .foregroundStyle(SvaramTokens.textOnObsidian)
                        Text("Audio meter activates when capture begins")
                            .font(SvaramFonts.mono(10.5, weight: .regular))
                            .foregroundStyle(SvaramTokens.textMuted)
                    }
                }
            }
            .padding(.vertical, 4)

            // Capture Controls
            HStack(spacing: 8) {
                Button {
                    if isLive {
                        appState.finishVoiceSession()
                    } else {
                        appState.toggleVoiceSessionFromUI()
                    }
                } label: {
                    HStack(spacing: 7) {
                        SvaramIcon(isLive ? .check : .mic, size: 14, lineWidth: 2.0)
                        Text(isLive ? "Done Speaking & Paste" : "Start Studio Capture")
                            .font(SvaramFonts.sans(12.5, weight: .semibold))
                    }
                    .foregroundStyle(SvaramTokens.textOnAccent)
                    .frame(maxWidth: .infinity)
                    .frame(height: 38)
                    .background(
                        RoundedRectangle(cornerRadius: 11, style: .continuous)
                            .fill(SvaramTokens.accentAmber)
                    )
                }
                .buttonStyle(.plain)

                if isLive {
                    Button {
                        appState.cancelVoiceSession()
                    } label: {
                        HStack(spacing: 4) {
                            SvaramIcon(.close, size: 13, lineWidth: 2.0)
                            Text("Cancel")
                                .font(SvaramFonts.sans(12, weight: .medium))
                        }
                        .foregroundStyle(SvaramTokens.textOnObsidian)
                        .padding(.horizontal, 12)
                        .frame(height: 38)
                        .background(
                            RoundedRectangle(cornerRadius: 11, style: .continuous)
                                .fill(SvaramTokens.bgObsidianControl)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: 11, style: .continuous)
                                .strokeBorder(SvaramTokens.borderObsidianStrong, lineWidth: 1)
                        )
                    }
                    .buttonStyle(.plain)
                }

                Text(formattedTimer(isLive ? audioService.recordingDuration : 0))
                    .font(SvaramFonts.mono(12, weight: .medium))
                    .foregroundStyle(isLive ? SvaramTokens.accentAmberBright : SvaramTokens.textOnObsidianMuted)
                    .padding(.horizontal, 11)
                    .frame(height: 38)
                    .background(
                        RoundedRectangle(cornerRadius: 11, style: .continuous)
                            .fill(SvaramTokens.bgObsidianControl)
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: 11, style: .continuous)
                            .strokeBorder(SvaramTokens.borderObsidianStrong, lineWidth: 1)
                    )
            }
        }
        .padding(18)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgObsidian)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderObsidian, lineWidth: 1)
        )
    }

    // MARK: - 2. Clean 2x4 Output Mode Matrix with Split Dropdown Trigger
    private var outputModeMatrixCard: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack {
                Text("Output Mode Matrix")
                    .font(SvaramFonts.sans(12.5, weight: .semibold))
                    .foregroundStyle(SvaramTokens.textPrimary)
                Spacer()
                Text("Select style · ▾ for presets")
                    .font(SvaramFonts.sans(11, weight: .regular))
                    .foregroundStyle(SvaramTokens.textMuted)
            }

            LazyVGrid(columns: columns, spacing: 8) {
                ForEach(OutputMode.allCases) { mode in
                    OutputModeMatrixTile(
                        mode: mode,
                        isSelected: appState.selectedMode == mode,
                        appState: appState,
                        onSelectMode: {
                            appState.selectedMode = mode
                        },
                        onNavigateToPreferences: {
                            appState.selectedTab = .settings
                        }
                    )
                }
            }
        }
        .padding(16)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    // MARK: - 3. Quick Paste & Structure Input
    private var quickPasteTransformCard: some View {
        HStack(spacing: 8) {
            TextField("Paste rough notes to format without speaking...", text: $appState.quickComposeText)
                .textFieldStyle(.plain)
                .font(SvaramFonts.sans(12.5, weight: .regular))
                .foregroundStyle(SvaramTokens.textPrimary)
                .padding(.horizontal, 8)
                .onSubmit {
                    appState.createCardFromQuickText()
                }

            Button {
                appState.createCardFromQuickText()
            } label: {
                HStack(spacing: 5) {
                    if appState.isQuickTransforming {
                        ProgressView()
                            .controlSize(.small)
                            .scaleEffect(0.75)
                    }
                    Text(appState.isQuickTransforming ? "Formatting" : "Format")
                        .font(SvaramFonts.sans(12, weight: .semibold))
                }
                .foregroundStyle(SvaramTokens.accentAmberInk)
                .padding(.horizontal, 13)
                .padding(.vertical, 7)
                .background(
                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                        .fill(SvaramTokens.accentAmberWash)
                )
            }
            .buttonStyle(.plain)
            .disabled(appState.isQuickTransforming)
        }
        .padding(10)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    // MARK: - 4. Latest Output & Raw Transcript Inspector
    private var latestOutputInspectorCard: some View {
        VStack(alignment: .leading, spacing: 0) {
            if let latest = appState.history.first {
                let isTransforming = appState.isTransformingRecord(latest.id)
                let isEnhancing = (appState.enhancingRecordId == latest.id)
                let isCopied = (appState.copiedRecordId == latest.id)

                // Top Header Bar
                HStack(spacing: 10) {
                    Text("Latest Output")
                        .font(SvaramFonts.sans(12.5, weight: .semibold))
                        .foregroundStyle(SvaramTokens.textPrimary)

                    Text(latest.formattedTimeAndDuration.replacingOccurrences(of: " | ", with: " · ") + (latest.wordCount > 0 ? " · \(latest.wordCount)w" : ""))
                        .font(SvaramFonts.mono(11, weight: .regular))
                        .foregroundStyle(SvaramTokens.textMuted)

                    if latest.wordsPerMinute > 0 {
                        Text("\(latest.wordsPerMinute) WPM")
                            .font(SvaramFonts.mono(11, weight: .semibold))
                            .foregroundStyle(SvaramTokens.statusSuccess)
                            .padding(.horizontal, 8)
                            .padding(.vertical, 2.5)
                            .background(SvaramTokens.statusSuccessWash, in: Capsule())
                    }

                    if !latest.targetAppName.isEmpty {
                        Text(latest.targetAppName)
                            .font(SvaramFonts.sans(11, weight: .medium))
                            .foregroundStyle(SvaramTokens.textSecondary)
                            .padding(.horizontal, 7)
                            .padding(.vertical, 2.5)
                            .background(
                                RoundedRectangle(cornerRadius: 6, style: .continuous)
                                    .fill(SvaramTokens.bgCanvas)
                            )
                    }

                    Spacer()

                    Button {
                        appState.copyRecord(latest)
                    } label: {
                        HStack(spacing: 5) {
                            SvaramIcon(isCopied ? .check : .copy, size: 12.5, lineWidth: 1.9)
                            Text(isCopied ? "Copied" : "Copy")
                                .font(SvaramFonts.sans(11.5, weight: .medium))
                        }
                        .foregroundStyle(isCopied ? SvaramTokens.statusSuccess : SvaramTokens.textPrimary)
                        .padding(.horizontal, 10)
                        .padding(.vertical, 5.5)
                        .background(
                            RoundedRectangle(cornerRadius: 8, style: .continuous)
                                .fill(SvaramTokens.bgSurface)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: 8, style: .continuous)
                                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                        )
                    }
                    .buttonStyle(.plain)

                    Button {
                        appState.toggleEnhancePrompt(for: latest.id)
                    } label: {
                        HStack(spacing: 5) {
                            SvaramIcon(isEnhancing ? .waveform : .micPlus, size: 12.5, lineWidth: 1.9)
                                .foregroundStyle(isEnhancing ? SvaramTokens.accentAmberInk : SvaramTokens.accentAmber)
                            Text(isEnhancing ? "Finish Enhance" : "Enhance")
                                .font(SvaramFonts.sans(11.5, weight: .semibold))
                        }
                        .foregroundStyle(isEnhancing ? SvaramTokens.accentAmberInk : SvaramTokens.bgSurface)
                        .padding(.horizontal, 10)
                        .padding(.vertical, 5.5)
                        .background(
                            RoundedRectangle(cornerRadius: 8, style: .continuous)
                                .fill(isEnhancing ? SvaramTokens.accentAmberWash : SvaramTokens.textPrimary)
                        )
                    }
                    .buttonStyle(.plain)
                }
                .padding(.horizontal, 20)
                .padding(.vertical, 14)

                Divider()
                    .overlay(SvaramTokens.borderSubtle)

                ScrollView {
                    VStack(alignment: .leading, spacing: 20) {
                        if isTransforming {
                            HStack(spacing: 10) {
                                ProgressView()
                                    .controlSize(.small)
                                Text("Processing with Gemini 3.5 Flash-Lite...")
                                    .font(SvaramFonts.sans(13, weight: .medium))
                                    .foregroundStyle(SvaramTokens.textSecondary)
                            }
                            .padding(.vertical, 12)
                        } else if isEnhancing {
                            HStack(spacing: 8) {
                                Circle()
                                    .fill(SvaramTokens.accentAmber)
                                    .frame(width: 7, height: 7)
                                Text("Listening... speak follow-up instructions to refine this output")
                                    .font(SvaramFonts.sans(13, weight: .medium))
                                    .foregroundStyle(SvaramTokens.accentPrimary)
                            }
                            .padding(.vertical, 8)
                        } else {
                            MarkdownTextView(text: latest.displayedText)
                        }

                        if !latest.originalTranscript.isEmpty && latest.originalTranscript != latest.displayedText {
                            Divider()
                                .overlay(SvaramTokens.borderSubtle)

                            VStack(alignment: .leading, spacing: 8) {
                                Text("ORIGINAL SPOKEN WORDS")
                                    .font(SvaramFonts.mono(10.5, weight: .semibold))
                                    .tracking(0.6)
                                    .foregroundStyle(SvaramTokens.textMuted)

                                Text("\"\(latest.originalTranscript)\"")
                                    .font(SvaramFonts.sans(12.5, weight: .regular))
                                    .foregroundStyle(SvaramTokens.textSecondary)
                                    .lineSpacing(3.5)
                                    .textSelection(.enabled)
                                    .padding(14)
                                    .frame(maxWidth: .infinity, alignment: .leading)
                                    .background(
                                        RoundedRectangle(cornerRadius: 12, style: .continuous)
                                            .fill(SvaramTokens.bgSurfaceSubtle)
                                    )
                                    .overlay(
                                        RoundedRectangle(cornerRadius: 12, style: .continuous)
                                            .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                                    )
                            }
                        }
                    }
                    .padding(22)
                }
            } else {
                VStack(spacing: 12) {
                    Spacer()
                    SvaramBrandMark(size: 40)
                    Text("Ready for your first dictation")
                        .font(SvaramFonts.sans(16, weight: .semibold))
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text("Press \(appState.selectedHotkey.pillBadge) anywhere on your Mac, or click Start Studio Capture on the left.")
                        .font(SvaramFonts.sans(13, weight: .regular))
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
