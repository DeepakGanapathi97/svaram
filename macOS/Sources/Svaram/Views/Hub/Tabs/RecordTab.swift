import SwiftUI

/// RecordTab provides the direct recording and quick speech transformation testing studio.
/// Uses FlowLayout to wrap mode chips cleanly (BUG-05) and SvaramTheme tokens.
public struct RecordTab: View {
    @ObservedObject var appState: AppState
    @ObservedObject var audioService: AudioCaptureService

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
    }

    public var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                Text("Record & Structure")
                    .font(.system(size: 28, weight: .regular))
                    .foregroundStyle(SvaramTheme.textPrimary)

                // Main Studio Card
                VStack(spacing: 18) {
                    topControlsRow
                    micButtonAndWaveform
                    quickTestComposer
                }
                .padding(24)
                .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
                .overlay(
                    RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                        .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
                )

                // Output Mode Selector using FlowLayout (BUG-05 resolution)
                VStack(alignment: .leading, spacing: 12) {
                    SectionHeader(
                        title: "Default Output Mode",
                        subtitle: "Your preferred formatting style when Smart Polishing is disabled"
                    )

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
                }
                .padding(20)
                .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
                .overlay(
                    RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                        .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
                )
            }
            .padding(28)
        }
    }

    private var topControlsRow: some View {
        HStack {
            StatusBadge(
                text: "Shortcut: \(appState.selectedHotkey.displayName)",
                dotColor: SvaramTheme.accentFill
            )

            Spacer()

            if audioService.isRecording {
                Button {
                    appState.cancelVoiceSession()
                } label: {
                    HStack(spacing: 4) {
                        Image(systemName: "xmark")
                            .font(.system(size: 11, weight: .bold))
                        Text("Close")
                            .font(.system(size: 12, weight: .semibold))
                    }
                    .foregroundStyle(SvaramTheme.textPrimary)
                    .padding(.horizontal, 12)
                    .padding(.vertical, 6)
                    .background(SvaramTheme.surfaceRaisedBg, in: Capsule())
                }
                .buttonStyle(.plain)
            }
        }
    }

    private var micButtonAndWaveform: some View {
        VStack(spacing: 14) {
            Button {
                appState.toggleVoiceSessionFromUI()
            } label: {
                ZStack {
                    Circle()
                        .fill(
                            audioService.isRecording
                                ? SvaramTheme.statusError.opacity(0.15)
                                : SvaramTheme.accentFill.opacity(0.15)
                        )
                        .frame(width: 88, height: 88)

                    Circle()
                        .fill(audioService.isRecording ? SvaramTheme.statusError : SvaramTheme.accentFill)
                        .frame(width: 64, height: 64)
                        .shadow(
                            color: (audioService.isRecording ? SvaramTheme.statusError : SvaramTheme.accentFill).opacity(0.35),
                            radius: 8, x: 0, y: 3
                        )

                    Image(systemName: audioService.isRecording ? "stop.fill" : "mic.fill")
                        .font(.system(size: 24, weight: .semibold))
                        .foregroundStyle(audioService.isRecording ? .white : SvaramTheme.accentOnFill)
                }
            }
            .buttonStyle(.plain)
            .accessibilityLabel(Text(audioService.isRecording ? "Stop recording" : "Start recording"))

            if audioService.isRecording {
                HStack(alignment: .center, spacing: 4) {
                    ForEach(Array(audioService.waveformLevels.enumerated()), id: \.offset) { _, lvl in
                        RoundedRectangle(cornerRadius: 2)
                            .fill(SvaramTheme.accentFill)
                            .frame(width: 4, height: max(6, lvl * 32))
                    }
                }
                .frame(height: 34)

                Button {
                    appState.finishVoiceSession()
                } label: {
                    HStack(spacing: 6) {
                        Image(systemName: "checkmark")
                            .font(.system(size: 11, weight: .bold))
                        Text("Done Speaking")
                            .font(.system(size: 13, weight: .semibold))
                    }
                    .foregroundStyle(SvaramTheme.accentOnFill)
                    .padding(.horizontal, 16)
                    .padding(.vertical, 8)
                    .background(SvaramTheme.accentFill, in: Capsule())
                }
                .buttonStyle(.plain)
            } else {
                Text("Click the microphone or press \(appState.selectedHotkey.displayName) anywhere to speak")
                    .font(.system(size: 12.5))
                    .foregroundStyle(SvaramTheme.textMuted)
            }
        }
    }

    private var quickTestComposer: some View {
        VStack(alignment: .leading, spacing: 10) {
            Text("Quick Transform Test")
                .font(.system(size: 12.5, weight: .semibold))
                .foregroundStyle(SvaramTheme.textSecondary)

            HStack(spacing: 10) {
                TextField("Type test speech to verify formatting styles...", text: $appState.quickComposeText)
                    .textFieldStyle(.plain)
                    .padding(10)
                    .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                    .overlay(
                        RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
                            .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
                    )

                Button {
                    appState.createCardFromQuickText()
                } label: {
                    HStack(spacing: 6) {
                        if appState.isQuickTransforming {
                            ProgressView()
                                .scaleEffect(0.7)
                        } else {
                            Image(systemName: "sparkles")
                        }
                        Text("Transform")
                            .font(.system(size: 12.5, weight: .semibold))
                    }
                    .foregroundStyle(SvaramTheme.accentOnFill)
                    .padding(.horizontal, 14)
                    .padding(.vertical, 9)
                    .background(SvaramTheme.accentFill, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                }
                .buttonStyle(.plain)
                .disabled(appState.quickComposeText.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty || appState.isQuickTransforming)
            }
        }
    }
}
