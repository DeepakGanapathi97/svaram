import SwiftUI
import SvaramModels
import SvaramDesign

/// Tactile physical keycap strip used by the shortcut recorder and hints.
public struct SvaramKeycapStrip: View {
    public let labels: [String]
    public var accented: Bool

    public init(labels: [String], accented: Bool = false) {
        self.labels = labels
        self.accented = accented
    }

    public var body: some View {
        HStack(spacing: 4) {
            ForEach(Array(labels.enumerated()), id: \.offset) { index, label in
                if index > 0 {
                    Text("+")
                        .font(SvaramFonts.caption)
                        .foregroundStyle(accented ? SvaramTokens.accentInk : SvaramTokens.textMuted)
                }
                Text(label)
                    .font(SvaramFonts.controlStrong.monospacedDigit())
                    .foregroundStyle(accented ? SvaramTokens.accentInk : SvaramTokens.textPrimary)
                    .padding(.horizontal, 7)
                    .frame(height: 22)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.microRadius, style: .continuous)
                            .fill(accented ? SvaramTokens.accentWashStrong : SvaramTokens.bgSurface)
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: SvaramTokens.microRadius, style: .continuous)
                            .strokeBorder(accented ? SvaramTokens.accentStrong : SvaramTokens.borderStrong, lineWidth: 1)
                    )
            }
        }
    }
}

/// Interactive inline hotkey recorder pill with live capture preview, clear control,
/// validation banner, and clickable suggested preset chips.
public struct ShortcutRecorderView: View {
    public let activeKeyCapLabels: [String]
    public let selectedPreset: HotkeyOption
    public let isUsingCustomHotkey: Bool
    public let isRecording: Bool
    public let liveRecordingKeys: [String]
    public let recordingError: String?
    public let showSavedFeedback: Bool
    public var compact: Bool = false
    public let onStartRecording: () -> Void
    public let onCancelRecording: () -> Void
    public let onClearCustomHotkey: () -> Void
    public let onSelectPreset: (HotkeyOption) -> Void

    @State private var isHovered: Bool = false
    @State private var pulseExpanded: Bool = false

    public init(
        activeKeyCapLabels: [String],
        selectedPreset: HotkeyOption,
        isUsingCustomHotkey: Bool,
        isRecording: Bool,
        liveRecordingKeys: [String],
        recordingError: String?,
        showSavedFeedback: Bool,
        compact: Bool = false,
        onStartRecording: @escaping () -> Void,
        onCancelRecording: @escaping () -> Void,
        onClearCustomHotkey: @escaping () -> Void,
        onSelectPreset: @escaping (HotkeyOption) -> Void
    ) {
        self.activeKeyCapLabels = activeKeyCapLabels
        self.selectedPreset = selectedPreset
        self.isUsingCustomHotkey = isUsingCustomHotkey
        self.isRecording = isRecording
        self.liveRecordingKeys = liveRecordingKeys
        self.recordingError = recordingError
        self.showSavedFeedback = showSavedFeedback
        self.compact = compact
        self.onStartRecording = onStartRecording
        self.onCancelRecording = onCancelRecording
        self.onClearCustomHotkey = onClearCustomHotkey
        self.onSelectPreset = onSelectPreset
    }

    public var body: some View {
        VStack(alignment: compact ? .trailing : .leading, spacing: compact ? 6 : SvaramTokens.spaceSm) {
            HStack(spacing: 6) {
                Button {
                    if isRecording {
                        onCancelRecording()
                    } else {
                        onStartRecording()
                    }
                } label: {
                    HStack(spacing: compact ? SvaramTokens.spaceSm : SvaramTokens.spaceMd) {
                        if isRecording {
                            HStack(spacing: SvaramTokens.spaceSm) {
                                Circle()
                                    .fill(SvaramTokens.accentBase)
                                    .frame(width: 7, height: 7)
                                    .opacity(pulseExpanded ? 0.38 : 1.0)
                                    .onAppear {
                                        withAnimation(.easeInOut(duration: 0.75).repeatForever(autoreverses: true)) {
                                            pulseExpanded = true
                                        }
                                    }
                                    .onDisappear { pulseExpanded = false }

                                if !liveRecordingKeys.isEmpty {
                                    SvaramKeycapStrip(labels: liveRecordingKeys, accented: true)
                                } else {
                                    Text(compact ? "Press key or chord" : "Press a key or combination")
                                        .font(SvaramFonts.controlStrong)
                                        .foregroundStyle(SvaramTokens.accentInk)
                                }
                            }
                        } else {
                            SvaramKeycapStrip(labels: activeKeyCapLabels, accented: false)
                        }

                        if !compact {
                            Spacer(minLength: SvaramTokens.spaceSm)
                        }

                        trailingStatus
                    }
                    .padding(.horizontal, SvaramTokens.spaceMd)
                    .frame(minWidth: compact ? 200 : nil, minHeight: compact ? 34 : 38)
                    .frame(maxWidth: compact ? nil : .infinity, alignment: .leading)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                            .fill(pillBackground)
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                            .strokeBorder(pillBorder, lineWidth: isRecording ? 1.5 : 1)
                    )
                }
                .buttonStyle(.plain)
                .onHover { hovered in isHovered = hovered }
                .help("Click to press any key or chord for dictation")

                if isUsingCustomHotkey && !isRecording {
                    Button(action: onClearCustomHotkey) {
                        SvaramIcon(.close, size: SvaramTokens.iconSizeSmall)
                            .foregroundStyle(SvaramTokens.textSecondary)
                            .frame(width: compact ? 28 : 32, height: compact ? 28 : 32)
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
                    .help("Reset to preset shortcut")
                }
            }

            if let error = recordingError, !error.isEmpty {
                HStack(alignment: .top, spacing: 6) {
                    SvaramIcon(.circleAlert, size: 13)
                        .foregroundStyle(SvaramTokens.statusErrorInk)
                        .padding(.top, 1)
                    Text(error)
                        .font(SvaramFonts.caption)
                        .foregroundStyle(SvaramTokens.statusErrorInk)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }

            suggestionsRow
        }
        .animation(SvaramMotion.easeOut(SvaramMotion.fastDuration), value: isRecording)
        .onDisappear {
            if isRecording {
                onCancelRecording()
            }
        }
    }

    @ViewBuilder
    private var trailingStatus: some View {
        if isRecording {
            Text("Esc")
                .font(SvaramFonts.caption)
                .foregroundStyle(SvaramTokens.accentInk)
        } else if showSavedFeedback {
            HStack(spacing: 4) {
                SvaramIcon(.check, size: 13)
                Text("Saved")
                    .font(SvaramFonts.captionStrong)
            }
            .foregroundStyle(SvaramTokens.statusSuccessInk)
        } else {
            HStack(spacing: 5) {
                SvaramIcon(.keyboard, size: 13)
                if !compact {
                    Text("Click to record")
                        .font(SvaramFonts.caption)
                }
            }
            .foregroundStyle(SvaramTokens.textMuted)
        }
    }

    private var suggestionsRow: some View {
        HStack(spacing: 6) {
            Text("Suggested")
                .font(SvaramFonts.caption)
                .foregroundStyle(SvaramTokens.textMuted)

            ForEach(HotkeyOption.allCases) { option in
                let isSelected = !isUsingCustomHotkey && selectedPreset == option
                Button {
                    onSelectPreset(option)
                } label: {
                    HotkeyChipLabel(option, compact: true)
                        .font(isSelected ? SvaramFonts.captionStrong : SvaramFonts.caption)
                        .foregroundStyle(isSelected ? SvaramTokens.textPrimary : SvaramTokens.textSecondary)
                        .padding(.horizontal, SvaramTokens.spaceSm)
                        .frame(height: 24)
                        .background(
                            RoundedRectangle(cornerRadius: 6, style: .continuous)
                                .fill(isSelected ? SvaramTokens.bgRaised : Color.clear)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: 6, style: .continuous)
                                .strokeBorder(isSelected ? SvaramTokens.borderHairline : Color.clear, lineWidth: 1)
                        )
                }
                .buttonStyle(.plain)
                .help("Use \(option.displayName)")
            }
        }
    }

    private var pillBackground: Color {
        if isRecording {
            return SvaramTokens.accentWash
        }
        return isHovered ? SvaramTokens.bgRaised : SvaramTokens.bgInset
    }

    private var pillBorder: Color {
        if isRecording {
            return SvaramTokens.accentStrong
        }
        return isHovered ? SvaramTokens.accentRing : SvaramTokens.borderStrong
    }
}
