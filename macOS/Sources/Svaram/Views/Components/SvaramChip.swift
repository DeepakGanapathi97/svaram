import SwiftUI

/// SvaramChip is a semantic chip component used for modes, presets, and tags.
/// Enforces accessibility labels per UX-09 and design tokens per UI/UX §4.
public struct SvaramChip: View {
    public let title: String
    public var iconName: String?
    public var isSelected: Bool
    public var accessibilityHint: String?
    public var action: () -> Void

    public init(
        title: String,
        iconName: String? = nil,
        isSelected: Bool = false,
        accessibilityHint: String? = nil,
        action: @escaping () -> Void
    ) {
        self.title = title
        self.iconName = iconName
        self.isSelected = isSelected
        self.accessibilityHint = accessibilityHint
        self.action = action
    }

    public var body: some View {
        Button(action: action) {
            HStack(spacing: 5) {
                if let iconName = iconName {
                    Image(systemName: iconName)
                        .font(.system(size: 11, weight: isSelected ? .semibold : .regular))
                }
                Text(title)
                    .font(.system(size: 12, weight: isSelected ? .semibold : .medium))
            }
            .padding(.horizontal, 10)
            .padding(.vertical, 6)
            .background(
                isSelected ? SvaramTheme.accentFill : SvaramTheme.surfaceRaisedBg,
                in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
            )
            .foregroundStyle(isSelected ? SvaramTheme.accentOnFill : SvaramTheme.textSecondary)
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
                    .strokeBorder(isSelected ? Color.clear : SvaramTheme.borderSubtle, lineWidth: 1)
            )
        }
        .buttonStyle(.plain)
        .accessibilityElement(children: .combine)
        .accessibilityLabel(Text(title))
        .accessibilityValue(isSelected ? Text("Selected") : Text("Not selected"))
        .accessibilityHint(accessibilityHint != nil ? Text(accessibilityHint!) : Text("Selects \(title)"))
    }
}
