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
        let mode = appState.editingMode
        let presets = ModeStylePreset.presets(for: mode)
        let builtInPresets = presets.filter { $0.id != "custom_template" }
        let activePreset = appState.activePreset(for: mode)
        let isEditingStudioActive = (mode == appState.selectedMode)
        let isModified = (appState.selectedPresetId(for: mode) == "custom_template")
        let draftWords = appState.draftInstructionText.split(whereSeparator: { $0.isWhitespace || $0.isNewline }).count
        let rulesStatusBadge = isModified
            ? "Custom · \(draftWords) words"
            : (mode == .direct ? "No rewriting" : "Default · \(draftWords) words")

        VStack(alignment: .leading, spacing: SvaramTokens.spaceMd) {
            headerRow(mode: mode, isEditingStudioActive: isEditingStudioActive)
            modeGrid
            Divider().overlay(SvaramTokens.borderSubtle.opacity(0.75))
            presetOverview(mode: mode, activePreset: activePreset, builtInPresets: builtInPresets, isModified: isModified)
            Divider().overlay(SvaramTokens.borderSubtle.opacity(0.75))
            collapsiblePromptToggle(mode: mode, isModified: isModified, rulesStatusBadge: rulesStatusBadge)

            if appState.isPromptEditorExpanded {
                if mode == .direct {
                    verbatimPipelinePanel
                } else {
                    customPromptEditor(mode: mode, activePreset: activePreset, draftWords: draftWords, isModified: isModified)
                }
            }
        }
        .svaramPreferencesCard()
    }

    private func headerRow(mode: OutputMode, isEditingStudioActive: Bool) -> some View {
        HStack(alignment: .center, spacing: SvaramTokens.spaceSm) {
            VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                Text("Output Modes")
                    .font(SvaramFonts.cardTitle)
                    .foregroundStyle(SvaramTokens.textPrimary)
                Text("Choose how Svaram formats what you say")
                    .font(SvaramFonts.sans(12, weight: .regular))
                    .foregroundStyle(SvaramTokens.textSecondary)
                    .lineLimit(2)
            }

            Spacer(minLength: SvaramTokens.spaceSm)

            if isEditingStudioActive {
                HStack(spacing: SvaramTokens.spaceXs) {
                    Circle()
                        .fill(SvaramTokens.statusSuccess)
                        .frame(width: 6, height: 6)
                    Text("Active in Studio")
                        .font(SvaramFonts.captionStrong)
                        .foregroundStyle(SvaramTokens.statusSuccessInk)
                }
                .padding(.horizontal, SvaramTokens.spaceSm)
                .padding(.vertical, SvaramTokens.spaceXs)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .fill(SvaramTokens.statusSuccessWash)
                )
            } else {
                Button {
                    appState.selectedMode = mode
                } label: {
                    Text("Set as Active Mode")
                        .font(SvaramFonts.captionStrong)
                        .foregroundStyle(SvaramTokens.accentAmberInk)
                        .padding(.horizontal, SvaramTokens.spaceSm)
                        .padding(.vertical, SvaramTokens.spaceXs)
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
            }
        }
    }

    private var modeGrid: some View {
        SvaramWrapLayout(spacing: SvaramTokens.spaceSm, lineSpacing: SvaramTokens.spaceSm) {
            ForEach(OutputMode.allCases) { item in
                let isEditing = (appState.editingMode == item)
                let isActiveStudio = (appState.selectedMode == item)
                Button {
                    appState.editingMode = item
                    appState.draftInstructionText = appState.instruction(for: item)
                } label: {
                    HStack(spacing: SvaramTokens.spaceSm) {
                        SvaramIcon(.named(item.svaramIconName), size: 14)
                            .foregroundStyle(isEditing ? SvaramTokens.accentAmberInk : SvaramTokens.textSecondary)

                        Text(item.title)
                            .font(isEditing ? SvaramFonts.controlStrong : SvaramFonts.control)
                            .foregroundStyle(SvaramTokens.textPrimary)

                        if isActiveStudio {
                            Circle()
                                .fill(SvaramTokens.statusSuccess)
                                .frame(width: 6, height: 6)
                        }
                    }
                    .padding(.horizontal, SvaramTokens.spaceMd)
                    .frame(height: 32)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                            .fill(isEditing ? SvaramTokens.bgSurfaceRaised : SvaramTokens.bgSurfaceSubtle)
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                            .strokeBorder(isEditing ? SvaramTokens.accentPrimary.opacity(0.55) : SvaramTokens.borderSubtle, lineWidth: isEditing ? 1.25 : 1)
                    )
                }
                .buttonStyle(.svaram)
            }
        }
    }

    private func presetOverview(
        mode: OutputMode,
        activePreset: ModeStylePreset?,
        builtInPresets: [ModeStylePreset],
        isModified: Bool
    ) -> some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
            HStack(alignment: .center, spacing: SvaramTokens.spaceSm) {
                Text(mode.title)
                    .font(SvaramFonts.sans(13, weight: .semibold))
                    .foregroundStyle(SvaramTokens.textPrimary)

                if let badge = activePreset?.badge, !badge.isEmpty {
                    Text(badge)
                        .font(SvaramFonts.monoMetaStrong)
                        .foregroundStyle(SvaramTokens.accentAmberInk)
                        .padding(.horizontal, SvaramTokens.spaceSm)
                        .padding(.vertical, SvaramTokens.spaceXs)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.microRadius, style: .continuous)
                                .fill(SvaramTokens.accentAmberWash)
                        )
                }
            }

            Text(activePreset?.subtitle.isEmpty == false ? (activePreset?.subtitle ?? mode.summary) : mode.summary)
                .font(SvaramFonts.sans(12, weight: .regular))
                .foregroundStyle(SvaramTokens.textSecondary)
                .fixedSize(horizontal: false, vertical: true)

            if builtInPresets.count > 1 {
                SvaramWrapLayout(spacing: SvaramTokens.spaceSm, lineSpacing: SvaramTokens.spaceSm) {
                    ForEach(builtInPresets) { preset in
                        let isSelectedPreset = (!isModified && preset.id == activePreset?.id)
                        Button {
                            appState.setPreset(preset.id, for: mode)
                        } label: {
                            Text(shortName(preset.title))
                                .font(isSelectedPreset ? SvaramFonts.captionStrong : SvaramFonts.caption)
                                .foregroundStyle(isSelectedPreset ? SvaramTokens.accentAmberInk : SvaramTokens.textSecondary)
                                .padding(.horizontal, SvaramTokens.spaceMd)
                                .frame(height: 28)
                                .background(
                                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                        .fill(isSelectedPreset ? SvaramTokens.accentAmberWash : SvaramTokens.bgSurfaceSubtle)
                                )
                                .overlay(
                                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                        .strokeBorder(
                                            isSelectedPreset ? SvaramTokens.accentPrimary.opacity(0.45) : SvaramTokens.borderSubtle,
                                            lineWidth: 1
                                        )
                                )
                        }
                        .buttonStyle(.svaram)
                    }
                }
                .padding(.top, SvaramTokens.spaceXs)
            }
        }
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
                        .font(SvaramFonts.sans(13, weight: .semibold))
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
                        .font(SvaramFonts.monoMetaStrong)
                        .foregroundStyle(isModified ? SvaramTokens.accentAmberInk : SvaramTokens.textSecondary)
                        .padding(.horizontal, SvaramTokens.spaceSm)
                        .padding(.vertical, SvaramTokens.spaceXs)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.microRadius, style: .continuous)
                                .fill(isModified ? SvaramTokens.accentAmberWash : SvaramTokens.bgSurfaceSubtle)
                        )

                    SvaramIcon(.chevronDown, size: 12)
                        .foregroundStyle(SvaramTokens.textSecondary)
                        .rotationEffect(.degrees(appState.isPromptEditorExpanded ? 180 : 0))
                        .frame(width: 24, height: 24)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .fill(SvaramTokens.bgSurfaceSubtle)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                        )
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
                .fill(SvaramTokens.bgSurfaceSubtle)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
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
                        .fill(SvaramTokens.bgSurfaceSubtle)
                )
                .overlay(
                    RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                        .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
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
                    Text("Reset to Default")
                        .font(SvaramFonts.control)
                        .foregroundStyle(SvaramTokens.textSecondary)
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
                    appState.setInstruction(appState.draftInstructionText, for: mode)
                } label: {
                    Text("Save Format")
                        .font(SvaramFonts.controlStrong)
                        .foregroundStyle(SvaramTokens.textOnAccent)
                        .padding(.horizontal, SvaramTokens.spaceMd)
                        .frame(height: 32)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .fill(SvaramTokens.accentAmber)
                        )
                }
                .buttonStyle(.svaram)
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
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }

    private func shortName(_ title: String) -> String {
        if let idx = title.firstIndex(of: "(") {
            return String(title[..<idx]).trimmingCharacters(in: .whitespaces)
        }
        return title
    }
}
