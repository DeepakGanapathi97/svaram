import SwiftUI
import SvaramModels
import SvaramDesign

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
                    .animation(SvaramMotion.easeOut(SvaramMotion.fastDuration), value: height)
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
            return SvaramTokens.bgObsidianMuted
        }
        return SvaramTokens.textOnObsidian
    }
}

/// Command-palette style popover displaying per-mode style presets cleanly without cluttering the tile face.
public struct ModePresetPopoverView: View {
    public let mode: OutputMode
    public let selectedPresetId: String
    public let onSelectPreset: (String) -> Void
    public let onCustomize: () -> Void

    public init(
        mode: OutputMode,
        selectedPresetId: String,
        onSelectPreset: @escaping (String) -> Void,
        onCustomize: @escaping () -> Void
    ) {
        self.mode = mode
        self.selectedPresetId = selectedPresetId
        self.onSelectPreset = onSelectPreset
        self.onCustomize = onCustomize
    }

    public var body: some View {
        let presets = ModeStylePreset.presets(for: mode)

        VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
            HStack {
                Text("\(mode.title) styles")
                    .font(SvaramFonts.captionStrong)
                    .foregroundStyle(SvaramTokens.textMuted)
                Spacer()
                Text("1–\(presets.count)")
                    .font(SvaramFonts.monoMetaStrong)
                    .foregroundStyle(SvaramTokens.accentAmberInk)
            }
            .padding(.horizontal, SvaramTokens.spaceSm)
            .padding(.top, SvaramTokens.spaceXs)

            Divider()
                .overlay(SvaramTokens.borderSubtle)

            VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                ForEach(presets) { preset in
                    let isSelected = (preset.id == selectedPresetId)
                    Button {
                        onSelectPreset(preset.id)
                    } label: {
                        HStack(alignment: .top, spacing: SvaramTokens.spaceSm) {
                            VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                                HStack(spacing: SvaramTokens.spaceSm) {
                                    Text(shortPresetTitle(preset.title))
                                        .font(SvaramFonts.controlStrong)
                                        .foregroundStyle(isSelected ? SvaramTokens.accentAmberInk : SvaramTokens.textPrimary)

                                    if !preset.badge.isEmpty {
                                        Text(preset.badge)
                                            .font(SvaramFonts.monoMeta)
                                            .foregroundStyle(isSelected ? SvaramTokens.accentAmberInk : SvaramTokens.textMuted)
                                            .padding(.horizontal, SvaramTokens.spaceSm)
                                            .padding(.vertical, 2)
                                            .background(
                                                RoundedRectangle(cornerRadius: SvaramTokens.microRadius, style: .continuous)
                                                    .fill(isSelected ? SvaramTokens.accentAmberWashStrong : SvaramTokens.bgSurfaceRaised)
                                            )
                                    }
                                }

                                Text(preset.subtitle)
                                    .font(SvaramFonts.caption)
                                    .foregroundStyle(isSelected ? SvaramTokens.accentAmberInk.opacity(0.9) : SvaramTokens.textSecondary)
                                    .lineLimit(2)
                                    .fixedSize(horizontal: false, vertical: true)
                            }
                            Spacer(minLength: SvaramTokens.spaceSm)
                            if isSelected {
                                SvaramIcon(.check, size: 14)
                                    .foregroundStyle(SvaramTokens.accentAmberInk)
                                    .padding(.top, 2)
                            }
                        }
                        .padding(SvaramTokens.spaceSm)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .fill(isSelected ? SvaramTokens.accentAmberWash : Color.clear)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .strokeBorder(isSelected ? SvaramTokens.accentPrimary.opacity(0.35) : Color.clear, lineWidth: 1)
                        )
                    }
                    .buttonStyle(.svaram)
                }
            }

            Divider()
                .overlay(SvaramTokens.borderSubtle)

            Button(action: onCustomize) {
                HStack(spacing: SvaramTokens.spaceSm) {
                    Text("Edit prompt instructions")
                        .font(SvaramFonts.caption)
                        .foregroundStyle(SvaramTokens.textMuted)
                    Spacer()
                    HStack(spacing: SvaramTokens.spaceXs) {
                        Text("Customize")
                            .font(SvaramFonts.captionStrong)
                        SvaramIcon(.external, size: 12)
                    }
                    .foregroundStyle(SvaramTokens.accentAmberInk)
                }
                .padding(.horizontal, SvaramTokens.spaceSm)
                .padding(.vertical, SvaramTokens.spaceXs)
            }
            .buttonStyle(.svaram(.text))
        }
        .padding(SvaramTokens.spaceMd)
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
    public let activePresetId: String
    @Binding public var activePopoverMode: OutputMode?
    public let onSelectMode: () -> Void
    public let onSelectPreset: (String) -> Void
    public let onCustomize: () -> Void

    public init(
        mode: OutputMode,
        isSelected: Bool,
        activePresetId: String,
        activePopoverMode: Binding<OutputMode?>,
        onSelectMode: @escaping () -> Void,
        onSelectPreset: @escaping (String) -> Void,
        onCustomize: @escaping () -> Void
    ) {
        self.mode = mode
        self.isSelected = isSelected
        self.activePresetId = activePresetId
        self._activePopoverMode = activePopoverMode
        self.onSelectMode = onSelectMode
        self.onSelectPreset = onSelectPreset
        self.onCustomize = onCustomize
    }

    public var body: some View {
        HStack(spacing: SvaramTokens.spaceXs) {
            Button(action: onSelectMode) {
                HStack(spacing: SvaramTokens.spaceSm) {
                    SvaramIcon(.named(mode.svaramIconName), size: 14)
                        .foregroundStyle(isSelected ? SvaramTokens.accentAmberInk : SvaramTokens.textSecondary)

                    Text(mode.title)
                        .font(isSelected ? SvaramFonts.controlStrong : SvaramFonts.control)
                        .foregroundStyle(SvaramTokens.textPrimary)
                        .lineLimit(1)

                    Spacer(minLength: 0)
                }
                .padding(.leading, SvaramTokens.spaceMd)
                .frame(maxHeight: .infinity)
                .contentShape(Rectangle())
            }
            .buttonStyle(.svaram(.text))

            if mode.hasSubPresets {
                Button {
                    activePopoverMode = (activePopoverMode == mode) ? nil : mode
                } label: {
                    SvaramIcon(.chevronDown, size: 12)
                        .foregroundStyle(isSelected ? SvaramTokens.accentAmberInk : SvaramTokens.textMuted)
                        .frame(width: 24, height: 24)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .fill(isSelected ? SvaramTokens.bgSurface : SvaramTokens.bgSurfaceRaised)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .strokeBorder(isSelected ? SvaramTokens.borderStrong : Color.clear, lineWidth: 1)
                        )
                }
                .buttonStyle(.svaram)
                .padding(.trailing, SvaramTokens.spaceXs)
                .help("Choose \(mode.title) preset style")
                .popover(
                    isPresented: Binding(
                        get: { activePopoverMode == mode },
                        set: { if !$0 && activePopoverMode == mode { activePopoverMode = nil } }
                    ),
                    arrowEdge: .bottom
                ) {
                    ModePresetPopoverView(
                        mode: mode,
                        selectedPresetId: activePresetId,
                        onSelectPreset: { presetId in
                            onSelectPreset(presetId)
                            activePopoverMode = nil
                        },
                        onCustomize: {
                            activePopoverMode = nil
                            onCustomize()
                        }
                    )
                }
            } else {
                Spacer(minLength: SvaramTokens.spaceSm)
            }
        }
        .frame(height: 36)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .fill(isSelected ? SvaramTokens.bgSurfaceRaised : SvaramTokens.bgSurfaceSubtle)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .strokeBorder(isSelected ? SvaramTokens.accentPrimary.opacity(0.55) : SvaramTokens.borderSubtle, lineWidth: isSelected ? 1.25 : 1)
        )
    }
}
