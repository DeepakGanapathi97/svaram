// macOS/Sources/Svaram/SvaramApp.swift
// Main entry point for Svaram macOS and automated UI validation harness.

import SwiftUI
import AppKit

@main
public struct SvaramMain {
    public static func main() {
        #if DEBUG
        if CommandLine.arguments.contains("--validate-ui") {
            runUIValidation()
            exit(0)
        }
        #endif

        let bundleId = Bundle.main.bundleIdentifier ?? "com.deepakganapathi.svaram"
        let myPID = ProcessInfo.processInfo.processIdentifier
        let runningApps = NSRunningApplication.runningApplications(withBundleIdentifier: bundleId)
        for other in runningApps where other.processIdentifier != myPID {
            other.activate()
            exit(0)
        }

        let app = NSApplication.shared
        let delegate = SvaramAppDelegate()
        app.delegate = delegate
        app.setActivationPolicy(.regular)
        app.run()
    }

#if DEBUG
    @MainActor
    private static func captureSnapshot(state: AppState, outputDirectory: URL, filename: String, height: CGFloat = 860) {
        let target = outputDirectory.appendingPathComponent(filename)
        let hubView = HubWindowView(appState: state)
            .frame(width: 1040, height: height)
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 1040, height: height),
            styleMask: [.titled, .closable, .fullSizeContentView],
            backing: .buffered,
            defer: false
        )
        let hostingController = NSHostingController(rootView: hubView)
        window.contentViewController = hostingController
        window.layoutIfNeeded()
        if let view = window.contentView {
            view.layoutSubtreeIfNeeded()
            if let rep = view.bitmapImageRepForCachingDisplay(in: view.bounds) {
                view.cacheDisplay(in: view.bounds, to: rep)
                if let png = rep.representation(using: .png, properties: [:]) {
                    try? png.write(to: target)
                    print("  ✓ Captured UI Snapshot: \(filename) -> \(target.path)")
                }
            }
        }
    }

    @MainActor
    private static func capturePillSnapshot(state: AppState, outputDirectory: URL, filename: String) {
        let target = outputDirectory.appendingPathComponent(filename)
        let pillView = StatusPillView(appState: state)
            .padding(16)
        let rect = NSRect(x: 0, y: 0, width: 440, height: 90)
        let window = NSWindow(
            contentRect: rect,
            styleMask: [.borderless],
            backing: .buffered,
            defer: false
        )
        window.isOpaque = false
        window.backgroundColor = .clear
        let hostingController = NSHostingController(rootView: pillView)
        window.contentViewController = hostingController
        window.layoutIfNeeded()
        if let view = window.contentView {
            view.layoutSubtreeIfNeeded()
            if let rep = view.bitmapImageRepForCachingDisplay(in: view.bounds) {
                view.cacheDisplay(in: view.bounds, to: rep)
                if let png = rep.representation(using: .png, properties: [:]) {
                    try? png.write(to: target)
                    print("  ✓ Captured Pill Snapshot: \(filename) -> \(target.path)")
                }
            }
        }
    }

    @MainActor
    private static func runUIValidation() {
        print("==> Running Automated macOS UI Screen Capture & Reference Generation...")

        // SEC-22: Parse --output <directory> or default to an isolated temporary directory.
        // Never write to hardcoded developer paths or user's Application Support.
        let outputDirectory: URL
        let args = CommandLine.arguments
        if let idx = args.firstIndex(of: "--output"), idx + 1 < args.count {
            outputDirectory = URL(fileURLWithPath: args[idx + 1])
        } else {
            let tempDir = URL(fileURLWithPath: NSTemporaryDirectory()).appendingPathComponent("svaram_ui_validation_\(UUID().uuidString)", isDirectory: true)
            outputDirectory = tempDir
        }
        try? FileManager.default.createDirectory(at: outputDirectory, withIntermediateDirectories: true)
        print("  -> Snapshot output directory: \(outputDirectory.path)")

        // SEC-22: Ephemeral in-memory environment and stores that never mutate real user data
        let ephemeralSuite = "svaram-ephemeral-validation-\(UUID().uuidString)"
        let ephemeralDefaults = UserDefaults(suiteName: ephemeralSuite) ?? .standard
        let tempStoreDir = URL(fileURLWithPath: NSTemporaryDirectory()).appendingPathComponent("svaram_temp_store_\(UUID().uuidString)", isDirectory: true)
        try? FileManager.default.createDirectory(at: tempStoreDir, withIntermediateDirectories: true)

        let settings = SettingsStore(userDefaults: ephemeralDefaults)
        let history = HistoryStore(fileURL: tempStoreDir.appendingPathComponent("history.json"))
        let dictionary = DictionaryStore(userDefaults: ephemeralDefaults)
        let wallet = WalletStore(fileURL: tempStoreDir.appendingPathComponent("usage.json"))

        let env = AppEnvironment(
            settings: settings,
            history: history,
            dictionary: dictionary,
            wallet: wallet
        )
        let state = AppState(env: env)
        state.showDailyStatistics = true

        state.recordUsageEvent(
            audioDurationSeconds: 1701.0,
            inputTokens: 4200,
            outputTokens: 2100,
            wordCount: 3586,
            isPolished: true
        )

        // 1. Tab 1: Record Tab
        state.selectedTab = .record
        state.selectedMode = .structuredPrompt
        captureSnapshot(state: state, outputDirectory: outputDirectory, filename: "01_record_tab.png", height: 860)

        // 2. Tab 2: History Tab
        state.selectedTab = .history
        captureSnapshot(state: state, outputDirectory: outputDirectory, filename: "02_history_tab.png", height: 860)

        // 3. Tab 3: Dictionaries Tab
        state.selectedTab = .dictionaries
        captureSnapshot(state: state, outputDirectory: outputDirectory, filename: "03_dictionaries_tab.png", height: 860)

        // 3b. Tab: Wallet Tab (MAC-06)
        state.selectedTab = .wallet
        captureSnapshot(state: state, outputDirectory: outputDirectory, filename: "03b_wallet_tab.png", height: 860)

        // 4. Tab 4: Settings Tab - Compact Default
        state.selectedTab = .settings
        state.selectedMode = .polish
        state.isModelListExpanded = false
        state.isStylePresetsExpanded = false
        state.isPromptEditorExpanded = false
        state.isShortcutSettingsExpanded = false
        captureSnapshot(state: state, outputDirectory: outputDirectory, filename: "04_settings_compact_default.png", height: 1080)

        // 4b. Settings Tab - Direct Verbatim Mode
        state.selectedMode = .direct
        captureSnapshot(state: state, outputDirectory: outputDirectory, filename: "04b_settings_direct_verbatim_mode.png", height: 1080)
        state.selectedMode = .polish

        // 6. Settings Tab - Style Presets Expanded
        state.isStylePresetsExpanded = true
        captureSnapshot(state: state, outputDirectory: outputDirectory, filename: "06_settings_style_presets_expanded.png", height: 1180)

        // 7. Settings Tab - Prompt Template Editor Expanded
        state.isStylePresetsExpanded = false
        state.isPromptEditorExpanded = true
        captureSnapshot(state: state, outputDirectory: outputDirectory, filename: "07_settings_prompt_editor_expanded.png", height: 1220)

        // 8. Settings Tab - Shortcuts & Diagnostics Expanded
        state.isPromptEditorExpanded = false
        state.isShortcutSettingsExpanded = true
        captureSnapshot(state: state, outputDirectory: outputDirectory, filename: "08_settings_shortcuts_and_diagnostics_expanded.png", height: 1180)

        // 9. Tab 5: Help Tab (UX-18)
        state.isShortcutSettingsExpanded = false
        state.selectedTab = .howItWorks
        captureSnapshot(state: state, outputDirectory: outputDirectory, filename: "09_how_it_works_tab.png", height: 860)

        // 10. Floating Pill: Listening
        state.pillState = .listeningLocked
        capturePillSnapshot(state: state, outputDirectory: outputDirectory, filename: "10_floating_pill_listening.png")

        // 11. Floating Pill: Processing
        state.pillState = .processing("Polishing text...")
        capturePillSnapshot(state: state, outputDirectory: outputDirectory, filename: "11_floating_pill_processing.png")

        // 12. Floating Pill: Completed
        state.pillState = .completed("Polished & Pasted")
        capturePillSnapshot(state: state, outputDirectory: outputDirectory, filename: "12_floating_pill_completed.png")

        // Ephemeral cleanup
        try? FileManager.default.removeItem(at: tempStoreDir)
        ephemeralDefaults.removePersistentDomain(forName: ephemeralSuite)

        print("\n🎉 macOS Reference UI Screens Generated Successfully in \(outputDirectory.path)!")
    }
#endif
}
