import Foundation
import AppKit
import Testing
import SvaramCore

/// Phase B: shared design system (adaptive tokens, Inter, Lucide icons, appearance setting).
@Suite("Design System Tokens, Type, Icons & Appearance (Phase B)")
struct DesignSystemTests {
    private func resolved(_ color: NSColor, dark: Bool) -> NSColor {
        var out = color
        NSAppearance(named: dark ? .darkAqua : .aqua)!.performAsCurrentDrawingAppearance {
            out = color.usingColorSpace(.sRGB) ?? color
        }
        return out
    }

    @Test("Semantic colors resolve to distinct light and dark values; hud colors stay fixed")
    func adaptiveColors() {
        for color in [SvaramTokens.nsBgCanvas, SvaramTokens.nsBgSurface, SvaramTokens.nsTextPrimary, SvaramTokens.nsTextMuted, SvaramTokens.nsBgSelected] {
            let light = resolved(color, dark: false)
            let dark = resolved(color, dark: true)
            #expect(light.brightnessComponent != dark.brightnessComponent)
        }
        let canvasLight = resolved(SvaramTokens.nsBgCanvas, dark: false)
        #expect(canvasLight.brightnessComponent > 0.9)
        let canvasDark = resolved(SvaramTokens.nsBgCanvas, dark: true)
        #expect(canvasDark.brightnessComponent < 0.1)

        let hudLight = resolved(SvaramTokens.nsHudBg, dark: false)
        let hudDark = resolved(SvaramTokens.nsHudBg, dark: true)
        #expect(hudLight.brightnessComponent == hudDark.brightnessComponent)
    }

    @Test("Lucide icon set resolves every semantic name with vector operations")
    func lucideIcons() {
        #expect(SvaramIconName.allCases.count == 43)
        for name in SvaramIconName.allCases {
            #expect(!name.operations.isEmpty, "\(name)")
        }
        for raw in ["sun", "moon", "monitor", "retry", "circle-check", "circle-alert", "chevron-right", "eraser"] {
            #expect(SvaramIconName(rawValue: raw) != nil, "\(raw)")
        }
        for mode in OutputMode.allCases {
            #expect(SvaramIconName(rawValue: mode.svaramIconName) != nil, "\(mode)")
        }
        for option in AppearancePreference.allCases {
            #expect(SvaramIconName(rawValue: option.svaramIconName) != nil, "\(option)")
        }
    }

    @Test("Inter is the bundled interface font with regular, medium and semibold weights")
    @MainActor
    func interFont() {
        SvaramFonts.registerBundledFonts()
        #expect(SvaramFonts.familyName == "Inter")
        for ps in ["Inter-Regular", "Inter-Medium", "Inter-SemiBold"] {
            #expect(NSFont(name: ps, size: 13) != nil, "\(ps)")
        }
        #expect(SvaramResources.bundle.url(forResource: "Inter-Variable", withExtension: "ttf", subdirectory: "Fonts") != nil)
        #expect(SvaramFonts.readingLineHeight == 22)
    }

    @Test("Appearance defaults to System and persists across launches")
    @MainActor
    func appearancePersists() async throws {
        let suite = "com.deepakganapathi.svaram.test.appearance.\(UUID().uuidString)"
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent("svaram_appearance_\(UUID().uuidString)")
        try await withIsolatedAppState(reuseSuite: suite, reuseStorageDir: dir, cleanup: false) { state, _, _ in
            #expect(state.appearance == .system)
            var applied: [AppearancePreference] = []
            state.onAppearanceChanged = { applied.append($0) }
            state.appearance = .dark
            #expect(applied == [.dark])
        }
        try await withIsolatedAppState(reuseSuite: suite, reuseStorageDir: dir) { state, _, _ in
            #expect(state.appearance == .dark)
        }
    }
}
