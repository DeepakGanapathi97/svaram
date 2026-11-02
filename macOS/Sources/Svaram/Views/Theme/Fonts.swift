import SwiftUI
import AppKit
import CoreText

public enum SvaramFont {
    private static var isRegistered = false

    /// Registers bundled fonts (Instrument Serif and Geist) with CoreText.
    public static func registerCustomFonts() {
        guard !isRegistered else { return }
        isRegistered = true

        registerFont(name: "InstrumentSerif-Regular", ext: "ttf")
        registerFont(name: "Geist-Variable", ext: "ttf")
    }

    private static func registerFont(name: String, ext: String) {
        guard let url = Bundle.module.url(forResource: name, withExtension: ext, subdirectory: "Fonts")
                ?? Bundle.module.url(forResource: name, withExtension: ext) else {
            return
        }

        guard let dataProvider = CGDataProvider(url: url as CFURL),
              let font = CGFont(dataProvider) else {
            return
        }

        var error: Unmanaged<CFError>?
        CTFontManagerRegisterGraphicsFont(font, &error)
    }

    /// Display font for brand moments (headlines, wallet balance, empty states) per UI/UX §3.
    public static func display(size: CGFloat) -> Font {
        registerCustomFonts()
        return Font.custom("InstrumentSerif-Regular", size: size)
            .fallback(to: .system(size: size, weight: .regular, design: .serif))
    }

    /// Primary body font (system SF Pro per UI/UX §3 for macOS native legibility).
    public static func body(size: CGFloat, weight: Font.Weight = .regular) -> Font {
        return .system(size: size, weight: weight, design: .default)
    }

    /// Monospaced font for timings, code, and token statistics.
    public static func mono(size: CGFloat, weight: Font.Weight = .regular) -> Font {
        return .system(size: size, weight: weight, design: .monospaced)
    }
}

extension Font {
    fileprivate func fallback(to fallbackFont: Font) -> Font {
        // SwiftUI handles font fallbacks gracefully when the named custom font is not loaded
        return self
    }
}
