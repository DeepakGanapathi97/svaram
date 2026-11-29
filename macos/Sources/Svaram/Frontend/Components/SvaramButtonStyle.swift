import SwiftUI
import SvaramDesign

/// Shared interaction states for every custom-drawn Svaram button: a hover surface step,
/// a small press scale, and a visible keyboard focus ring. Labels keep drawing their own
/// fills and borders; this style only layers state on top in the same shape.
public struct SvaramButtonStyle: ButtonStyle {
    public enum Shape: Equatable, Sendable {
        /// Rounded rectangle matching the label background radius.
        case rounded(CGFloat)
        case circle
        /// Text or bare icon with no background: hover dims the label instead of filling.
        case text
    }

    /// What the label paints underneath, which decides the hover tint.
    public enum Tone: Equatable, Sendable {
        /// Surface-colored controls: tint follows the theme's primary text.
        case surface
        /// Ink-filled primary controls, the inverse of the surface in both themes.
        case inverse
        /// Controls on the always-dark floating pill.
        case hud
    }

    public static let pressedScale: CGFloat = 0.98
    public static let focusRingWidth: CGFloat = 2
    public static let textHoverOpacity: Double = 0.72

    public let shape: Shape
    public let tone: Tone

    public init(_ shape: Shape = .rounded(SvaramTokens.compactRadius), tone: Tone = .surface) {
        self.shape = shape
        self.tone = tone
    }

    /// Hover tint layered over the label; `nil` for text buttons, which dim instead.
    public var hoverTint: Color? {
        guard shape != .text else { return nil }
        switch tone {
        case .surface: return SvaramTokens.textPrimary.opacity(0.05)
        case .inverse: return SvaramTokens.bgSurface.opacity(0.14)
        case .hud: return Color.white.opacity(0.10)
        }
    }

    public func makeBody(configuration: Configuration) -> some View {
        SvaramButtonStyleBody(configuration: configuration, style: self)
    }
}

/// Hover state holder. `@State` is a macro on the current SDK and the Command Line Tools
/// toolchain ships no SwiftUI macro plugin, so local view state uses `@StateObject`.
@MainActor
private final class SvaramHoverState: ObservableObject {
    @Published var isHovered = false
}

private struct SvaramButtonStyleBody: View {
    let configuration: ButtonStyleConfiguration
    let style: SvaramButtonStyle

    @StateObject private var hover = SvaramHoverState()
    @Environment(\.isFocused) private var isFocused
    @Environment(\.isEnabled) private var isEnabled

    private var isHovered: Bool { hover.isHovered }

    var body: some View {
        configuration.label
            .opacity(style.shape == .text && isHovered && isEnabled ? SvaramButtonStyle.textHoverOpacity : 1)
            .overlay {
                if let tint = style.hoverTint, isHovered, isEnabled {
                    shapeView.fill(tint).allowsHitTesting(false)
                }
            }
            .overlay {
                if isFocused {
                    shapeView
                        .stroke(SvaramTokens.accentPrimary.opacity(0.5), lineWidth: SvaramButtonStyle.focusRingWidth)
                        .padding(-SvaramButtonStyle.focusRingWidth)
                        .allowsHitTesting(false)
                }
            }
            .scaleEffect(configuration.isPressed && isEnabled ? SvaramButtonStyle.pressedScale : 1)
            .animation(SvaramMotion.easeOut(SvaramMotion.fastDuration), value: isHovered)
            .animation(SvaramMotion.easeOut(SvaramMotion.fastDuration), value: configuration.isPressed)
            .onHover { hover.isHovered = $0 }
    }

    private var shapeView: AnyShape {
        switch style.shape {
        case .rounded(let radius):
            return AnyShape(RoundedRectangle(cornerRadius: radius, style: .continuous))
        case .circle:
            return AnyShape(Circle())
        case .text:
            return AnyShape(RoundedRectangle(cornerRadius: SvaramTokens.microRadius, style: .continuous))
        }
    }
}

public extension ButtonStyle where Self == SvaramButtonStyle {
    /// Default Svaram control: compact radius on a light surface.
    static var svaram: SvaramButtonStyle { SvaramButtonStyle() }

    static func svaram(_ shape: SvaramButtonStyle.Shape, tone: SvaramButtonStyle.Tone = .surface) -> SvaramButtonStyle {
        SvaramButtonStyle(shape, tone: tone)
    }
}
