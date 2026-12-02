#if DEBUG
import SwiftUI
import AppKit

/// Debug-only offscreen UI snapshot generator writing isolated PNG baselines into `macos/ui/`.
enum UIValidationHarness {
    @MainActor
    static func run() {
        SvaramFonts.registerBundledFonts()
        print("==> Running Automated macOS UI Screen Capture & Reference Generation...")
        let suiteName = "com.deepakganapathi.svaram.uivalidation.\(UUID().uuidString)"
        let tempDefaults = UserDefaults(suiteName: suiteName) ?? .standard
        let tempDir = FileManager.default.temporaryDirectory.appendingPathComponent("svaram_uivalidation_\(UUID().uuidString)", isDirectory: true)
        defer {
            tempDefaults.removePersistentDomain(forName: suiteName)
            try? FileManager.default.removeItem(at: tempDir)
        }
        let state = AppState(
            defaults: tempDefaults,
            storageDirectory: tempDir,
            enableSystemMonitors: false,
            useKeychain: false
        )

        state.selectedTab = .studio
        state.selectedMode = .smartContextual
        state.studioDraft = """
        Weekly update for the design team

        We shipped dark mode and the new Inter type scale on Mac. Studio is now a writing surface: dictate into the draft, format a selection, then copy it anywhere.

        Next week: first-launch setup and Windows token export. Priya will review the onboarding copy on Thursday.
        """
        captureSnapshot(state: state, filename: "01_record_tab.png", height: 780)

        state.selectedTab = .transcripts
        captureSnapshot(state: state, filename: "02_history_tab.png", height: 780)

        state.selectedTab = .vocabulary
        captureSnapshot(state: state, filename: "03_dictionaries_tab.png", height: 780)

        state.selectedTab = .preferences
        state.selectedMode = .structuredPrompt
        state.isModelListExpanded = false
        state.isStylePresetsExpanded = false
        state.isPromptEditorExpanded = false
        state.isShortcutSettingsExpanded = false
        captureSnapshot(state: state, filename: "04_settings_compact_default.png", height: 820)

        state.selectedMode = .direct
        captureSnapshot(state: state, filename: "04b_settings_direct_verbatim_mode.png", height: 820)
        state.selectedMode = .polish

        assert(state.selectedModelId == "gemini-3.5-flash-lite", "Active model mismatch")
        state.apiKey = "AIzaValidationDemoKey1234"
        state.isApiKeySaved = true
        state.fetchedRemoteModels = ["gemini-2.5-flash", "gemini-2.5-pro", "gemini-3.5-flash-lite"]
        state.apiKeyVerificationState = .valid(3)
        state.isModelListExpanded = true
        captureSnapshot(state: state, filename: "05_settings_model_selector_expanded.png", height: 820)
        state.apiKey = ""
        state.isApiKeySaved = false
        state.fetchedRemoteModels = []
        state.apiKeyVerificationState = .idle
        state.isModelListExpanded = false

        state.isStylePresetsExpanded = true
        state.isPromptEditorExpanded = true
        state.selectedMode = .structuredPrompt
        state.editingMode = .structuredPrompt
        state.draftInstructionText = state.instruction(for: .structuredPrompt)
        captureSnapshot(state: state, filename: "06_settings_style_presets_expanded.png", height: 820)

        state.isStylePresetsExpanded = false
        state.selectedMode = .polish
        state.editingMode = .polish
        state.draftInstructionText = state.instruction(for: .polish)
        state.isPromptEditorExpanded = true
        captureSnapshot(state: state, filename: "07_settings_prompt_editor_expanded.png", height: 820)

        state.isPromptEditorExpanded = false
        state.isShortcutSettingsExpanded = true
        captureSnapshot(state: state, filename: "08_settings_shortcuts_and_diagnostics_expanded.png", height: 820)

        state.isShortcutSettingsExpanded = false
        state.selectedTab = .guide
        captureSnapshot(state: state, filename: "09_setup_tab.png", height: 780)

        state.pillState = .listeningLocked
        capturePillSnapshot(state: state, filename: "10_floating_pill_listening.png")

        state.pillState = .processing("Polishing text")
        capturePillSnapshot(state: state, filename: "11_floating_pill_processing.png")

        state.pillState = .completed("Polished and pasted")
        capturePillSnapshot(state: state, filename: "12_floating_pill_completed.png")

        state.pillState = .resting
        state.selectedTab = .studio
        captureSnapshot(state: state, filename: "13_studio_dark.png", height: 780, dark: true)
        state.selectedTab = .transcripts
        captureSnapshot(state: state, filename: "14_transcripts_dark.png", height: 780, dark: true)
        state.selectedTab = .preferences
        captureSnapshot(state: state, filename: "15_preferences_dark.png", height: 900, dark: true)
        let savedDraft = state.studioDraft
        state.studioDraft = ""
        state.selectedTab = .studio
        captureSnapshot(state: state, filename: "16_studio_empty.png", height: 780)
        state.studioDraft = savedDraft

        assert(state.selectedModelId == "gemini-3.5-flash-lite", "STT model must be gemini-3.5-flash-lite")
        assert(GeminiService.transcriptionModelId == "gemini-3.5-flash-lite", "STT model mismatch")
        assert(GeminiService.rewritingModelId == "gemini-3.5-flash-lite", "Rewriter model mismatch")
        print("  ✓ Fixed Single-Model AI Engine pipeline (Gemini 3.5 Flash-Lite) verified.")

        state.selectModel("gemini-3.5-flash-lite")
        state.selectedTab = .studio
        state.pillState = .resting
        state.isModelListExpanded = false
        state.isStylePresetsExpanded = false
        state.isPromptEditorExpanded = false
        state.isShortcutSettingsExpanded = false
        print("\n🎉 All 17 macOS Reference UI Screens Generated Successfully into macos/ui/!")
    }

    @MainActor
    private static func resolveUIDirectory() -> URL {
        let fm = FileManager.default
        let cwd = URL(fileURLWithPath: fm.currentDirectoryPath, isDirectory: true)
        let directPackage = cwd.appendingPathComponent("Package.swift")
        if fm.fileExists(atPath: directPackage.path) && cwd.lastPathComponent == "macos" {
            return cwd.appendingPathComponent("ui", isDirectory: true)
        }
        return cwd.appendingPathComponent("macos/ui", isDirectory: true)
    }

    @MainActor
    private static func captureSnapshot(state: AppState, filename: String, width: CGFloat = 1180, height: CGFloat = 780, dark: Bool = false) {
        let uiDir = resolveUIDirectory()
        try? FileManager.default.createDirectory(at: uiDir, withIntermediateDirectories: true)
        let target = uiDir.appendingPathComponent(filename)
        let hubView = HubWindowView(appState: state)
            .frame(width: width, height: height)
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: width, height: height),
            styleMask: [.titled, .closable, .fullSizeContentView],
            backing: .buffered,
            defer: false
        )
        window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
        window.backgroundColor = SvaramTokens.nsBgCanvas
        let hostingController = NSHostingController(rootView: hubView)
        window.contentViewController = hostingController
        window.layoutIfNeeded()
        if let view = window.contentView {
            view.layoutSubtreeIfNeeded()
            if let rep = view.bitmapImageRepForCachingDisplay(in: view.bounds) {
                view.cacheDisplay(in: view.bounds, to: rep)
                if let png = rep.representation(using: .png, properties: [:]) {
                    try? png.write(to: target)
                    print("  ✓ Captured UI Snapshot: \(filename)")
                }
            }
        }
    }

    @MainActor
    private static func capturePillSnapshot(state: AppState, filename: String) {
        let uiDir = resolveUIDirectory()
        try? FileManager.default.createDirectory(at: uiDir, withIntermediateDirectories: true)
        let target = uiDir.appendingPathComponent(filename)
        let pillView = StatusPillView(appState: state)
            .padding(10)
        let rect = NSRect(x: 0, y: 0, width: 380, height: 68)
        let window = NSWindow(
            contentRect: rect,
            styleMask: [.borderless],
            backing: .buffered,
            defer: false
        )
        window.isOpaque = false
        window.backgroundColor = .clear
        window.appearance = NSAppearance(named: .darkAqua)
        let hostingController = NSHostingController(rootView: pillView)
        window.contentViewController = hostingController
        window.layoutIfNeeded()
        if let view = window.contentView {
            view.layoutSubtreeIfNeeded()
            if let rep = view.bitmapImageRepForCachingDisplay(in: view.bounds) {
                view.cacheDisplay(in: view.bounds, to: rep)
                if let png = rep.representation(using: .png, properties: [:]) {
                    try? png.write(to: target)
                    print("  ✓ Captured Pill Snapshot: \(filename)")
                }
            }
        }
    }
}
#endif
