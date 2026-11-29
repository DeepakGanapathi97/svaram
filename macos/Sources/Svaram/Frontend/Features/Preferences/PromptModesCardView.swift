import SwiftUI
import SvaramModels
import SvaramState
import SvaramDesign
import SvaramComponents

/// Output modes selector, inline style presets, and collapsible prompt instruction editor.
public struct PromptModesCardView: View {
    @ObservedObject public var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        // The mode chosen here is the active mode everywhere (Studio, hotkey dictation, Transcripts).
        let mode = appState.selectedMode
        let activePreset = appState.activePreset(for: mode)
        let isModified = (appState.selectedPresetId(for: mode) == "custom_template")
        let draftWords = appState.draftInstructionText.split(whereSeparator: { $0.isWhitespace || $0.isNewline }).count
        let rulesStatus = isModified
            ? "Custom · \(draftWords) words"
            : (mode == .direct ? "No rewriting" : "Default · \(draftWords) words")

        VStack(alignment: .leading, spacing: SvaramTokens.spaceLg) {
            VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                Text("Output Modes")
                    .font(SvaramFonts.cardTitle)
                    .foregroundStyle(SvaramTokens.textPrimary)
                Text("Choose how Svaram formats what you say")
                    .font(SvaramFonts.control)
                    .foregroundStyle(SvaramTokens.textSecondary)
            }

            SvaramModePicker(
                selection: Binding(
                    get: { appState.selectedMode },
                    set: { selectMode($0) }
                ),
                selectedPresetId: appState.selectedPresetId(for: mode),
                onSelectPreset: { presetId in
                    appState.setPreset(presetId, for: mode)
                    appState.draftInstructionText = appState.instruction(for: mode)
                }
            )

            Text(activePreset?.subtitle.isEmpty == false ? (activePreset?.subtitle ?? mode.summary) : mode.summary)
                .font(SvaramFonts.control)
                .foregroundStyle(SvaramTokens.textSecondary)
                .fixedSize(horizontal: false, vertical: true)

            Rectangle().fill(SvaramTokens.borderHairline).frame(height: 1)
            collapsiblePromptToggle(mode: mode, isModified: isModified, rulesStatusBadge: rulesStatus)

            if appState.isPromptEditorExpanded {
                if mode == .direct {
                    verbatimPipelinePanel
                } else {
                    customPromptEditor(mode: mode, activePreset: activePreset, draftWords: draftWords, isModified: isModified)
                }
            }
        }
        .svaramPreferencesCard()
        .onAppear { syncEditor(to: appState.selectedMode) }
        .onChange(of: appState.selectedMode) { _, newMode in syncEditor(to: newMode) }
    }

    private func selectMode(_ newMode: OutputMode) {
        appState.selectedMode = newMode
        syncEditor(to: newMode)
    }

    private func syncEditor(to newMode: OutputMode) {
        guard appState.editingMode != newMode else { return }
        appState.editingMode = newMode
        appState.draftInstructionText = appState.instruction(for: newMode)
    }

    private func collapsiblePromptToggle(mode: OutputMode, isModified: Bool, rulesStatusBadge: String) -> some View {
        Button {
            withAnimation(SvaramMotion.easeOut(SvaramMotion.standardDuration)) {
                appState.isPromptEditorExpanded.toggle()
            }
        } label: {
            HStack(alignment: .center, spacing: SvaramTokens.spaceMd) {
                VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                    Text(mode == .direct ? "Direct Transcript Details" : "Customize Instructions")
                        .font(SvaramFonts.bodyStrong)
                        .foregroundStyle(SvaramTokens.textPrimary)
                    Text(
                        mode == .direct
                        ? "Pastes exactly what you say, with no rewriting"
                        : (appState.isPromptEditorExpanded
                            ? "Edit the instructions below, then save"
                            : "Change how this mode formats your speech")
                    )
                        .font(SvaramFonts.caption)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .lineLimit(1)
                }

                Spacer(minLength: SvaramTokens.spaceSm)

                HStack(spacing: SvaramTokens.spaceSm) {
                    Text(rulesStatusBadge)
                        .font(SvaramFonts.caption.monospacedDigit())
                        .foregroundStyle(SvaramTokens.textMuted)

                    SvaramIcon(.chevronDown, size: 14)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .rotationEffect(.degrees(appState.isPromptEditorExpanded ? 180 : 0))
                        .frame(width: 24, height: 24)
                }
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(.svaram)
    }

    private var verbatimPipelinePanel: some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceMd) {
            Text("Direct Transcript")
                .font(SvaramFonts.controlStrong)
                .foregroundStyle(SvaramTokens.textPrimary)

            Text("Pastes exactly what you said, with no rewriting, for the fastest result.")
                .font(SvaramFonts.sans(12, weight: .regular))
                .foregroundStyle(SvaramTokens.textSecondary)
                .lineSpacing(4)

            HStack(spacing: SvaramTokens.spaceMd) {
                telemetryChip(label: "Rewriting", value: "None")
                telemetryChip(label: "Self-corrections", value: "Kept as spoken")
            }
        }
        .padding(SvaramTokens.spaceLg)
        .frame(maxWidth: .infinity, alignment: .topLeading)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .fill(SvaramTokens.bgInset)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
        )
    }

    private func customPromptEditor(
        mode: OutputMode,
        activePreset: ModeStylePreset?,
        draftWords: Int,
        isModified: Bool
    ) -> some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceMd) {
            TextEditor(text: $appState.draftInstructionText)
                .font(SvaramFonts.monoBody)
                .foregroundStyle(SvaramTokens.textPrimary)
                .scrollContentBackground(.hidden)
                .padding(SvaramTokens.spaceMd)
                .frame(minHeight: 112, maxHeight: 160)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                        .fill(SvaramTokens.bgInset)
                )
                .overlay(
                    RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                        .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
                )

            if let example = activePreset?.previewExample, !example.isEmpty {
                VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                    Text("Expected output")
                        .font(SvaramFonts.captionStrong)
                        .foregroundStyle(SvaramTokens.textMuted)
                    Text(example)
                        .font(SvaramFonts.monoMeta)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .fixedSize(horizontal: false, vertical: true)
                }
                .padding(.horizontal, SvaramTokens.spaceMd)
                .padding(.vertical, SvaramTokens.spaceSm)
                .frame(maxWidth: .infinity, alignment: .leading)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                        .fill(SvaramTokens.bgCanvas.opacity(0.65))
                )
            }

            HStack(spacing: SvaramTokens.spaceSm) {
                Text("\(appState.draftInstructionText.count) chars · \(draftWords) words\(isModified ? " · Custom" : "")")
                    .font(SvaramFonts.monoMetaStrong)
                    .foregroundStyle(SvaramTokens.textMuted)

                Spacer()

                Button {
                    appState.resetInstruction(for: mode)
                } label: {
                    SvaramButtonLabel("Reset to Default")
                }
                .buttonStyle(.svaram)

                Button {
                    appState.setInstruction(appState.draftInstructionText, for: mode)
                } label: {
                    SvaramButtonLabel("Save", kind: .primary)
                }
                .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius), tone: .inverse))
            }
        }
    }

    private func telemetryChip(label: String, value: String) -> some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
            Text(label)
                .font(SvaramFonts.caption)
                .foregroundStyle(SvaramTokens.textMuted)
            Text(value)
                .font(SvaramFonts.monoMetaStrong)
                .foregroundStyle(SvaramTokens.textPrimary)
        }
        .padding(.horizontal, SvaramTokens.spaceMd)
        .padding(.vertical, SvaramTokens.spaceSm)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                .fill(SvaramTokens.bgSurface)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
        )
    }

}
