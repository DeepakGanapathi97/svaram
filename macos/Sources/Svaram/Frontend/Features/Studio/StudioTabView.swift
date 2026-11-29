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

    static let readingColumnWidth: CGFloat = 760

    private var isStudioSession: Bool { appState.activeDictationTarget == .studio }
    private var isStudioRecording: Bool { audioService.isRecording && isStudioSession }
    private var isRecordingElsewhere: Bool { audioService.isRecording && !isStudioSession }
    private var hasDraft: Bool { !appState.studioDraft.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty }

    public var body: some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceLg) {
            HStack(spacing: SvaramTokens.spaceMd) {
                SvaramModePicker(
                    selection: $appState.selectedMode,
                    selectedPresetId: appState.selectedPresetId(for: appState.selectedMode),
                    onSelectPreset: { appState.setPreset($0, for: appState.selectedMode) },
                    disabled: isStudioRecording
                )
                Spacer(minLength: SvaramTokens.spaceLg)
                Button {
                    appState.editingMode = appState.selectedMode
                    appState.draftInstructionText = appState.instruction(for: appState.selectedMode)
                    appState.isPromptEditorExpanded = true
                    appState.selectedTab = .preferences
                } label: {
                    Text("Edit instructions")
                        .font(SvaramFonts.control)
                        .foregroundStyle(SvaramTokens.textSecondary)
                }
                .buttonStyle(.svaram(.text))
                .help("Change how \(appState.selectedMode.title) formats your speech")
            }

            documentCard
        }
        .padding(SvaramTokens.spaceXxl)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        .background(SvaramTokens.bgCanvas)
        .confirmationDialog("Clear the Studio draft?", isPresented: $model.isConfirmingClear) {
            Button("Clear Draft", role: .destructive) { appState.clearStudioDraft() }
            Button("Cancel", role: .cancel) {}
        } message: {
            Text("Dictations stay in Transcripts.")
        }
    }

    // MARK: - Document

    private var documentCard: some View {
        VStack(spacing: 0) {
            ZStack(alignment: .topLeading) {
                StudioEditorView(
                    text: $appState.studioDraft,
                    selection: appState.studioSelection,
                    onSelectionChange: { appState.studioSelection = $0 }
                )
                if appState.studioDraft.isEmpty {
                    emptyHint
                        .padding(.horizontal, SvaramTokens.spaceLg + 5)
                        .padding(.vertical, SvaramTokens.spaceLg)
                        .allowsHitTesting(false)
                }
            }
            // A readable measure: one centered column, like a writing app.
            .frame(maxWidth: Self.readingColumnWidth, maxHeight: .infinity)
            .frame(maxWidth: .infinity, maxHeight: .infinity)
            .padding(.top, SvaramTokens.spaceSm)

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
        VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
            Text("Dictate or type here")
                .font(SvaramFonts.reading)
                .foregroundStyle(SvaramTokens.textMuted)
            Text("Click Dictate, or press \(appState.selectedHotkey.pillBadge) while Studio is open. Press it in any other app to dictate straight into that app.")
                .font(SvaramFonts.control)
                .foregroundStyle(SvaramTokens.textMuted)
                .frame(maxWidth: 520, alignment: .leading)
        }
    }

    // MARK: - Footer

    private var footer: some View {
        HStack(spacing: SvaramTokens.spaceMd) {
            recordControl
            sessionStatus
            Spacer(minLength: SvaramTokens.spaceSm)
            if hasDraft && !isStudioRecording {
                secondaryButton(
                    title: appState.isQuickTransforming ? "Formatting" : "Format",
                    icon: .feather,
                    help: "Format the selection, or the whole draft, as \(appState.selectedMode.title)"
                ) {
                    appState.formatStudioDraft()
                }
                .disabled(appState.isQuickTransforming)

                secondaryButton(
                    title: appState.studioDraftCopied ? "Copied" : "Copy",
                    icon: appState.studioDraftCopied ? .check : .copy,
                    help: "Copy the draft"
                ) {
                    appState.copyStudioDraft()
                }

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
        .frame(height: 56)
    }

    @ViewBuilder
    private var recordControl: some View {
        if isStudioRecording {
            Button {
                appState.toggleStudioDictation()
            } label: {
                HStack(spacing: SvaramTokens.spaceSm) {
                    SvaramIcon(.check, size: SvaramTokens.iconSizeSmall)
                    Text("Done")
                        .font(SvaramFonts.controlStrong)
                }
                .foregroundStyle(SvaramTokens.textOnAccent)
                .padding(.horizontal, SvaramTokens.spaceMd)
                .frame(height: 32)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .fill(SvaramTokens.accentBase)
                )
            }
            .buttonStyle(.svaram)
            .help("Finish and add to the draft")

            AcousticLiveBarsView(
                levels: audioService.waveformLevels,
                isActive: true,
                barCount: 8,
                barWidth: 3,
                barSpacing: 3,
                maxHeight: 18,
                restingHeight: 4,
                highlightIndex: 4,
                onSurface: true
            )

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
                HStack(spacing: SvaramTokens.spaceSm) {
                    SvaramIcon(.mic, size: SvaramTokens.iconSizeSmall)
                    Text("Dictate")
                        .font(SvaramFonts.controlStrong)
                }
                .foregroundStyle(SvaramTokens.textOnAccent)
                .padding(.horizontal, SvaramTokens.spaceMd)
                .frame(height: 32)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .fill(SvaramTokens.accentBase)
                )
            }
            .buttonStyle(.svaram)
            .disabled(isRecordingElsewhere)
            .opacity(isRecordingElsewhere ? 0.5 : 1)
            .help("Dictate into the draft (\(appState.selectedHotkey.pillBadge))")
        }
    }

    @ViewBuilder
    private var sessionStatus: some View {
        if isStudioSession {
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
