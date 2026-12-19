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

    @Test("Studio relies solely on the active global hotkey and adapts copy to live state")
    func studioReliesSolelyOnActiveHotkey() throws {
        let studioDir = URL(fileURLWithPath: #filePath)
            .deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
            .appendingPathComponent("Sources/Svaram/Frontend/Features/Studio", isDirectory: true)
        let studioSource = try String(contentsOf: studioDir.appendingPathComponent("StudioTabView.swift"), encoding: .utf8)
        let railSource = try String(contentsOf: studioDir.appendingPathComponent("StudioRecentRail.swift"), encoding: .utf8)

        #expect(!studioSource.contains("⇧"))
        #expect(!studioSource.contains("⌘ Shift D"))
        #expect(!studioSource.contains(#".keyboardShortcut("d""#))
        #expect(!studioSource.contains("Cmd+Shift+D"))
        #expect(!studioSource.contains("Ctrl+Shift+D"))
        #expect(!studioSource.contains("Bring back a recent dictation"))

        #expect(studioSource.contains("StudioHotkeyKeycap(appState.selectedHotkey)"))
        #expect(studioSource.contains("Hold to dictate here or in any other app, release to finish, or double-tap to lock"))
        #expect(studioSource.contains("hold to speak, double-tap to lock"))
        #expect(studioSource.contains("isStudioRecording"))
        #expect(studioSource.contains("isStudioProcessing"))
        #expect(railSource.contains("struct StudioHotkeyKeycap"))
        #expect(railSource.contains("HotkeyChipLabel(hotkey, compact: true)"))

        for option in HotkeyOption.allCases {
            #expect(!option.pillBadge.isEmpty)
            #expect(!option.displayName.isEmpty)
        }
    }
}
