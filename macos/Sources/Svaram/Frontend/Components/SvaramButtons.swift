import SwiftUI
import SvaramDesign

/// Button faces shared by every screen. Pair them with `.buttonStyle(.svaram ...)` for hover, press and focus.
public enum SvaramButtonKind: Sendable {
    /// Amber: start or finish capture. Use once per screen.
    case capture
    /// Ink: the main non-capture action (Enhance, Check Connection).
    case primary
    /// Surface with a hairline: everything else (Copy, Format, Delete).
    case secondary

    /// The hover tone that matches this face.
    public var tone: SvaramButtonStyle.Tone {
        self == .primary ? .inverse : .surface
    }
}

public struct SvaramButtonLabel: View {
    let title: String
    let icon: SvaramIconName?
    let kind: SvaramButtonKind

    public init(_ title: String, icon: SvaramIconName? = nil, kind: SvaramButtonKind = .secondary) {
        self.title = title
        self.icon = icon
        self.kind = kind
    }

    public var body: some View {
        HStack(spacing: 6) {
            if let icon {
                SvaramIcon(icon, size: SvaramTokens.iconSizeSmall)
            }
            Text(title)
                .font(kind == .secondary ? SvaramFonts.control : SvaramFonts.controlStrong)
                .lineLimit(1)
        }
        .foregroundStyle(foreground)
        .padding(.horizontal, SvaramTokens.spaceMd)
        .frame(height: 32)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                .fill(background)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                .strokeBorder(kind == .secondary ? SvaramTokens.borderStrong : Color.clear, lineWidth: 1)
        )
        .contentShape(Rectangle())
    }

    private var foreground: Color {
        switch kind {
        case .capture: return SvaramTokens.textOnAccent
        case .primary: return SvaramTokens.textOnSelected
        case .secondary: return SvaramTokens.textPrimary
        }
    }

    private var background: Color {
        switch kind {
        case .capture: return SvaramTokens.accentBase
        case .primary: return SvaramTokens.bgSelected
        case .secondary: return SvaramTokens.bgSurface
        }
    }
}
