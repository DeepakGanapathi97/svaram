// AUTO-GENERATED from design/tokens.json (v2.0.0) via scripts/tokens/build.mjs.
// Do not edit by hand.

import SwiftUI
import AppKit

public enum SvaramTokens {
    public enum Colors {
        private static func dynamicColor(
            dark: (CGFloat, CGFloat, CGFloat, CGFloat),
            light: (CGFloat, CGFloat, CGFloat, CGFloat)
        ) -> Color {
            let nsColor = NSColor(name: nil) { appearance in
                let best = appearance.bestMatch(from: [.darkAqua, .vibrantDark, .aqua, .vibrantLight])
                let isDark = (best == .darkAqua || best == .vibrantDark)
                let c = isDark ? dark : light
                return NSColor(srgbRed: c.0, green: c.1, blue: c.2, alpha: c.3)
            }
            return Color(nsColor: nsColor)
        }

        /// Window background (Dark: #0E0C17, Light: #F8F9FC)
        public static let bgCanvas = dynamicColor(dark: (0.0549, 0.0471, 0.0902, 1), light: (0.9725, 0.9765, 0.9882, 1))
        /// Cards, sheets, and elevated hub panels (Dark: #15121F, Light: #FFFFFF)
        public static let bgSurface = dynamicColor(dark: (0.0824, 0.0706, 0.1216, 1), light: (1, 1, 1, 1))
        /// Inputs, hover states, and active rows (Dark: #1D1A29, Light: #F0F2F6)
        public static let bgSurfaceRaised = dynamicColor(dark: (0.1137, 0.102, 0.1608, 1), light: (0.9412, 0.949, 0.9647, 1))
        /// Card borders and dividers (Dark: #2A2638, Light: #E2E5EC)
        public static let borderSubtle = dynamicColor(dark: (0.1647, 0.149, 0.2196, 1), light: (0.8863, 0.898, 0.9255, 1))
        /// Focused inputs, active chips (Dark: #3D384D, Light: #C8CCD6)
        public static let borderStrong = dynamicColor(dark: (0.2392, 0.2196, 0.302, 1), light: (0.7843, 0.8, 0.8392, 1))
        /// Body copy and headings (Dark: #F2F0F5, Light: #1A1824)
        public static let textPrimary = dynamicColor(dark: (0.949, 0.9412, 0.9608, 1), light: (0.102, 0.0941, 0.1412, 1))
        /// Supporting copy and metadata (Dark: #D3CEDB, Light: #524E61)
        public static let textSecondary = dynamicColor(dark: (0.8275, 0.8078, 0.8588, 1), light: (0.3216, 0.3059, 0.3804, 1))
        /// Placeholders and timestamps (Dark: #A49FAF, Light: #736F82)
        public static let textMuted = dynamicColor(dark: (0.6431, 0.6235, 0.6863, 1), light: (0.451, 0.4353, 0.5098, 1))
        /// Svaram Resonant Amber; primary CTAs and active indicators (Dark: #F2A649, Light: #A85A12)
        public static let accentPrimary = dynamicColor(dark: (0.949, 0.651, 0.2863, 1), light: (0.6588, 0.3529, 0.0706, 1))
        /// High-contrast text on accent fill (Dark: #110E1A, Light: #FFFFFF)
        public static let accentOnFill = dynamicColor(dark: (0.0667, 0.0549, 0.102, 1), light: (1, 1, 1, 1))
        /// Completed states and high WPM metrics (Dark: #74D49A, Light: #1E9A5A)
        public static let statusSuccess = dynamicColor(dark: (0.4549, 0.8314, 0.6039, 1), light: (0.1176, 0.6039, 0.3529, 1))
        /// Silence timeout and balance alerts (Dark: #E8C15A, Light: #9A6A00)
        public static let statusWarning = dynamicColor(dark: (0.9098, 0.7569, 0.3529, 1), light: (0.6039, 0.4157, 0, 1))
        /// Consumer error banners (Dark: #F07E70, Light: #C0392B)
        public static let statusError = dynamicColor(dark: (0.9412, 0.4941, 0.4392, 1), light: (0.7529, 0.2235, 0.1686, 1))
        /// Context badges and active state chips (Dark: #7B88FF, Light: #4353DB)
        public static let statusInfo = dynamicColor(dark: (0.4824, 0.5333, 1, 1), light: (0.2627, 0.3255, 0.8588, 1))
        /// Dark translucent floating pill background for high contrast over any desktop window (Dark: #15121FEB, Light: #15121FEB)
        public static let pillBg = dynamicColor(dark: (0.0824, 0.0706, 0.1216, 0.9216), light: (0.0824, 0.0706, 0.1216, 0.9216))
    }

    public enum Spacing {
        public static let space3xs: CGFloat = 2
        public static let space2xs: CGFloat = 4
        public static let spaceXs: CGFloat = 8
        public static let spaceSm: CGFloat = 12
        public static let spaceMd: CGFloat = 16
        public static let spaceLg: CGFloat = 24
        public static let spaceXl: CGFloat = 32
    }

    public enum Radius {
        public static let control: CGFloat = 8
        public static let card: CGFloat = 14
        public static let sheet: CGFloat = 20
        public static let pill: CGFloat = 999
    }
}
