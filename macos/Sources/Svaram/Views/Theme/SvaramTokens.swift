// GENERATED FILE - DO NOT EDIT BY HAND
// Source: design/tokens.json via scripts/design/build.mjs

import SwiftUI
import AppKit
import CoreText

public enum SvaramTokens {
    // MARK: - Colors
    public static let bgCanvas = Color(red: 0.9608, green: 0.9569, blue: 0.9412, opacity: 1.0000) // #F5F4F0
    public static let bgSurface = Color(red: 1.0000, green: 1.0000, blue: 1.0000, opacity: 1.0000) // #FFFFFF
    public static let bgSurfaceSubtle = Color(red: 0.9804, green: 0.9765, blue: 0.9647, opacity: 1.0000) // #FAF9F6
    public static let bgSurfaceRaised = Color(red: 0.9373, green: 0.9255, blue: 0.8941, opacity: 1.0000) // #EFECE4
    public static let bgObsidian = Color(red: 0.0706, green: 0.0784, blue: 0.1020, opacity: 1.0000) // #12141A
    public static let bgObsidianBay = Color(red: 0.0980, green: 0.1098, blue: 0.1412, opacity: 1.0000) // #191C24
    public static let bgObsidianControl = Color(red: 0.1451, green: 0.1569, blue: 0.2039, opacity: 1.0000) // #252834
    public static let borderSubtle = Color(red: 0.8980, green: 0.8863, blue: 0.8510, opacity: 1.0000) // #E5E2D9
    public static let borderStrong = Color(red: 0.8667, green: 0.8549, blue: 0.8196, opacity: 1.0000) // #DDDAD1
    public static let borderObsidian = Color(red: 0.1569, green: 0.1765, blue: 0.2314, opacity: 1.0000) // #282D3B
    public static let borderObsidianStrong = Color(red: 0.2118, green: 0.2275, blue: 0.2902, opacity: 1.0000) // #363A4A
    public static let textPrimary = Color(red: 0.0784, green: 0.0863, blue: 0.1137, opacity: 1.0000) // #14161D
    public static let textSecondary = Color(red: 0.3608, green: 0.3765, blue: 0.4235, opacity: 1.0000) // #5C606C
    public static let textMuted = Color(red: 0.4706, green: 0.4902, blue: 0.5412, opacity: 1.0000) // #787D8A
    public static let textOnObsidian = Color(red: 0.9529, green: 0.9569, blue: 0.9647, opacity: 1.0000) // #F3F4F6
    public static let textOnObsidianMuted = Color(red: 0.6118, green: 0.6392, blue: 0.6863, opacity: 1.0000) // #9CA3AF
    public static let textOnAccent = Color(red: 0.0667, green: 0.0706, blue: 0.0863, opacity: 1.0000) // #111216
    public static let accentPrimary = Color(red: 0.8510, green: 0.4667, blue: 0.0235, opacity: 1.0000) // #D97706
    public static let accentAmber = Color(red: 0.9608, green: 0.6196, blue: 0.0431, opacity: 1.0000) // #F59E0B
    public static let accentAmberBright = Color(red: 0.9843, green: 0.7490, blue: 0.1412, opacity: 1.0000) // #FBBF24
    public static let accentAmberWash = Color(red: 0.9961, green: 0.9529, blue: 0.7804, opacity: 1.0000) // #FEF3C7
    public static let accentAmberInk = Color(red: 0.5725, green: 0.2510, blue: 0.0549, opacity: 1.0000) // #92400E
    public static let statusSuccess = Color(red: 0.0196, green: 0.5882, blue: 0.4118, opacity: 1.0000) // #059669
    public static let statusSuccessBright = Color(red: 0.2039, green: 0.8275, blue: 0.6000, opacity: 1.0000) // #34D399
    public static let statusSuccessWash = Color(red: 0.9255, green: 0.9922, blue: 0.9608, opacity: 1.0000) // #ECFDF5
    public static let statusError = Color(red: 0.8627, green: 0.1490, blue: 0.1490, opacity: 1.0000) // #DC2626
    public static let statusErrorBright = Color(red: 0.9725, green: 0.4431, blue: 0.4431, opacity: 1.0000) // #F87171
    public static let statusErrorWash = Color(red: 0.9961, green: 0.9490, blue: 0.9490, opacity: 1.0000) // #FEF2F2
    public static let statusWarning = Color(red: 0.8510, green: 0.4667, blue: 0.0235, opacity: 1.0000) // #D97706

    // MARK: - AppKit Colors
    public static let nsBgCanvas = NSColor(srgbRed: 0.9608, green: 0.9569, blue: 0.9412, alpha: 1.0000)
    public static let nsBgSurface = NSColor(srgbRed: 1.0000, green: 1.0000, blue: 1.0000, alpha: 1.0000)
    public static let nsBgSurfaceSubtle = NSColor(srgbRed: 0.9804, green: 0.9765, blue: 0.9647, alpha: 1.0000)
    public static let nsBgSurfaceRaised = NSColor(srgbRed: 0.9373, green: 0.9255, blue: 0.8941, alpha: 1.0000)
    public static let nsBgObsidian = NSColor(srgbRed: 0.0706, green: 0.0784, blue: 0.1020, alpha: 1.0000)
    public static let nsBgObsidianBay = NSColor(srgbRed: 0.0980, green: 0.1098, blue: 0.1412, alpha: 1.0000)
    public static let nsBgObsidianControl = NSColor(srgbRed: 0.1451, green: 0.1569, blue: 0.2039, alpha: 1.0000)
    public static let nsBorderSubtle = NSColor(srgbRed: 0.8980, green: 0.8863, blue: 0.8510, alpha: 1.0000)
    public static let nsBorderStrong = NSColor(srgbRed: 0.8667, green: 0.8549, blue: 0.8196, alpha: 1.0000)
    public static let nsBorderObsidian = NSColor(srgbRed: 0.1569, green: 0.1765, blue: 0.2314, alpha: 1.0000)
    public static let nsBorderObsidianStrong = NSColor(srgbRed: 0.2118, green: 0.2275, blue: 0.2902, alpha: 1.0000)
    public static let nsTextPrimary = NSColor(srgbRed: 0.0784, green: 0.0863, blue: 0.1137, alpha: 1.0000)
    public static let nsTextSecondary = NSColor(srgbRed: 0.3608, green: 0.3765, blue: 0.4235, alpha: 1.0000)
    public static let nsTextMuted = NSColor(srgbRed: 0.4706, green: 0.4902, blue: 0.5412, alpha: 1.0000)
    public static let nsTextOnObsidian = NSColor(srgbRed: 0.9529, green: 0.9569, blue: 0.9647, alpha: 1.0000)
    public static let nsTextOnObsidianMuted = NSColor(srgbRed: 0.6118, green: 0.6392, blue: 0.6863, alpha: 1.0000)
    public static let nsTextOnAccent = NSColor(srgbRed: 0.0667, green: 0.0706, blue: 0.0863, alpha: 1.0000)
    public static let nsAccentPrimary = NSColor(srgbRed: 0.8510, green: 0.4667, blue: 0.0235, alpha: 1.0000)
    public static let nsAccentAmber = NSColor(srgbRed: 0.9608, green: 0.6196, blue: 0.0431, alpha: 1.0000)
    public static let nsAccentAmberBright = NSColor(srgbRed: 0.9843, green: 0.7490, blue: 0.1412, alpha: 1.0000)
    public static let nsAccentAmberWash = NSColor(srgbRed: 0.9961, green: 0.9529, blue: 0.7804, alpha: 1.0000)
    public static let nsAccentAmberInk = NSColor(srgbRed: 0.5725, green: 0.2510, blue: 0.0549, alpha: 1.0000)
    public static let nsStatusSuccess = NSColor(srgbRed: 0.0196, green: 0.5882, blue: 0.4118, alpha: 1.0000)
    public static let nsStatusSuccessBright = NSColor(srgbRed: 0.2039, green: 0.8275, blue: 0.6000, alpha: 1.0000)
    public static let nsStatusSuccessWash = NSColor(srgbRed: 0.9255, green: 0.9922, blue: 0.9608, alpha: 1.0000)
    public static let nsStatusError = NSColor(srgbRed: 0.8627, green: 0.1490, blue: 0.1490, alpha: 1.0000)
    public static let nsStatusErrorBright = NSColor(srgbRed: 0.9725, green: 0.4431, blue: 0.4431, alpha: 1.0000)
    public static let nsStatusErrorWash = NSColor(srgbRed: 0.9961, green: 0.9490, blue: 0.9490, alpha: 1.0000)
    public static let nsStatusWarning = NSColor(srgbRed: 0.8510, green: 0.4667, blue: 0.0235, alpha: 1.0000)

    // MARK: - Radii
    public static let cardRadius: CGFloat = 16
    public static let controlRadius: CGFloat = 12
    public static let compactRadius: CGFloat = 8
    public static let pillRadius: CGFloat = 999
    public static let iconStrokeWidth: CGFloat = 1.85

    // MARK: - Spacing
    public static let spaceXs: CGFloat = 4
    public static let spaceSm: CGFloat = 8
    public static let spaceMd: CGFloat = 12
    public static let spaceLg: CGFloat = 16
    public static let spaceXl: CGFloat = 20
    public static let spaceXxl: CGFloat = 24
}

private final class SvaramResourceAnchor {}

public enum SvaramFonts {
    private static var registered = false

    private static var candidateBundles: [Bundle] {
        var list: [Bundle] = [Bundle.main, Bundle(for: SvaramResourceAnchor.self)]
        if let execDir = Bundle.main.executableURL?.deletingLastPathComponent() {
            let sidecar = execDir.appendingPathComponent("Svaram_SvaramCore.bundle")
            if let b = Bundle(url: sidecar) {
                list.append(b)
            }
        }
        if let resDir = Bundle.main.resourceURL {
            let nested = resDir.appendingPathComponent("Svaram_SvaramCore.bundle")
            if let b = Bundle(url: nested) {
                list.append(b)
            }
        }
        return list
    }

    public static func registerBundledFonts() {
        guard !registered else { return }
        registered = true

        let fileNames = [
            "PlusJakartaSans-Regular",
            "PlusJakartaSans-Medium",
            "PlusJakartaSans-SemiBold",
            "PlusJakartaSans-Bold",
            "JetBrainsMono-Regular",
            "JetBrainsMono-Medium",
            "JetBrainsMono-SemiBold"
        ]

        for bundle in candidateBundles {
            for name in fileNames {
                let candidate = bundle.url(forResource: name, withExtension: "ttf", subdirectory: "Resources/Fonts")
                    ?? bundle.url(forResource: name, withExtension: "ttf", subdirectory: "Fonts")
                    ?? bundle.url(forResource: name, withExtension: "ttf")
                if let url = candidate {
                    CTFontManagerRegisterFontsForURL(url as CFURL, .process, nil)
                }
            }
        }
    }

    public static func sans(_ size: CGFloat, weight: Font.Weight = .regular) -> Font {
        registerBundledFonts()
        let psName: String
        switch weight {
        case .bold, .heavy, .black:
            psName = "PlusJakartaSans-Bold"
        case .semibold:
            psName = "PlusJakartaSans-SemiBold"
        case .medium:
            psName = "PlusJakartaSans-Medium"
        default:
            psName = "PlusJakartaSans-Regular"
        }
        if NSFont(name: psName, size: size) != nil {
            return .custom(psName, size: size)
        }
        return .system(size: size, weight: weight, design: .default)
    }

    public static func mono(_ size: CGFloat, weight: Font.Weight = .regular) -> Font {
        registerBundledFonts()
        let psName: String
        switch weight {
        case .semibold, .bold:
            psName = "JetBrainsMono-SemiBold"
        case .medium:
            psName = "JetBrainsMono-Medium"
        default:
            psName = "JetBrainsMono-Regular"
        }
        if NSFont(name: psName, size: size) != nil {
            return .custom(psName, size: size)
        }
        return .system(size: size, weight: weight, design: .monospaced)
    }
}
