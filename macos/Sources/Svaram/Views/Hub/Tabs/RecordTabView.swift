import SwiftUI

/// Record & Structure studio view for hands-free voice testing and quick text structuring.
public struct RecordTabView: View {
    @ObservedObject var appState: AppState
    @ObservedObject var audioService: AudioCaptureService

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
    }

    public var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                headerRow
                micStudioCard
                quickComposeCard
                latestRecordSection
            }
            .padding(SvaramTheme.spaceXl)
        }
    }

    private var headerRow: some View {
        HStack(alignment: .center) {
            Text("Record & Structure")
                .font(SvaramTheme.fontDisplay(size: 28, weight: .bold))
                .foregroundStyle(SvaramTheme.textPrimary)

            Spacer()

            Button {
                appState.navigateToShortcutSettings()
            } label: {
                HStack(spacing: 6) {
                    Image(systemName: "keyboard")
                        .font(.system(size: 12))
                    Text("Shortcut: \(appState.selectedHotkey.displayName)")
                        .font(SvaramTheme.fontMono(size: 12, weight: .semibold))
                }
                .foregroundStyle(SvaramTheme.accentPrimary)
                .padding(.horizontal, 12)
                .padding(.vertical, 6)
                .background(SvaramTheme.accentSubtle, in: Capsule())
                .overlay(
                    Capsule().strokeBorder(SvaramTheme.accentBorder, lineWidth: 1)
                )
            }
            .buttonStyle(.plain)
        }
    }

    private var micStudioCard: some View {
        VStack(spacing: 16) {
            HStack {
                HStack(spacing: 6) {
                    Circle()
                        .fill(audioService.isRecording ? SvaramTheme.statusError : SvaramTheme.statusSuccess)
                        .frame(width: 8, height: 8)
                    Text(audioService.isRecording ? "Listening Live (Tap Mic or Hotkey to Finish)" : "Ready to Dictate")
                        .font(SvaramTheme.fontSans(size: 13, weight: .medium))
                        .foregroundStyle(SvaramTheme.textSecondary)
                }

                Spacer()

                if audioService.isRecording {
                    Button {
                        appState.cancelVoiceSession()
                    } label: {
                        HStack(spacing: 4) {
                            Image(systemName: "xmark")
                                .font(.system(size: 10, weight: .bold))
                            Text("Close")
                                .font(SvaramTheme.fontSans(size: 11.5, weight: .semibold))
                        }
                        .foregroundStyle(SvaramTheme.textPrimary)
                        .padding(.horizontal, 12)
                        .padding(.vertical, 6)
                        .background(SvaramTheme.surfaceRaisedBg, in: Capsule())
                    }
                    .buttonStyle(.plain)
                }
            }

            VStack(spacing: 14) {
                Button {
                    appState.toggleVoiceSessionFromUI()
                } label: {
                    ZStack {
                        Circle()
                            .fill(
                                audioService.isRecording
                                    ? SvaramTheme.statusError.opacity(0.18)
                                    : SvaramTheme.accentSubtle
                            )
                            .frame(width: 92, height: 92)

                        Circle()
                            .fill(audioService.isRecording ? SvaramTheme.statusError : SvaramTheme.accentPrimary)
                            .frame(width: 68, height: 68)
                            .shadow(
                                color: (audioService.isRecording ? SvaramTheme.statusError : SvaramTheme.accentPrimary).opacity(0.28),
                                radius: 10,
                                x: 0,
                                y: 4
                            )

                        Image(systemName: audioService.isRecording ? "stop.fill" : "mic.fill")
                            .font(.system(size: 26, weight: .semibold))
                            .foregroundStyle(audioService.isRecording ? Color.white : SvaramTheme.accentOnFill)
                    }
                }
                .buttonStyle(.plain)

                if audioService.isRecording {
                    HStack(alignment: .center, spacing: 4) {
                        ForEach(Array(audioService.waveformLevels.enumerated()), id: \.offset) { idx, lvl in
                            RoundedRectangle(cornerRadius: 2)
                                .fill(idx == 6 || idx == 7 ? SvaramTheme.accentAmber : SvaramTheme.accentPrimary)
                                .frame(width: 4, height: max(6, lvl * 34))
                        }
                    }
                    .frame(height: 36)

                    HStack(spacing: 10) {
                        Button {
                            appState.finishVoiceSession()
                        } label: {
                            HStack(spacing: 6) {
                                Image(systemName: "checkmark.circle.fill")
                                Text("Done Speaking & Paste")
                                    .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                            }
                            .foregroundStyle(SvaramTheme.accentOnFill)
                            .padding(.horizontal, 16)
                            .padding(.vertical, 8)
                            .background(Capsule().fill(SvaramTheme.accentPrimary))
                        }
                        .buttonStyle(.plain)

                        Button {
                            appState.cancelVoiceSession()
                        } label: {
                            HStack(spacing: 5) {
                                Image(systemName: "xmark.circle.fill")
                                Text("Close / Cancel")
                                    .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                            }
                            .foregroundStyle(SvaramTheme.textPrimary)
                            .padding(.horizontal, 14)
                            .padding(.vertical, 8)
                            .background(Capsule().fill(SvaramTheme.surfaceRaisedBg))
                        }
                        .buttonStyle(.plain)
                    }
                } else {
                    Text("Press \(appState.selectedHotkey.displayName) anywhere on your Mac, or click the mic above")
                        .font(SvaramTheme.fontSans(size: 14, weight: .medium))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    Text("Your spoken words are structured and automatically pasted into your active text box.")
                        .font(SvaramTheme.fontSans(size: 12.5))
                        .foregroundStyle(SvaramTheme.textSecondary)
                }
            }
            .padding(.vertical, 8)

            Divider().overlay(SvaramTheme.borderSubtle)

            VStack(alignment: .leading, spacing: 10) {
                Text("Default Output Style When You Speak:")
                    .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                FlowLayout(horizontalSpacing: 8, verticalSpacing: 8) {
                    ForEach(OutputMode.allCases) { mode in
                        let isSelected = (appState.selectedMode == mode)
                        Button {
                            appState.selectedMode = mode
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
                }
            }
        }
        .padding(22)
        .background(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .fill(SvaramTheme.surfaceBg)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    private var quickComposeCard: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack {
                Text("Or Type / Paste Rough Thoughts to Structure")
                    .font(SvaramTheme.fontSans(size: 14, weight: .semibold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Spacer()

                Button {
                    appState.createCardFromQuickText()
                } label: {
                    HStack(spacing: 6) {
                        if appState.isQuickTransforming {
                            ProgressView().controlSize(.small)
                        } else {
                            Image(systemName: "sparkles")
                        }
                        Text("Structure as \(appState.selectedMode.title)")
                            .font(SvaramTheme.fontSans(size: 12.5, weight: .semibold))
                    }
                    .foregroundStyle(SvaramTheme.accentOnFill)
                    .padding(.horizontal, 14)
                    .padding(.vertical, 7)
                    .background(SvaramTheme.accentPrimary, in: Capsule())
                }
                .buttonStyle(.plain)
                .disabled(appState.quickComposeText.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty || appState.isQuickTransforming)
            }

            TextField("Type messy notes here to structure without speaking...", text: $appState.quickComposeText, axis: .vertical)
                .textFieldStyle(.plain)
                .font(SvaramTheme.fontSans(size: 13.5))
                .foregroundStyle(SvaramTheme.textPrimary)
                .lineLimit(2...5)
                .padding(12)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTheme.controlRadius, style: .continuous)
                        .fill(SvaramTheme.surfaceRaisedBg)
                )
                .overlay(
                    RoundedRectangle(cornerRadius: SvaramTheme.controlRadius, style: .continuous)
                        .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
                )
        }
        .padding(20)
        .background(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .fill(SvaramTheme.surfaceBg)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    @ViewBuilder
    private var latestRecordSection: some View {
        if let latest = appState.history.first {
            VStack(alignment: .leading, spacing: 10) {
                Text("Latest Dictation")
                    .font(SvaramTheme.fontSans(size: 15, weight: .semibold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                SvaramHistoryCard(
                    record: latest,
                    currency: appState.selectedCurrency,
                    usdToInrRate: appState.usdToInrRate,
                    isTransforming: appState.isTransformingRecord(latest.id),
                    isEnhancing: appState.enhancingRecordId == latest.id,
                    isCopied: appState.copiedRecordId == latest.id,
                    onSelectMode: { mode in appState.selectOrGenerateVariant(for: latest.id, mode: mode) },
                    onToggleOriginal: { appState.toggleShowOriginal(for: latest.id) },
                    onCopy: { appState.copyRecord(latest) },
                    onReRecord: { appState.toggleEnhancePrompt(for: latest.id) },
                    onDelete: { appState.pendingDeleteRecordId = latest.id }
                )
            }
        }
    }
}
