// macOS/Sources/Svaram/SvaramApp.swift
// Main entry point for Svaram macOS and automated UI validation harness.

import SwiftUI
import AppKit

@main
public struct SvaramMain {
    public static func main() {
        if CommandLine.arguments.contains("--validate-ui") {
            runUIValidation()
            exit(0)
        }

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

    @MainActor
    private static func captureSnapshot(state: AppState, filename: String, height: CGFloat = 860) {
        let targets = [
            "/Users/deepakganapathi/Projects/svaram/macOS/ui/\(filename)",
            "/Users/deepakganapathi/Projects/svaram/macos/ui/\(filename)"
        ]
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
                    for path in targets {
                        try? png.write(to: URL(fileURLWithPath: path))
                    }
                    print("  ✓ Captured UI Snapshot: \(filename)")
                }
            }
        }
    }

    @MainActor
    private static func capturePillSnapshot(state: AppState, filename: String) {
        let targets = [
            "/Users/deepakganapathi/Projects/svaram/macOS/ui/\(filename)",
            "/Users/deepakganapathi/Projects/svaram/macos/ui/\(filename)"
        ]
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
                    for path in targets {
                        try? png.write(to: URL(fileURLWithPath: path))
                    }
                    print("  ✓ Captured Pill Snapshot: \(filename)")
                }
            }
        }
    }

    @MainActor
    private static func runUIValidation() {
        print("==> Running Automated macOS UI Screen Capture & Reference Generation...")
        let state = AppState.shared
        state.showDailyStatistics = true
        state.showDailyPricing = true

        if state.todayUsage.audioDurationSeconds < 1.0 {
            state.recordUsageEvent(
                audioDurationSeconds: 1701.0,
                inputTokens: 4200,
                outputTokens: 2100,
                wordCount: 3586,
                isPolished: true
            )
        }

        // 1. Tab 1: Record Tab
        state.selectedTab = .record
        state.selectedMode = .structuredPrompt
        captureSnapshot(state: state, filename: "01_record_tab.png", height: 860)

        // 2. Tab 2: History Tab
        state.selectedTab = .history
        captureSnapshot(state: state, filename: "02_history_tab.png", height: 860)

        // 3. Tab 3: Dictionaries Tab
        state.selectedTab = .dictionaries
        captureSnapshot(state: state, filename: "03_dictionaries_tab.png", height: 860)

        // 4. Tab 4: Settings Tab - Compact Default
        state.selectedTab = .settings
        state.selectedMode = .polish
        state.isModelListExpanded = false
        state.isStylePresetsExpanded = false
        state.isPromptEditorExpanded = false
        state.isShortcutSettingsExpanded = false
        captureSnapshot(state: state, filename: "04_settings_compact_default.png", height: 1080)

        // 4b. Settings Tab - Direct Verbatim Mode
        state.selectedMode = .direct
        captureSnapshot(state: state, filename: "04b_settings_direct_verbatim_mode.png", height: 1080)
        state.selectedMode = .polish

        // 6. Settings Tab - Style Presets Expanded
        state.isStylePresetsExpanded = true
        captureSnapshot(state: state, filename: "06_settings_style_presets_expanded.png", height: 1180)

        // 7. Settings Tab - Prompt Template Editor Expanded
        state.isStylePresetsExpanded = false
        state.isPromptEditorExpanded = true
        captureSnapshot(state: state, filename: "07_settings_prompt_editor_expanded.png", height: 1220)

        // 8. Settings Tab - Shortcuts & Diagnostics Expanded
        state.isPromptEditorExpanded = false
        state.isShortcutSettingsExpanded = true
        captureSnapshot(state: state, filename: "08_settings_shortcuts_and_diagnostics_expanded.png", height: 1180)

        // 9. Tab 5: Help Tab (UX-18)
        state.isShortcutSettingsExpanded = false
        state.selectedTab = .howItWorks
        captureSnapshot(state: state, filename: "09_how_it_works_tab.png", height: 860)

        // 10. Floating Pill: Listening
        state.pillState = .listeningLocked
        capturePillSnapshot(state: state, filename: "10_floating_pill_listening.png")

        // 11. Floating Pill: Processing
        state.pillState = .processing("Polishing text...")
        capturePillSnapshot(state: state, filename: "11_floating_pill_processing.png")

        // 12. Floating Pill: Completed
        state.pillState = .completed("Polished & Pasted")
        capturePillSnapshot(state: state, filename: "12_floating_pill_completed.png")

        // Restore clean defaults
        state.selectedTab = .record
        state.pillState = .resting
        state.isModelListExpanded = false
        state.isStylePresetsExpanded = false
        state.isPromptEditorExpanded = false
        state.isShortcutSettingsExpanded = false
        print("\n🎉 macOS Reference UI Screens Generated Successfully!")
    }
}
