import SwiftUI
import SvaramModels
import SvaramAudio
import SvaramState
import SvaramDesign
import SvaramComponents

/// Local presentation state for Studio (the toolchain has no `@State` macro plugin).
@MainActor
final class StudioViewModel: ObservableObject {
    @Published var isConfirmingClear = false
}

/// Studio: a writing surface for dictating inside Svaram. Pick a mode, dictate or type into the draft,
/// format text without speaking, then copy it. Studio dictations never show the floating pill.
public struct StudioTabView: View {
    @ObservedObject public var appState: AppState
    @ObservedObject public var audioService: AudioCaptureService
    @StateObject private var model = StudioViewModel()

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
    }

    static let readingColumnWidth: CGFloat = 720

    private var isStudioSession: Bool { appState.activeDictationTarget == .studio }
    private var isStudioProcessing: Bool {
        if case .processing = appState.pillState { return isStudioSession }
        return false
    }
    private var isStudioRecording: Bool { audioService.isRecording && isStudioSession && !isStudioProcessing }
    private var isRecordingElsewhere: Bool { audioService.isRecording && !isStudioSession }
    private var hasDraft: Bool { !appState.studioDraft.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty }

    public var body: some View {
        HStack(alignment: .top, spacing: SvaramTokens.spaceLg) {
            documentCard
                .frame(minWidth: 0, maxWidth: .infinity, maxHeight: .infinity)
            StudioRecentRail(appState: appState)
                .frame(width: 300)
                .frame(maxHeight: .infinity)
        }
        .padding(SvaramTokens.spaceLg)
        // Full screen keeps the draft and rail together instead of stretching edge to edge.
        .frame(maxWidth: 1320, maxHeight: .infinity, alignment: .topLeading)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .background(SvaramTokens.bgCanvas)
        .confirmationDialog("Clear the Studio draft?", isPresented: $model.isConfirmingClear) {
            Button("Clear Draft", role: .destructive) { appState.clearStudioDraft() }
            Button("Cancel", role: .cancel) {}
        } message: {
            Text("Dictations stay in Transcripts.")
        }
    }

    private var draftWordCount: Int {
        appState.studioDraft.split(whereSeparator: { $0.isWhitespace || $0.isNewline }).count
    }

    // MARK: - Toolbar

    private var toolbar: some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
            toolbarRow
            // What the selected mode will do with your words, in one plain line.
            Text(appState.selectedMode.studioPickerDescription)
                .font(SvaramFonts.control)
                .foregroundStyle(SvaramTokens.textSecondary)
                .lineLimit(2)
                .fixedSize(horizontal: false, vertical: true)
                .frame(maxWidth: Self.readingColumnWidth, alignment: .leading)
        }
        .padding(.horizontal, SvaramTokens.spaceLg)
        .padding(.top, SvaramTokens.spaceMd)
        .padding(.bottom, SvaramTokens.spaceMd)
    }

    private var toolbarRow: some View {
        HStack(alignment: .top, spacing: SvaramTokens.spaceMd) {
            SvaramModePicker(
                selection: $appState.selectedMode,
                selectedPresetId: appState.selectedPresetId(for: appState.selectedMode),
                onSelectPreset: { appState.setPreset($0, for: appState.selectedMode) },
                disabled: isStudioRecording
            )
            Spacer(minLength: SvaramTokens.spaceSm)
            HStack(spacing: SvaramTokens.spaceSm) {
                if hasDraft {
                    Text("\(draftWordCount) words")
                        .font(SvaramFonts.caption.monospacedDigit())
                        .foregroundStyle(SvaramTokens.textMuted)
                }
                Button {
                    appState.editingMode = appState.selectedMode
                    appState.draftInstructionText = appState.instruction(for: appState.selectedMode)
                    appState.isPromptEditorExpanded = true
                    appState.selectedTab = .preferences
                } label: {
                    SvaramIcon(.sliders, size: SvaramTokens.iconSizeDefault)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .frame(width: 32, height: 32)
                }
                .buttonStyle(.svaram)
                .help("Edit how \(appState.selectedMode.title) formats your speech")
                .accessibilityLabel("Edit \(appState.selectedMode.title) instructions")
            }
            .frame(height: 32)
        }
    }

    // MARK: - Document

    private var documentCard: some View {
        VStack(spacing: 0) {
            toolbar
            Rectangle()
                .fill(SvaramTokens.borderHairline)
                .frame(height: 1)

            ZStack(alignment: .topLeading) {
                StudioEditorView(
                    text: $appState.studioDraft,
                    selection: appState.studioSelection,
                    onSelectionChange: { appState.studioSelection = $0 }
                )
                if appState.studioDraft.isEmpty {
                    emptyHint
                        .padding(.horizontal, SvaramTokens.spaceLg)
                        .padding(.vertical, SvaramTokens.spaceLg)
                        .allowsHitTesting(false)
                }
            }
            // A readable measure that starts on the toolbar's left edge.
            .frame(maxWidth: Self.readingColumnWidth, maxHeight: .infinity, alignment: .leading)
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .leading)

            Rectangle()
                .fill(SvaramTokens.borderHairline)
                .frame(height: 1)

            footer
        }
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .clipShape(RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.cardRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
        )
    }

    private var emptyHint: some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceMd) {
            if isStudioRecording {
                HStack(spacing: SvaramTokens.spaceSm) {
                    Circle()
                        .fill(SvaramTokens.accentBase)
                        .frame(width: 8, height: 8)
                    Text(appState.pillState == .listeningLocked ? "Listening hands-free" : "Listening")
                        .font(SvaramFonts.reading)
                        .foregroundStyle(SvaramTokens.textPrimary)
                }
                hotkeyHintRow(
                    text: appState.pillState == .listeningLocked
                        ? "Press again or click Done to finish"
                        : "Release to finish, or click Done to finish"
                )
            } else if isStudioProcessing {
                Text("Finishing dictation")
                    .font(SvaramFonts.reading)
                    .foregroundStyle(SvaramTokens.textSecondary)
                Text("Adding to this draft")
                    .font(SvaramFonts.control)
                    .foregroundStyle(SvaramTokens.textMuted)
            } else if isRecordingElsewhere {
                Text("Dictating into another app")
                    .font(SvaramFonts.reading)
                    .foregroundStyle(SvaramTokens.textMuted)
            } else {
                Text("Start dictating or type here")
                    .font(SvaramFonts.reading)
                    .foregroundStyle(SvaramTokens.textMuted)
                hotkeyHintRow(text: "Hold to dictate here or in any other app, release to finish, or double-tap to lock")
            }
        }
    }

    private func hotkeyHintRow(text: String) -> some View {
        HStack(spacing: SvaramTokens.spaceSm) {
            StudioHotkeyKeycap(appState.selectedHotkey)
            Text(text)
                .font(SvaramFonts.control)
                .foregroundStyle(SvaramTokens.textMuted)
        }
    }

    // MARK: - Footer

    private var footer: some View {
        HStack(spacing: SvaramTokens.spaceMd) {
            recordControl
            sessionStatus
            Spacer(minLength: SvaramTokens.spaceSm)
            if hasDraft && !isStudioRecording {
                let hasSelection = (appState.studioSelection?.length ?? 0) > 0
                secondaryButton(
                    title: appState.isQuickTransforming ? "Formatting" : (hasSelection ? "Format selection" : "Format all"),
                    icon: .feather,
                    help: "Rewrite \(hasSelection ? "the selection" : "the whole draft") as \(appState.selectedMode.title). Undo with ⌘Z (⌘ Shift F)"
                ) {
                    appState.formatStudioDraft()
                }
                .keyboardShortcut("f", modifiers: [.command, .shift])
                .disabled(appState.isQuickTransforming)

                secondaryButton(
                    title: appState.studioDraftCopied ? "Copied" : "Copy",
                    icon: appState.studioDraftCopied ? .check : .copy,
                    help: "Copy the whole draft (⌘ Shift C)"
                ) {
                    appState.copyStudioDraft()
                }
                .keyboardShortcut("c", modifiers: [.command, .shift])

                Button {
                    model.isConfirmingClear = true
                } label: {
                    Text("Clear")
                        .font(SvaramFonts.control)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .padding(.horizontal, SvaramTokens.spaceSm)
                        .frame(height: 32)
                }
                .buttonStyle(.svaram(.text))
                .help("Clear the draft")
            }
        }
        .padding(.horizontal, SvaramTokens.spaceLg)
        .frame(height: 64)
    }

    @ViewBuilder
    private var recordControl: some View {
        if isStudioRecording {
            Button {
                appState.toggleStudioDictation()
            } label: {
                captureFace(icon: .check, title: "Done")
            }
            .buttonStyle(.svaram(.rounded(SvaramTokens.controlRadius)))
            .help("Finish and add to the draft")

            meter(isLive: true)

            Text(formattedTimer(audioService.recordingDuration))
                .font(SvaramFonts.control.monospacedDigit())
                .foregroundStyle(SvaramTokens.textSecondary)

            Button {
                appState.cancelVoiceSession()
            } label: {
                Text("Cancel")
                    .font(SvaramFonts.control)
                    .foregroundStyle(SvaramTokens.textSecondary)
            }
            .buttonStyle(.svaram(.text))
            .help("Cancel this dictation (Esc)")
        } else {
            Button {
                appState.toggleStudioDictation()
            } label: {
                captureFace(icon: .mic, title: "Dictate")
            }
            .buttonStyle(.svaram(.rounded(SvaramTokens.controlRadius)))
            .disabled(isRecordingElsewhere)
            .opacity(isRecordingElsewhere ? 0.5 : 1)
            .help("Hold \(appState.selectedHotkey.pillBadge) to dictate, or double-tap to lock")

            meter(isLive: false)
        }
    }

    /// The capture button: the one amber control on the page, 40 pt tall.
    private func captureFace(icon: SvaramIconName, title: String) -> some View {
        HStack(spacing: SvaramTokens.spaceSm) {
            SvaramIcon(icon, size: SvaramTokens.iconSizeDefault)
            Text(title)
                .font(SvaramFonts.bodyStrong)
        }
        .foregroundStyle(SvaramTokens.textOnAccent)
        .padding(.horizontal, SvaramTokens.spaceLg)
        .frame(height: 40)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .fill(SvaramTokens.accentBase)
        )
    }

    /// Svaram's five-bar signature: resting beside Dictate, alive while you speak.
    private func meter(isLive: Bool) -> some View {
        AcousticLiveBarsView(
            levels: audioService.waveformLevels,
            isActive: isLive,
            barCount: 8,
            barWidth: 3,
            barSpacing: 3,
            maxHeight: 20,
            restingHeight: 4,
            highlightIndex: 4,
            onSurface: true
        )
        .accessibilityHidden(true)
    }

    @ViewBuilder
    private var sessionStatus: some View {
        if isStudioRecording {
            // The pill never shows for Studio, so the page itself says it is listening,
            // whichever shortcut started it.
            HStack(spacing: SvaramTokens.spaceSm) {
                Circle()
                    .fill(SvaramTokens.accentBase)
                    .frame(width: 8, height: 8)
                Text(appState.pillState == .listeningLocked ? "Listening hands-free" : "Listening")
                    .font(SvaramFonts.controlStrong)
                    .foregroundStyle(SvaramTokens.textPrimary)
                    .lineLimit(1)
                    .truncationMode(.tail)
            }
        } else if isStudioSession {
            switch appState.pillState {
            case .processing(let message):
                HStack(spacing: SvaramTokens.spaceSm) {
                    ProgressView().controlSize(.small)
                    Text(StatusPillView.displayLabel(message))
                        .font(SvaramFonts.control)
                        .foregroundStyle(SvaramTokens.textSecondary)
                }
            case .completed(let message):
                HStack(spacing: SvaramTokens.spaceXs) {
                    SvaramIcon(.check, size: SvaramTokens.iconSizeSmall)
                    Text(StatusPillView.displayLabel(message))
                        .font(SvaramFonts.control)
                }
                .foregroundStyle(SvaramTokens.statusSuccessInk)
            case .error(let message):
                HStack(spacing: SvaramTokens.spaceSm) {
                    Text(StatusPillView.displayLabel(message))
                        .font(SvaramFonts.control)
                        .foregroundStyle(SvaramTokens.statusErrorInk)
                        .lineLimit(1)
                    if appState.canRetryLastDictation {
                        Button {
                            appState.retryLastFailedDictation()
                        } label: {
                            Text("Retry")
                                .font(SvaramFonts.controlStrong)
                                .foregroundStyle(SvaramTokens.textPrimary)
                        }
                        .buttonStyle(.svaram(.text))
                    }
                }
            default:
                EmptyView()
            }
        } else if isRecordingElsewhere {
            Text("Dictating into another app")
                .font(SvaramFonts.control)
                .foregroundStyle(SvaramTokens.textMuted)
        } else {
            HStack(spacing: 6) {
                StudioHotkeyKeycap(appState.selectedHotkey)
                Text("hold to speak, double-tap to lock")
                    .lineLimit(1)
                    .truncationMode(.tail)
            }
            .font(SvaramFonts.control)
            .foregroundStyle(SvaramTokens.textMuted)
        }
    }

    private func secondaryButton(title: String, icon: SvaramIconName, help: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            HStack(spacing: 6) {
                SvaramIcon(icon, size: SvaramTokens.iconSizeSmall)
                Text(title)
                    .font(SvaramFonts.control)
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
        .buttonStyle(.svaram)
        .help(help)
    }

    private func formattedTimer(_ seconds: TimeInterval) -> String {
        let total = max(0, Int(seconds.rounded(.down)))
        return String(format: "%d:%02d", total / 60, total % 60)
    }
}
