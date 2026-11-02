import SwiftUI
import AppKit

/// SvaramTheme defines the semantic design system colors, typography, and layout metrics.
/// Backed by SvaramTokens and fully dynamic for macOS system light and dark modes per UI/UX §4.
public enum SvaramTheme {
    // MARK: - Dynamic Semantic Colors
    public static var canvasBg: Color { SvaramTokens.Colors.bgCanvas }
    public static var surfaceBg: Color { SvaramTokens.Colors.bgSurface }
    public static var surfaceRaisedBg: Color { SvaramTokens.Colors.bgSurfaceRaised }
    public static var borderSubtle: Color { SvaramTokens.Colors.borderSubtle }
    public static var borderStrong: Color { SvaramTokens.Colors.borderStrong }
    public static var textPrimary: Color { SvaramTokens.Colors.textPrimary }
    public static var textSecondary: Color { SvaramTokens.Colors.textSecondary }
    public static var textMuted: Color { SvaramTokens.Colors.textMuted }
    public static var accentFill: Color { SvaramTokens.Colors.accentFill }
    public static var accentOnFill: Color { SvaramTokens.Colors.accentOnFill }
    public static var accentText: Color { SvaramTokens.Colors.accentText }
    public static var accentSecondary: Color { SvaramTokens.Colors.accentSecondary }
    public static var statusLive: Color { SvaramTokens.Colors.statusLive }
    public static var statusSuccess: Color { SvaramTokens.Colors.statusSuccess }
    public static var statusError: Color { SvaramTokens.Colors.statusError }
    public static var statusWarning: Color { SvaramTokens.Colors.statusWarning }
    public static var pillBg: Color { SvaramTokens.Colors.pillBg }
    public static var focusRing: Color { SvaramTokens.Colors.focusRing }
    public static var accentSubtle: Color { SvaramTokens.Colors.accentFill.opacity(0.12) }
    public static var accentBorder: Color { SvaramTokens.Colors.accentFill.opacity(0.24) }
    public static var textSubtle: Color { SvaramTokens.Colors.textMuted.opacity(0.8) }

    // MARK: - Semantic Typography Helpers
    public static func fontSerif(size: CGFloat, weight: Font.Weight = .regular) -> Font {
        SvaramFont.display(size: size)
    }
    public static func fontSans(size: CGFloat, weight: Font.Weight = .regular) -> Font {
        SvaramFont.body(size: size, weight: weight)
    }
    public static func fontMono(size: CGFloat, weight: Font.Weight = .regular) -> Font {
        SvaramFont.mono(size: size, weight: weight)
    }

    // MARK: - Radii
    public static let controlRadius: CGFloat = SvaramTokens.Radius.control
    public static let cardRadius: CGFloat = SvaramTokens.Radius.card
    public static let sheetRadius: CGFloat = SvaramTokens.Radius.sheet
    public static let pillRadius: CGFloat = SvaramTokens.Radius.pill

    // MARK: - Spacing
    public static let space3xs: CGFloat = SvaramTokens.Spacing.space3xs
    public static let space2xs: CGFloat = SvaramTokens.Spacing.space2xs
    public static let spaceXs: CGFloat = SvaramTokens.Spacing.spaceXs
    public static let spaceSm: CGFloat = SvaramTokens.Spacing.spaceSm
    public static let spaceMd: CGFloat = SvaramTokens.Spacing.spaceMd
    public static let spaceLg: CGFloat = SvaramTokens.Spacing.spaceLg
    public static let spaceXl: CGFloat = SvaramTokens.Spacing.spaceXl
    public static let space2xl: CGFloat = SvaramTokens.Spacing.space2xl
    public static let space3xl: CGFloat = SvaramTokens.Spacing.space3xl
}
