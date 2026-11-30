import Foundation
import Testing
@testable import SvaramCore

/// User feedback (2026-11-30): mode copy must use plain words, the window must follow the
/// Appearance setting, and Studio must not hint at a shortcut glyph users cannot read.
@Suite("Plain-language copy and window appearance")
struct PlainLanguageCopyTests {
    private static let jargon = [
        "Verbatim", "verbatim", "Role", "conversion structure", "specialist", "high-signal",
        "Distills", "execution-ready", "Dynamically", "warranted", "authoritative"
    ]

    @Test("Mode descriptions and Smart/Direct presets avoid jargon")
    func modeCopyIsPlain() {
        var texts: [String] = []
        for mode in OutputMode.allCases {
            texts += [mode.pickerDescription, mode.studioPickerDescription, mode.summary]
        }
        for mode in [OutputMode.smartContextual, .direct] {
            for preset in ModeStylePreset.presets(for: mode) {
                texts += [preset.title, preset.subtitle, preset.previewExample]
            }
        }
        let hits = texts.flatMap { text in Self.jargon.filter { text.contains($0) }.map { "\($0) in: \(text)" } }
        #expect(hits.isEmpty, "\(hits.joined(separator: "\n"))")
    }

    @Test("Direct mode is called Direct Transcript everywhere")
    func directIsDirectTranscript() {
        #expect(ModeStylePreset.presets(for: .direct).first?.title == "Direct Transcript")
        #expect(
            ModeStylePreset.combinedDisplayTitle(
                modeLabel: OutputMode.direct.title,
                modeFullTitle: OutputMode.direct.title,
                presetTitle: ModeStylePreset.presets(for: .direct).first?.title
            ) == "Direct Transcript"
        )
    }

    @Test("The hub window never pins its own appearance, so System, Light and Dark apply")
    func hubWindowFollowsAppAppearance() throws {
        let appSource = URL(fileURLWithPath: #filePath)
            .deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
            .appendingPathComponent("Sources/Svaram/App/SvaramApp.swift")
        let source = try String(contentsOf: appSource, encoding: .utf8)
        #expect(!source.contains("window.appearance ="))
        #expect(source.contains("toggleFullScreen"))
        #expect(source.contains("setFrameAutosaveName"))
        #expect(source.contains("hostingController.sizingOptions = []"))
    }

    @Test("Studio hints spell out Shift instead of the ⇧ glyph")
    func studioHintsSpellShift() throws {
        let studioSource = URL(fileURLWithPath: #filePath)
            .deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
            .appendingPathComponent("Sources/Svaram/Frontend/Features/Studio/StudioTabView.swift")
        let source = try String(contentsOf: studioSource, encoding: .utf8)
        #expect(!source.contains("⇧"))
        #expect(!source.contains("Bring back a recent dictation"))
    }
}
