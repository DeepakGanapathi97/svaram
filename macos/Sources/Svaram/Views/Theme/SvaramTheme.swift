import SwiftUI
import AppKit

/// Semantic Svaram Unified Design System (UDS) palette and metrics backed by `SvaramTokens`.
/// Automatically resolves Light and Dark appearances via NSAppearance-aware tokens.
public enum SvaramTheme {
    // MARK: - Surface & Canvas Colors
    public static var canvasBg: Color { SvaramTokens.Colors.bgCanvas }
    public static var surfaceBg: Color { SvaramTokens.Colors.bgSurface }
    public static var surfaceRaisedBg: Color { SvaramTokens.Colors.bgSurfaceRaised }

    // MARK: - Borders & Dividers
    public static var borderSubtle: Color { SvaramTokens.Colors.borderSubtle }
    public static var borderStrong: Color { SvaramTokens.Colors.borderStrong }

    // MARK: - Typography Ink
    public static var textPrimary: Color { SvaramTokens.Colors.textPrimary }
    public static var textSecondary: Color { SvaramTokens.Colors.textSecondary }
    public static var textMuted: Color { SvaramTokens.Colors.textMuted }

    // MARK: - Brand Accent (Resonant Amber)
    public static var accentPrimary: Color { SvaramTokens.Colors.accentPrimary }
    public static var accentOnFill: Color { SvaramTokens.Colors.accentOnFill }
    public static var accentAmber: Color { Color(red: 0.949, green: 0.651, blue: 0.286) } // #F2A649
    public static var accentSubtle: Color { SvaramTokens.Colors.accentPrimary.opacity(0.12) }
    public static var accentBorder: Color { SvaramTokens.Colors.accentPrimary.opacity(0.28) }

    // MARK: - Status Palette
    public static var statusSuccess: Color { SvaramTokens.Colors.statusSuccess }
    public static var statusWarning: Color { SvaramTokens.Colors.statusWarning }
    public static var statusError: Color { SvaramTokens.Colors.statusError }
    public static var statusInfo: Color { SvaramTokens.Colors.statusInfo }
    public static var pillBg: Color { SvaramTokens.Colors.pillBg }

    // MARK: - Typography Helpers (Native macOS legibility + editorial display)
    public static func fontDisplay(size: CGFloat, weight: Font.Weight = .semibold) -> Font {
        .system(size: size, weight: weight, design: .serif)
    }

    public static func fontSans(size: CGFloat, weight: Font.Weight = .regular) -> Font {
        .system(size: size, weight: weight, design: .default)
    }

    public static func fontMono(size: CGFloat, weight: Font.Weight = .regular) -> Font {
        .system(size: size, weight: weight, design: .monospaced)
    }

    // MARK: - Radii & Spacing
    public static let controlRadius: CGFloat = SvaramTokens.Radius.control
    public static let cardRadius: CGFloat = SvaramTokens.Radius.card
    public static let sheetRadius: CGFloat = SvaramTokens.Radius.sheet
    public static let pillRadius: CGFloat = SvaramTokens.Radius.pill

    public static let space3xs: CGFloat = SvaramTokens.Spacing.space3xs
    public static let space2xs: CGFloat = SvaramTokens.Spacing.space2xs
    public static let spaceXs: CGFloat = SvaramTokens.Spacing.spaceXs
    public static let spaceSm: CGFloat = SvaramTokens.Spacing.spaceSm
    public static let spaceMd: CGFloat = SvaramTokens.Spacing.spaceMd
    public static let spaceLg: CGFloat = SvaramTokens.Spacing.spaceLg
    public static let spaceXl: CGFloat = SvaramTokens.Spacing.spaceXl
}
