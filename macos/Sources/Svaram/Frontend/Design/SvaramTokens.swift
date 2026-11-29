// GENERATED FILE - DO NOT EDIT BY HAND
// Source: design-system/tokens.json via design-system/scripts/sync-tokens.mjs

import SwiftUI
import AppKit
import CoreText
import SvaramResources

/// Builds colors that resolve their light or dark value from the current appearance.
public enum SvaramColorFactory {
    public static func adaptive(light: NSColor, dark: NSColor) -> NSColor {
        NSColor(name: nil) { appearance in
            appearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua ? dark : light
        }
    }
}

public enum SvaramTokens {
    // MARK: - AppKit colors (semantic: light / dark; hud: fixed dark)
    public static let nsBgCanvas = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.9686, green: 0.9647, blue: 0.9529, alpha: 1.0000), dark: NSColor(srgbRed: 0.0784, green: 0.0745, blue: 0.0706, alpha: 1.0000)) // #F7F6F3 / #141312
    public static let nsBgSurface = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 1.0000, green: 1.0000, blue: 1.0000, alpha: 1.0000), dark: NSColor(srgbRed: 0.1098, green: 0.1059, blue: 0.0980, alpha: 1.0000)) // #FFFFFF / #1C1B19
    public static let nsBgRaised = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.9373, green: 0.9294, blue: 0.9098, alpha: 1.0000), dark: NSColor(srgbRed: 0.1490, green: 0.1412, blue: 0.1333, alpha: 1.0000)) // #EFEDE8 / #262422
    public static let nsBgInset = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.9529, green: 0.9490, blue: 0.9333, alpha: 1.0000), dark: NSColor(srgbRed: 0.0941, green: 0.0902, blue: 0.0824, alpha: 1.0000)) // #F3F2EE / #181715
    public static let nsBgSelected = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.1098, green: 0.1059, blue: 0.0980, alpha: 1.0000), dark: NSColor(srgbRed: 0.9294, green: 0.9216, blue: 0.9059, alpha: 1.0000)) // #1C1B19 / #EDEBE7
    public static let nsTextPrimary = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.1098, green: 0.1059, blue: 0.0980, alpha: 1.0000), dark: NSColor(srgbRed: 0.9294, green: 0.9216, blue: 0.9059, alpha: 1.0000)) // #1C1B19 / #EDEBE7
    public static let nsTextSecondary = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.3529, green: 0.3412, blue: 0.3176, alpha: 1.0000), dark: NSColor(srgbRed: 0.6627, green: 0.6431, blue: 0.6118, alpha: 1.0000)) // #5A5751 / #A9A49C
    public static let nsTextMuted = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.4353, green: 0.4196, blue: 0.3922, alpha: 1.0000), dark: NSColor(srgbRed: 0.5608, green: 0.5412, blue: 0.5098, alpha: 1.0000)) // #6F6B64 / #8F8A82
    public static let nsTextOnSelected = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 1.0000, green: 1.0000, blue: 1.0000, alpha: 1.0000), dark: NSColor(srgbRed: 0.0784, green: 0.0745, blue: 0.0706, alpha: 1.0000)) // #FFFFFF / #141312
    public static let nsTextOnAccent = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.1098, green: 0.1059, blue: 0.0980, alpha: 1.0000), dark: NSColor(srgbRed: 0.1098, green: 0.1059, blue: 0.0980, alpha: 1.0000)) // #1C1B19 / #1C1B19
    public static let nsBorderHairline = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.1098, green: 0.1059, blue: 0.0980, alpha: 0.0784), dark: NSColor(srgbRed: 0.9294, green: 0.9216, blue: 0.9059, alpha: 0.0902)) // #1C1B1914 / #EDEBE717
    public static let nsBorderStrong = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.1098, green: 0.1059, blue: 0.0980, alpha: 0.1412), dark: NSColor(srgbRed: 0.9294, green: 0.9216, blue: 0.9059, alpha: 0.1608)) // #1C1B1924 / #EDEBE729
    public static let nsAccentBase = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.9608, green: 0.6196, blue: 0.0431, alpha: 1.0000), dark: NSColor(srgbRed: 0.9608, green: 0.6196, blue: 0.0431, alpha: 1.0000)) // #F59E0B / #F59E0B
    public static let nsAccentStrong = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.7608, green: 0.3961, blue: 0.0392, alpha: 1.0000), dark: NSColor(srgbRed: 0.9608, green: 0.6196, blue: 0.0431, alpha: 1.0000)) // #C2650A / #F59E0B
    public static let nsAccentInk = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.6039, green: 0.2902, blue: 0.0471, alpha: 1.0000), dark: NSColor(srgbRed: 0.9686, green: 0.7255, blue: 0.3333, alpha: 1.0000)) // #9A4A0C / #F7B955
    public static let nsAccentWash = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.9922, green: 0.9412, blue: 0.8353, alpha: 1.0000), dark: NSColor(srgbRed: 0.2275, green: 0.1725, blue: 0.0784, alpha: 1.0000)) // #FDF0D5 / #3A2C14
    public static let nsAccentWashStrong = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.9843, green: 0.8863, blue: 0.6824, alpha: 1.0000), dark: NSColor(srgbRed: 0.2902, green: 0.2196, blue: 0.0941, alpha: 1.0000)) // #FBE2AE / #4A3818
    public static let nsAccentRing = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.7608, green: 0.3961, blue: 0.0392, alpha: 0.5020), dark: NSColor(srgbRed: 0.9608, green: 0.6196, blue: 0.0431, alpha: 0.5020)) // #C2650A80 / #F59E0B80
    public static let nsStatusSuccess = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.0196, green: 0.5882, blue: 0.4118, alpha: 1.0000), dark: NSColor(srgbRed: 0.2039, green: 0.8275, blue: 0.6000, alpha: 1.0000)) // #059669 / #34D399
    public static let nsStatusSuccessInk = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.0157, green: 0.4706, blue: 0.3412, alpha: 1.0000), dark: NSColor(srgbRed: 0.4314, green: 0.9059, blue: 0.7176, alpha: 1.0000)) // #047857 / #6EE7B7
    public static let nsStatusSuccessWash = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.9255, green: 0.9922, blue: 0.9608, alpha: 1.0000), dark: NSColor(srgbRed: 0.0588, green: 0.1647, blue: 0.1255, alpha: 1.0000)) // #ECFDF5 / #0F2A20
    public static let nsStatusError = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.8627, green: 0.1490, blue: 0.1490, alpha: 1.0000), dark: NSColor(srgbRed: 0.9725, green: 0.4431, blue: 0.4431, alpha: 1.0000)) // #DC2626 / #F87171
    public static let nsStatusErrorInk = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.7255, green: 0.1098, blue: 0.1098, alpha: 1.0000), dark: NSColor(srgbRed: 0.9882, green: 0.6471, blue: 0.6471, alpha: 1.0000)) // #B91C1C / #FCA5A5
    public static let nsStatusErrorWash = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.9961, green: 0.9490, blue: 0.9490, alpha: 1.0000), dark: NSColor(srgbRed: 0.2314, green: 0.0863, blue: 0.0824, alpha: 1.0000)) // #FEF2F2 / #3B1615
    public static let nsStatusWarning = SvaramColorFactory.adaptive(light: NSColor(srgbRed: 0.7608, green: 0.3961, blue: 0.0392, alpha: 1.0000), dark: NSColor(srgbRed: 0.9608, green: 0.6196, blue: 0.0431, alpha: 1.0000)) // #C2650A / #F59E0B
    public static let nsHudBg = NSColor(srgbRed: 0.0824, green: 0.0784, blue: 0.0706, alpha: 1.0000) // #151412
    public static let nsHudBay = NSColor(srgbRed: 0.1137, green: 0.1059, blue: 0.0941, alpha: 1.0000) // #1D1B18
    public static let nsHudControl = NSColor(srgbRed: 0.1569, green: 0.1451, blue: 0.1255, alpha: 1.0000) // #282520
    public static let nsHudMuted = NSColor(srgbRed: 0.2902, green: 0.2784, blue: 0.2510, alpha: 1.0000) // #4A4740
    public static let nsHudBorder = NSColor(srgbRed: 0.1804, green: 0.1686, blue: 0.1451, alpha: 1.0000) // #2E2B25
    public static let nsHudBorderStrong = NSColor(srgbRed: 0.2392, green: 0.2235, blue: 0.1922, alpha: 1.0000) // #3D3931
    public static let nsHudText = NSColor(srgbRed: 0.9608, green: 0.9529, blue: 0.9333, alpha: 1.0000) // #F5F3EE
    public static let nsHudTextMuted = NSColor(srgbRed: 0.6588, green: 0.6353, blue: 0.5882, alpha: 1.0000) // #A8A296
    public static let nsHudLive = NSColor(srgbRed: 0.9608, green: 0.6196, blue: 0.0431, alpha: 1.0000) // #F59E0B
    public static let nsHudLiveBright = NSColor(srgbRed: 0.9843, green: 0.7490, blue: 0.1412, alpha: 1.0000) // #FBBF24
    public static let nsHudSuccess = NSColor(srgbRed: 0.2039, green: 0.8275, blue: 0.6000, alpha: 1.0000) // #34D399
    public static let nsHudError = NSColor(srgbRed: 0.9882, green: 0.6471, blue: 0.6471, alpha: 1.0000) // #FCA5A5

    // MARK: - SwiftUI colors
    public static let bgCanvas = Color(nsColor: nsBgCanvas)
    public static let bgSurface = Color(nsColor: nsBgSurface)
    public static let bgRaised = Color(nsColor: nsBgRaised)
    public static let bgInset = Color(nsColor: nsBgInset)
    public static let bgSelected = Color(nsColor: nsBgSelected)
    public static let textPrimary = Color(nsColor: nsTextPrimary)
    public static let textSecondary = Color(nsColor: nsTextSecondary)
    public static let textMuted = Color(nsColor: nsTextMuted)
    public static let textOnSelected = Color(nsColor: nsTextOnSelected)
    public static let textOnAccent = Color(nsColor: nsTextOnAccent)
    public static let borderHairline = Color(nsColor: nsBorderHairline)
    public static let borderStrong = Color(nsColor: nsBorderStrong)
    public static let accentBase = Color(nsColor: nsAccentBase)
    public static let accentStrong = Color(nsColor: nsAccentStrong)
    public static let accentInk = Color(nsColor: nsAccentInk)
    public static let accentWash = Color(nsColor: nsAccentWash)
    public static let accentWashStrong = Color(nsColor: nsAccentWashStrong)
    public static let accentRing = Color(nsColor: nsAccentRing)
    public static let statusSuccess = Color(nsColor: nsStatusSuccess)
    public static let statusSuccessInk = Color(nsColor: nsStatusSuccessInk)
    public static let statusSuccessWash = Color(nsColor: nsStatusSuccessWash)
    public static let statusError = Color(nsColor: nsStatusError)
    public static let statusErrorInk = Color(nsColor: nsStatusErrorInk)
    public static let statusErrorWash = Color(nsColor: nsStatusErrorWash)
    public static let statusWarning = Color(nsColor: nsStatusWarning)
    public static let hudBg = Color(nsColor: nsHudBg)
    public static let hudBay = Color(nsColor: nsHudBay)
    public static let hudControl = Color(nsColor: nsHudControl)
    public static let hudMuted = Color(nsColor: nsHudMuted)
    public static let hudBorder = Color(nsColor: nsHudBorder)
    public static let hudBorderStrong = Color(nsColor: nsHudBorderStrong)
    public static let hudText = Color(nsColor: nsHudText)
    public static let hudTextMuted = Color(nsColor: nsHudTextMuted)
    public static let hudLive = Color(nsColor: nsHudLive)
    public static let hudLiveBright = Color(nsColor: nsHudLiveBright)
    public static let hudSuccess = Color(nsColor: nsHudSuccess)
    public static let hudError = Color(nsColor: nsHudError)

    // MARK: - Legacy aliases (removed once every view uses semantic names)
    public static let bgSurfaceSubtle = bgInset
    public static let nsBgSurfaceSubtle = nsBgInset
    public static let bgSurfaceRaised = bgRaised
    public static let nsBgSurfaceRaised = nsBgRaised
    public static let borderSubtle = borderHairline
    public static let nsBorderSubtle = nsBorderHairline
    public static let accentPrimary = accentStrong
    public static let nsAccentPrimary = nsAccentStrong
    public static let accentAmber = accentBase
    public static let nsAccentAmber = nsAccentBase
    public static let accentAmberWash = accentWash
    public static let nsAccentAmberWash = nsAccentWash
    public static let accentAmberWashStrong = accentWashStrong
    public static let nsAccentAmberWashStrong = nsAccentWashStrong
    public static let accentAmberInk = accentInk
    public static let nsAccentAmberInk = nsAccentInk
    public static let accentAmberBright = hudLiveBright
    public static let nsAccentAmberBright = nsHudLiveBright
    public static let statusSuccessBright = hudSuccess
    public static let nsStatusSuccessBright = nsHudSuccess
    public static let statusErrorBright = hudError
    public static let nsStatusErrorBright = nsHudError
    public static let bgObsidian = hudBg
    public static let nsBgObsidian = nsHudBg
    public static let bgObsidianBay = hudBay
    public static let nsBgObsidianBay = nsHudBay
    public static let bgObsidianControl = hudControl
    public static let nsBgObsidianControl = nsHudControl
    public static let bgObsidianMuted = hudMuted
    public static let nsBgObsidianMuted = nsHudMuted
    public static let borderObsidian = hudBorder
    public static let nsBorderObsidian = nsHudBorder
    public static let borderObsidianStrong = hudBorderStrong
    public static let nsBorderObsidianStrong = nsHudBorderStrong
    public static let textOnObsidian = hudText
    public static let nsTextOnObsidian = nsHudText
    public static let textOnObsidianMuted = hudTextMuted
    public static let nsTextOnObsidianMuted = nsHudTextMuted

    // MARK: - Radii
    public static let cardRadius: CGFloat = 16
    public static let controlRadius: CGFloat = 12
    public static let compactRadius: CGFloat = 8
    public static let microRadius: CGFloat = 4
    public static let pillRadius: CGFloat = 999

    // MARK: - Icons
    public static let iconStrokeWidth: CGFloat = 1.5
    public static let iconSizeSmall: CGFloat = 14
    public static let iconSizeDefault: CGFloat = 16

    // MARK: - Spacing
    public static let spaceXs: CGFloat = 4
    public static let spaceSm: CGFloat = 8
    public static let spaceMd: CGFloat = 12
    public static let spaceLg: CGFloat = 16
    public static let spaceXl: CGFloat = 20
    public static let spaceXxl: CGFloat = 24
    public static let spaceXxxl: CGFloat = 32
}

public enum SvaramMotion {
    public static let fastDuration: Double = 0.14
    public static let standardDuration: Double = 0.2
    public static let smoothDuration: Double = 0.32

    public static func easeOut(_ duration: Double = standardDuration) -> Animation {
        .timingCurve(0.22, 1, 0.36, 1, duration: duration)
    }
}

private final class SvaramResourceAnchor {}

@MainActor
public enum SvaramFonts {
    private static var registered = false
    public static let familyName = "Inter"
    private static let fontFileName = "Inter-Variable"

    private static var candidateBundles: [Bundle] {
        var list: [Bundle] = [SvaramResources.bundle, Bundle.main, Bundle(for: SvaramResourceAnchor.self)]
        if let execDir = Bundle.main.executableURL?.deletingLastPathComponent() {
            for bundleName in ["Svaram_SvaramResources.bundle", "Svaram_SvaramCore.bundle"] {
                let sidecar = execDir.appendingPathComponent(bundleName)
                if let b = Bundle(url: sidecar) {
                    list.append(b)
                }
            }
        }
        if let resDir = Bundle.main.resourceURL {
            for bundleName in ["Svaram_SvaramResources.bundle", "Svaram_SvaramCore.bundle"] {
                let nested = resDir.appendingPathComponent(bundleName)
                if let b = Bundle(url: nested) {
                    list.append(b)
                }
            }
        }
        return list
    }

    public static func registerBundledFonts() {
        guard !registered else { return }
        registered = true
        for bundle in candidateBundles {
            let candidate = bundle.url(forResource: fontFileName, withExtension: "ttf", subdirectory: "Resources/Fonts")
                ?? bundle.url(forResource: fontFileName, withExtension: "ttf", subdirectory: "Fonts")
                ?? bundle.url(forResource: fontFileName, withExtension: "ttf")
            if let url = candidate {
                CTFontManagerRegisterFontsForURL(url as CFURL, .process, nil)
                return
            }
        }
    }

    /// Interface text in Inter. Weights above semibold are not part of the system.
    public static func sans(_ size: CGFloat, weight: Font.Weight = .regular) -> Font {
        registerBundledFonts()
        let psName: String
        switch weight {
        case .semibold, .bold, .heavy, .black:
            psName = "Inter-SemiBold"
        case .medium:
            psName = "Inter-Medium"
        default:
            psName = "Inter-Regular"
        }
        if NSFont(name: psName, size: size) != nil {
            return .custom(psName, size: size)
        }
        return .system(size: size, weight: weight, design: .default)
    }

    /// Code inside dictated output only: the platform's system monospaced font.
    public static func code(_ size: CGFloat, weight: Font.Weight = .regular) -> Font {
        .system(size: size, weight: weight, design: .monospaced)
    }

    // MARK: - Semantic type scale (weights 400 and 500)
    public static var pageTitle: Font { sans(20, weight: .medium) }
    public static let pageTitleLineHeight: CGFloat = 26
    public static var sectionTitle: Font { sans(15, weight: .medium) }
    public static let sectionTitleLineHeight: CGFloat = 20
    public static var cardTitle: Font { sans(14, weight: .medium) }
    public static let cardTitleLineHeight: CGFloat = 20
    public static var reading: Font { sans(14, weight: .regular) }
    public static let readingLineHeight: CGFloat = 22
    public static var body: Font { sans(13, weight: .regular) }
    public static let bodyLineHeight: CGFloat = 18
    public static var bodyStrong: Font { sans(13, weight: .medium) }
    public static let bodyStrongLineHeight: CGFloat = 18
    public static var control: Font { sans(12, weight: .regular) }
    public static let controlLineHeight: CGFloat = 16
    public static var controlStrong: Font { sans(12, weight: .medium) }
    public static let controlStrongLineHeight: CGFloat = 16
    public static var caption: Font { sans(11, weight: .regular) }
    public static let captionLineHeight: CGFloat = 14
    public static var captionStrong: Font { sans(11, weight: .medium) }
    public static let captionStrongLineHeight: CGFloat = 14
    public static var figure: Font { sans(20, weight: .medium).monospacedDigit() }
    public static let figureLineHeight: CGFloat = 24

    // MARK: - Legacy roles (former monospace styles now use tabular Inter)
    public static var monoFigure: Font { figure }
    public static var monoBody: Font { body.monospacedDigit() }
    public static var monoBodyStrong: Font { bodyStrong.monospacedDigit() }
    public static var monoMeta: Font { caption.monospacedDigit() }
    public static var monoMetaStrong: Font { captionStrong.monospacedDigit() }
}
