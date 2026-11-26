import SwiftUI

/// Live audio-reactive vertical capsule bars echoing Svaram's 5-bar waveform mark with amber resonance.
public struct AcousticLiveBarsView: View {
    public let levels: [CGFloat]
    public let isActive: Bool
    public var barCount: Int
    public var barWidth: CGFloat
    public var barSpacing: CGFloat
    public var maxHeight: CGFloat
    public var restingHeight: CGFloat
    public var highlightIndex: Int

    public init(
        levels: [CGFloat],
        isActive: Bool,
        barCount: Int = 8,
        barWidth: CGFloat = 5,
        barSpacing: CGFloat = 6,
        maxHeight: CGFloat = 38,
        restingHeight: CGFloat = 6,
        highlightIndex: Int = 4
    ) {
        self.levels = levels
        self.isActive = isActive
        self.barCount = barCount
        self.barWidth = barWidth
        self.barSpacing = barSpacing
        self.maxHeight = maxHeight
        self.restingHeight = restingHeight
        self.highlightIndex = highlightIndex
    }

    private static let envelopeWeights: [CGFloat] = [0.56, 0.80, 0.96, 1.0, 0.88, 0.72, 0.90, 0.60]
    private static let restingDotHeights: [CGFloat] = [5, 5, 7, 9, 6, 7, 5, 5]

    public var body: some View {
        HStack(alignment: .center, spacing: barSpacing) {
            ForEach(0..<barCount, id: \.self) { index in
                let isAmber = (index == highlightIndex)
                let height = barHeight(for: index)
                Capsule()
                    .fill(barColor(isAmber: isAmber, isActive: isActive, index: index))
                    .frame(width: barWidth, height: height)
                    .shadow(
                        color: (isActive && isAmber) ? SvaramTokens.accentAmber.opacity(0.48) : .clear,
                        radius: 6
                    )
                    .animation(.interpolatingSpring(stiffness: 290, damping: 24), value: height)
            }
        }
        .frame(height: maxHeight)
    }

    private func barHeight(for index: Int) -> CGFloat {
        guard isActive else {
            let dot = index < Self.restingDotHeights.count ? Self.restingDotHeights[index] : restingHeight
            return min(maxHeight, max(4, dot * (barWidth / 5.0)))
        }
        let sampleIdx = max(0, levels.count - barCount + index)
        let raw = sampleIdx < levels.count ? levels[sampleIdx] : 0.12
        let weight = Self.envelopeWeights[index % Self.envelopeWeights.count]
        let scaled = restingHeight + (raw * weight * (maxHeight - restingHeight))
        return min(maxHeight, max(restingHeight, scaled))
    }

    private func barColor(isAmber: Bool, isActive: Bool, index: Int) -> Color {
        if isAmber {
            return isActive ? SvaramTokens.accentAmber : SvaramTokens.accentPrimary
        }
        if !isActive {
            let edgeDistance = abs(index - (barCount / 2))
            if edgeDistance <= 1 {
                return SvaramTokens.textOnObsidianMuted
            }
            return Color(red: 0.34, green: 0.36, blue: 0.41)
        }
        return SvaramTokens.bgSurface
    }
}

/// Command-palette style popover displaying per-mode style presets cleanly without cluttering the tile face.
public struct ModePresetPopoverView: View {
    public let mode: OutputMode
    @ObservedObject public var appState: AppState
    public let onDismiss: () -> Void
    public let onCustomize: () -> Void

    public init(
        mode: OutputMode,
        appState: AppState,
        onDismiss: @escaping () -> Void,
        onCustomize: @escaping () -> Void
    ) {
        self.mode = mode
        self.appState = appState
        self.onDismiss = onDismiss
        self.onCustomize = onCustomize
    }

    public var body: some View {
        let presets = ModeStylePreset.presets(for: mode)
        let activeId = appState.selectedPresetId(for: mode)

        VStack(alignment: .leading, spacing: 6) {
            HStack {
                Text("\(mode.title.uppercased()) STYLE")
                    .font(SvaramFonts.mono(10, weight: .semibold))
                    .tracking(0.6)
                    .foregroundStyle(SvaramTokens.textMuted)
                Spacer()
                Text("1-\(presets.count)")
                    .font(SvaramFonts.mono(10, weight: .medium))
                    .foregroundStyle(SvaramTokens.accentPrimary)
            }
            .padding(.horizontal, 8)
            .padding(.top, 2)

            Divider()
                .overlay(SvaramTokens.borderSubtle)

            VStack(alignment: .leading, spacing: 3) {
                ForEach(presets) { preset in
                    let isSelected = (preset.id == activeId)
                    Button {
                        appState.selectedMode = mode
                        appState.setPreset(preset.id, for: mode)
                        onDismiss()
                    } label: {
                        HStack(alignment: .top, spacing: 10) {
                            VStack(alignment: .leading, spacing: 2) {
                                HStack(spacing: 6) {
                                    Text(shortPresetTitle(preset.title))
                                        .font(SvaramFonts.sans(12, weight: .semibold))
                                        .foregroundStyle(isSelected ? SvaramTokens.accentAmberInk : SvaramTokens.textPrimary)

                                    if !preset.badge.isEmpty {
                                        Text(preset.badge)
                                            .font(SvaramFonts.mono(9.5, weight: .medium))
                                            .foregroundStyle(isSelected ? SvaramTokens.accentAmberInk : SvaramTokens.textMuted)
                                            .padding(.horizontal, 6)
                                            .padding(.vertical, 1.5)
                                            .background(
                                                RoundedRectangle(cornerRadius: 4, style: .continuous)
                                                    .fill(isSelected ? Color(red: 0.992, green: 0.902, blue: 0.541) : SvaramTokens.bgSurfaceRaised)
                                            )
                                    }
                                }

                                Text(preset.subtitle)
                                    .font(SvaramFonts.sans(10.5, weight: .regular))
                                    .foregroundStyle(isSelected ? SvaramTokens.accentAmberInk.opacity(0.85) : SvaramTokens.textSecondary)
                                    .lineLimit(2)
                                    .fixedSize(horizontal: false, vertical: true)
                            }
                            Spacer(minLength: 6)
                            if isSelected {
                                SvaramIcon(.check, size: 12, lineWidth: 2.2)
                                    .foregroundStyle(SvaramTokens.accentAmberInk)
                                    .padding(.top, 2)
                            }
                        }
                        .padding(.horizontal, 9)
                        .padding(.vertical, 7)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .background(
                            RoundedRectangle(cornerRadius: 9, style: .continuous)
                                .fill(isSelected ? SvaramTokens.accentAmberWash : Color.clear)
                        )
                    }
                    .buttonStyle(.plain)
                }
            }

            Divider()
                .overlay(SvaramTokens.borderSubtle)

            Button {
                appState.selectedMode = mode
                appState.editingMode = mode
                appState.draftInstructionText = appState.instruction(for: mode)
                appState.isPromptEditorExpanded = true
                onCustomize()
            } label: {
                HStack {
                    Text("Edit prompt instructions")
                        .font(SvaramFonts.sans(11, weight: .regular))
                        .foregroundStyle(SvaramTokens.textMuted)
                    Spacer()
                    Text("Customize →")
                        .font(SvaramFonts.sans(11, weight: .semibold))
                        .foregroundStyle(SvaramTokens.accentPrimary)
                }
                .padding(.horizontal, 8)
                .padding(.vertical, 4)
            }
            .buttonStyle(.plain)
        }
        .padding(10)
        .frame(width: 300)
        .background(SvaramTokens.bgSurface)
    }

    private func shortPresetTitle(_ full: String) -> String {
        if let parenIdx = full.firstIndex(of: "(") {
            return String(full[..<parenIdx]).trimmingCharacters(in: .whitespaces)
        }
        return full
    }
}

/// Single-row output mode button with optional split chevron popover trigger for preset selection.
public struct OutputModeMatrixTile: View {
    public let mode: OutputMode
    public let isSelected: Bool
    @ObservedObject public var appState: AppState
    public let onSelectMode: () -> Void
    public let onNavigateToPreferences: () -> Void

    public init(
        mode: OutputMode,
        isSelected: Bool,
        appState: AppState,
        onSelectMode: @escaping () -> Void,
        onNavigateToPreferences: @escaping () -> Void
    ) {
        self.mode = mode
        self.isSelected = isSelected
        self.appState = appState
        self.onSelectMode = onSelectMode
        self.onNavigateToPreferences = onNavigateToPreferences
    }

    public var body: some View {
        HStack(spacing: 4) {
            Button(action: onSelectMode) {
                HStack(spacing: 7) {
                    SvaramIcon(.named(mode.svaramIconName), size: 14, lineWidth: 1.85)
                        .foregroundStyle(isSelected ? SvaramTokens.accentAmber : SvaramTokens.textSecondary)

                    Text(mode.title)
                        .font(SvaramFonts.sans(12, weight: isSelected ? .semibold : .medium))
                        .foregroundStyle(isSelected ? SvaramTokens.bgSurface : SvaramTokens.textPrimary)
                        .lineLimit(1)

                    Spacer(minLength: 0)
                }
                .padding(.leading, 10)
                .padding(.vertical, 8.5)
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)

            if mode.hasSubPresets {
                Button {
                    appState.activePresetPopoverMode = (appState.activePresetPopoverMode == mode) ? nil : mode
                } label: {
                    SvaramIcon(.chevronDown, size: 12, lineWidth: 2.0)
                        .foregroundStyle(isSelected ? SvaramTokens.accentAmber : SvaramTokens.textMuted)
                        .frame(width: 24, height: 24)
                        .background(
                            RoundedRectangle(cornerRadius: 7, style: .continuous)
                                .fill(isSelected ? SvaramTokens.bgObsidianControl : SvaramTokens.bgSurfaceRaised.opacity(0.65))
                        )
                }
                .buttonStyle(.plain)
                .padding(.trailing, 5)
                .help("Choose \(mode.title) preset style")
                .popover(
                    isPresented: Binding(
                        get: { appState.activePresetPopoverMode == mode },
                        set: { if !$0 && appState.activePresetPopoverMode == mode { appState.activePresetPopoverMode = nil } }
                    ),
                    arrowEdge: .bottom
                ) {
                    ModePresetPopoverView(
                        mode: mode,
                        appState: appState,
                        onDismiss: { appState.activePresetPopoverMode = nil },
                        onCustomize: {
                            appState.activePresetPopoverMode = nil
                            onNavigateToPreferences()
                        }
                    )
                }
            } else {
                Spacer(minLength: 6)
            }
        }
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .fill(isSelected ? SvaramTokens.textPrimary : SvaramTokens.bgSurfaceSubtle)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .strokeBorder(isSelected ? SvaramTokens.textPrimary : SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }
}
