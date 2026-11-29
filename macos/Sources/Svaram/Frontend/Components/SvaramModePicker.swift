import SwiftUI
import SvaramModels
import SvaramDesign

/// One segment inside a `SvaramSegmentedTrack`: neutral raised track, selected segment on the surface color.
public struct SvaramSegmentLabel: View {
    let title: String
    let icon: SvaramIconName?
    let isSelected: Bool
    let trailingChevron: Bool

    public init(_ title: String, icon: SvaramIconName? = nil, isSelected: Bool, trailingChevron: Bool = false) {
        self.title = title
        self.icon = icon
        self.isSelected = isSelected
        self.trailingChevron = trailingChevron
    }

    public var body: some View {
        HStack(spacing: 6) {
            if let icon {
                SvaramIcon(icon, size: SvaramTokens.iconSizeSmall)
            }
            Text(title)
                .font(isSelected ? SvaramFonts.controlStrong : SvaramFonts.control)
                .lineLimit(1)
                .fixedSize()
            if trailingChevron {
                SvaramIcon(.chevronDown, size: 12)
            }
        }
        .foregroundStyle(isSelected ? SvaramTokens.textPrimary : SvaramTokens.textSecondary)
        .padding(.horizontal, SvaramTokens.spaceMd)
        .frame(height: 28)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius - 2, style: .continuous)
                .fill(isSelected ? SvaramTokens.bgSurface : Color.clear)
                .shadow(color: isSelected ? Color.black.opacity(0.06) : .clear, radius: 1, y: 1)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius - 2, style: .continuous)
                .strokeBorder(isSelected ? SvaramTokens.borderHairline : Color.clear, lineWidth: 1)
        )
        .contentShape(Rectangle())
    }
}

/// The raised track that holds segments.
public struct SvaramSegmentedTrack<Content: View>: View {
    let content: Content

    public init(@ViewBuilder content: () -> Content) {
        self.content = content()
    }

    public var body: some View {
        HStack(spacing: 2) { content }
            .padding(2)
            .background(
                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                    .fill(SvaramTokens.bgRaised)
            )
    }
}

/// Mode picker shared by Studio, Transcripts and Preferences: Smart, Direct, Polish and Prompt up front,
/// Key Points, Formal, Short and Long under More, and the mode's style presets in a Style menu.
public struct SvaramModePicker: View {
    @Binding var selection: OutputMode
    let selectedPresetId: String?
    let onSelectPreset: ((String) -> Void)?
    let disabled: Bool

    /// - Parameters:
    ///   - selectedPresetId: the selected style for `selection`; pass `nil` to hide the Style menu.
    ///   - onSelectPreset: called with a preset id from the Style menu.
    public init(
        selection: Binding<OutputMode>,
        selectedPresetId: String? = nil,
        onSelectPreset: ((String) -> Void)? = nil,
        disabled: Bool = false
    ) {
        self._selection = selection
        self.selectedPresetId = selectedPresetId
        self.onSelectPreset = onSelectPreset
        self.disabled = disabled
    }

    public var body: some View {
        // Side by side when there is room; Style drops to its own line in narrow columns.
        ViewThatFits(in: .horizontal) {
            HStack(spacing: SvaramTokens.spaceSm) {
                modeTrack
                styleMenu
            }
            VStack(alignment: .leading, spacing: SvaramTokens.spaceSm) {
                modeTrack
                styleMenu
            }
        }
        .disabled(disabled)
    }

    private var modeTrack: some View {
            SvaramSegmentedTrack {
                ForEach(OutputMode.primaryPickerModes) { mode in
                    Button {
                        selection = mode
                    } label: {
                        SvaramSegmentLabel(mode.shortLabel, icon: .named(mode.svaramIconName), isSelected: selection == mode)
                    }
                    .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius - 2)))
                    .help(mode.title)
                }
                moreMenu
            }
            .fixedSize()
    }

    private var moreMenu: some View {
        let isMoreSelected = OutputMode.morePickerModes.contains(selection)
        return Menu {
            ForEach(OutputMode.morePickerModes) { mode in
                Button {
                    selection = mode
                } label: {
                    if selection == mode {
                        Label(mode.title, systemImage: "checkmark")
                    } else {
                        Text(mode.title)
                    }
                }
            }
        } label: {
            SvaramSegmentLabel(
                isMoreSelected ? selection.shortLabel : "More",
                icon: isMoreSelected ? .named(selection.svaramIconName) : nil,
                isSelected: isMoreSelected,
                trailingChevron: true
            )
        }
        .menuStyle(.button)
        .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius - 2)))
        .menuIndicator(.hidden)
        .fixedSize()
        .help("More modes")
    }

    /// "Adaptive Spec (Goal • Constraints • Done)" reads as "Adaptive Spec" in the menu.
    static func shortTitle(_ title: String) -> String {
        title.components(separatedBy: " (").first?.trimmingCharacters(in: .whitespaces) ?? title
    }

    @ViewBuilder
    private var styleMenu: some View {
        let presets = ModeStylePreset.presets(for: selection)
        if let selectedPresetId, let onSelectPreset, presets.count > 1 {
            let current = presets.first(where: { $0.id == selectedPresetId }) ?? presets[0]
            Menu {
                ForEach(presets) { preset in
                    Button {
                        onSelectPreset(preset.id)
                    } label: {
                        if preset.id == current.id {
                            Label(Self.shortTitle(preset.title), systemImage: "checkmark")
                        } else {
                            Text(Self.shortTitle(preset.title))
                        }
                    }
                }
            } label: {
                HStack(spacing: 6) {
                    Text("Style")
                        .foregroundStyle(SvaramTokens.textMuted)
                    Text(Self.shortTitle(current.title))
                        .foregroundStyle(SvaramTokens.textPrimary)
                    SvaramIcon(.chevronDown, size: 12)
                        .foregroundStyle(SvaramTokens.textSecondary)
                }
                .font(SvaramFonts.control)
                .padding(.horizontal, SvaramTokens.spaceMd)
                .frame(height: 32)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
                )
                .contentShape(Rectangle())
            }
            .menuStyle(.button)
            .buttonStyle(.svaram)
            .menuIndicator(.hidden)
            .fixedSize()
            .help("Style for \(selection.title)")
        }
    }
}
