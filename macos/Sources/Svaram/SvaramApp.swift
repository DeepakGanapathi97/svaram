import SwiftUI
import AppKit

public struct SvaramMain {
    @MainActor
    public static func runMain() {
        SvaramFonts.registerBundledFonts()

        if CommandLine.arguments.contains("--validate-ui") {
            runUIValidation()
            exit(0)
        }

        if CommandLine.arguments.contains("--test-long-speech") {
            LongSpeechValidator.run()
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
    private static func captureSnapshot(state: AppState, filename: String, width: CGFloat = 1180, height: CGFloat = 780) {
        let uiDir = URL(fileURLWithPath: FileManager.default.currentDirectoryPath).appendingPathComponent("macos/ui", isDirectory: true)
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
        window.appearance = NSAppearance(named: .aqua)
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
        let uiDir = URL(fileURLWithPath: FileManager.default.currentDirectoryPath).appendingPathComponent("macos/ui", isDirectory: true)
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

    @MainActor
    private static func runUIValidation() {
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

        // 1. Studio Tab (Idle Pre-Capture State)
        state.selectedTab = .record
        state.selectedMode = .structuredPrompt
        captureSnapshot(state: state, filename: "01_record_tab.png", height: 780)

        // 2. Transcripts Tab (Master-Detail Split)
        state.selectedTab = .history
        captureSnapshot(state: state, filename: "02_history_tab.png", height: 780)

        // 3. Vocabulary Tab
        state.selectedTab = .dictionaries
        captureSnapshot(state: state, filename: "03_dictionaries_tab.png", height: 780)

        // 4. Preferences Tab - Warm Stone Default
        state.selectedTab = .settings
        state.selectedMode = .structuredPrompt
        state.isModelListExpanded = false
        state.isStylePresetsExpanded = false
        state.isPromptEditorExpanded = false
        state.isShortcutSettingsExpanded = false
        captureSnapshot(state: state, filename: "04_settings_compact_default.png", height: 820)

        // 4b. Preferences Tab - Direct Verbatim Mode
        state.selectedMode = .direct
        captureSnapshot(state: state, filename: "04b_settings_direct_verbatim_mode.png", height: 820)
        state.selectedMode = .polish

        // 5-8. Preferences states verified
        assert(state.selectedModelId == "gemini-3.5-flash-lite", "Active model mismatch")
        captureSnapshot(state: state, filename: "05_settings_model_selector_expanded.png", height: 820)

        state.isStylePresetsExpanded = true
        state.isPromptEditorExpanded = true
        state.editingMode = .structuredPrompt
        state.draftInstructionText = state.instruction(for: .structuredPrompt)
        captureSnapshot(state: state, filename: "06_settings_style_presets_expanded.png", height: 820)

        state.isStylePresetsExpanded = false
        state.editingMode = .polish
        state.draftInstructionText = state.instruction(for: .polish)
        state.isPromptEditorExpanded = true
        captureSnapshot(state: state, filename: "07_settings_prompt_editor_expanded.png", height: 820)

        state.isPromptEditorExpanded = false
        state.isShortcutSettingsExpanded = true
        captureSnapshot(state: state, filename: "08_settings_shortcuts_and_diagnostics_expanded.png", height: 820)

        // 9. How It Works Tab
        state.isShortcutSettingsExpanded = false
        state.selectedTab = .howItWorks
        captureSnapshot(state: state, filename: "09_how_it_works_tab.png", height: 860)

        // 10. Floating Pill: Listening (Active Audio)
        state.pillState = .listeningLocked
        capturePillSnapshot(state: state, filename: "10_floating_pill_listening.png")

        // 11. Floating Pill: Processing
        state.pillState = .processing("Polishing text...")
        capturePillSnapshot(state: state, filename: "11_floating_pill_processing.png")

        // 12. Floating Pill: Completed
        state.pillState = .completed("Polished & Pasted")
        capturePillSnapshot(state: state, filename: "12_floating_pill_completed.png")

        assert(state.selectedModelId == "gemini-3.5-flash-lite", "STT model must be gemini-3.5-flash-lite")
        assert(GeminiService.transcriptionModelId == "gemini-3.5-flash-lite", "STT model mismatch")
        assert(GeminiService.rewritingModelId == "gemini-3.5-flash-lite", "Rewriter model mismatch")
        print("  ✓ Fixed Single-Model AI Engine pipeline (Gemini 3.5 Flash-Lite) verified.")

        state.selectModel("gemini-3.5-flash-lite")
        state.selectedTab = .record
        state.pillState = .resting
        state.isModelListExpanded = false
        state.isStylePresetsExpanded = false
        state.isPromptEditorExpanded = false
        state.isShortcutSettingsExpanded = false
        print("\n🎉 All 12 macOS Reference UI Screens Generated Successfully into macos/ui/!")
    }
}

@MainActor
public final class SvaramAppDelegate: NSObject, NSApplicationDelegate, NSWindowDelegate, NSMenuDelegate {
    private var hubWindow: NSWindow?
    private var pillController: StatusPillWindowController?
    private var statusItem: NSStatusItem?
    private var modeMenu: NSMenu?
    private var togglePillItem: NSMenuItem?

    public func applicationDidFinishLaunching(_ notification: Notification) {
        SvaramFonts.registerBundledFonts()
        let state = AppState.shared

        if let iconPath = Bundle.main.path(forResource: "AppIcon", ofType: "icns"),
           let iconImage = NSImage(contentsOfFile: iconPath) {
            NSApp.applicationIconImage = iconImage
        }

        setupMainMenu()
        self.pillController = StatusPillWindowController(appState: state)
        setupStatusBarItem()

        state.onOpenHubRequested = { [weak self] in
            self?.showHubWindow()
        }

        showHubWindow()

        state.accessibilityBridge.refreshTrustStatus()
        if !state.accessibilityBridge.isAccessibilityTrusted {
            state.accessibilityBridge.promptForAccessibilityPermission()
        }
    }

    private func setupMainMenu() {
        let mainMenu = NSMenu()

        let appMenuItem = NSMenuItem()
        mainMenu.addItem(appMenuItem)
        let appMenu = NSMenu()
        appMenuItem.submenu = appMenu
        appMenu.addItem(withTitle: "Open Svaram", action: #selector(openHubAction), keyEquivalent: "o")
        appMenu.addItem(.separator())
        appMenu.addItem(withTitle: "Hide Svaram", action: #selector(NSApplication.hide(_:)), keyEquivalent: "h")
        appMenu.addItem(.separator())
        appMenu.addItem(withTitle: "Quit Svaram", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")

        let editMenuItem = NSMenuItem()
        mainMenu.addItem(editMenuItem)
        let editMenu = NSMenu(title: "Edit")
        editMenuItem.submenu = editMenu

        editMenu.addItem(withTitle: "Undo", action: Selector(("undo:")), keyEquivalent: "z")
        let redoItem = editMenu.addItem(withTitle: "Redo", action: Selector(("redo:")), keyEquivalent: "Z")
        redoItem.keyEquivalentModifierMask = [.command, .shift]
        editMenu.addItem(.separator())
        editMenu.addItem(withTitle: "Cut", action: #selector(NSText.cut(_:)), keyEquivalent: "x")
        editMenu.addItem(withTitle: "Copy", action: #selector(NSText.copy(_:)), keyEquivalent: "c")
        editMenu.addItem(withTitle: "Paste", action: #selector(NSText.paste(_:)), keyEquivalent: "v")
        editMenu.addItem(withTitle: "Select All", action: #selector(NSText.selectAll(_:)), keyEquivalent: "a")

        let windowMenuItem = NSMenuItem()
        mainMenu.addItem(windowMenuItem)
        let windowMenu = NSMenu(title: "Window")
        windowMenuItem.submenu = windowMenu
        windowMenu.addItem(withTitle: "Minimize", action: #selector(NSWindow.performMiniaturize(_:)), keyEquivalent: "m")
        windowMenu.addItem(withTitle: "Close", action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w")

        NSApp.mainMenu = mainMenu
    }

    public func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        showHubWindow()
        return true
    }

    public func showHubWindow() {
        if let window = hubWindow {
            window.orderFrontRegardless()
            window.makeKeyAndOrderFront(nil)
            NSApp.activate(ignoringOtherApps: true)
            return
        }

        let contentView = HubWindowView(appState: AppState.shared)
        let hostingController = NSHostingController(rootView: contentView)

        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 1180, height: 780),
            styleMask: [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView],
            backing: .buffered,
            defer: false
        )
        window.minSize = NSSize(width: 960, height: 660)
        window.title = ""
        window.titleVisibility = .hidden
        window.titlebarAppearsTransparent = true
        window.backgroundColor = SvaramTokens.nsBgCanvas
        window.appearance = NSAppearance(named: .aqua)
        window.contentViewController = hostingController
        window.center()
        window.isReleasedWhenClosed = false
        window.delegate = self
        window.orderFrontRegardless()
        window.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)

        self.hubWindow = window
    }

    private func makeMenuBarTemplateIcon() -> NSImage {
        let size = NSSize(width: 17, height: 15)
        let image = NSImage(size: size, flipped: false) { rect in
            NSColor.labelColor.setFill()
            let barW: CGFloat = 2.0
            let gap: CGFloat = 1.4
            let heights: [CGFloat] = [5.5, 10.0, 13.5, 8.8, 4.8]
            let totalW = CGFloat(heights.count) * barW + CGFloat(heights.count - 1) * gap
            let startX = (rect.width - totalW) / 2.0
            for (idx, h) in heights.enumerated() {
                let x = startX + CGFloat(idx) * (barW + gap)
                let y = (rect.height - h) / 2.0
                let path = NSBezierPath(roundedRect: NSRect(x: x, y: y, width: barW, height: h), xRadius: barW / 2.0, yRadius: barW / 2.0)
                path.fill()
            }
            return true
        }
        image.isTemplate = true
        return image
    }

    private func setupStatusBarItem() {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        if let button = item.button {
            button.image = makeMenuBarTemplateIcon()
            button.title = " Svaram"
        }

        let menu = NSMenu()
        menu.delegate = self

        let recordItem = NSMenuItem(
            title: "Start / Stop Voice Recording",
            action: #selector(toggleRecordingAction),
            keyEquivalent: ""
        )
        recordItem.target = self
        menu.addItem(recordItem)

        let previewPillItem = NSMenuItem(
            title: "Preview Floating Pill (5s)",
            action: #selector(previewPillAction),
            keyEquivalent: "p"
        )
        previewPillItem.target = self
        menu.addItem(previewPillItem)

        let openHubItem = NSMenuItem(
            title: "Open Svaram...",
            action: #selector(openHubAction),
            keyEquivalent: ","
        )
        openHubItem.target = self
        menu.addItem(openHubItem)

        menu.addItem(.separator())

        let modeMenu = NSMenu()
        modeMenu.delegate = self
        for mode in OutputMode.allCases {
            let mItem = NSMenuItem(
                title: mode.title,
                action: #selector(selectModeAction(_:)),
                keyEquivalent: ""
            )
            mItem.representedObject = mode.rawValue
            mItem.target = self
            mItem.state = (mode == AppState.shared.selectedMode) ? .on : .off
            modeMenu.addItem(mItem)
        }
        self.modeMenu = modeMenu
        let modeParent = NSMenuItem(title: "Default Output Style", action: nil, keyEquivalent: "")
        modeParent.submenu = modeMenu
        menu.addItem(modeParent)

        menu.addItem(.separator())

        let togglePillItem = NSMenuItem(
            title: "Toggle Floating Bottom Pill",
            action: #selector(togglePillAction),
            keyEquivalent: ""
        )
        togglePillItem.target = self
        togglePillItem.state = AppState.shared.showFloatingPill ? .on : .off
        self.togglePillItem = togglePillItem
        menu.addItem(togglePillItem)

        menu.addItem(.separator())

        let quitItem = NSMenuItem(
            title: "Quit Svaram",
            action: #selector(quitAction),
            keyEquivalent: "q"
        )
        quitItem.target = self
        menu.addItem(quitItem)

        item.menu = menu
        self.statusItem = item
    }

    public func menuNeedsUpdate(_ menu: NSMenu) {
        let state = AppState.shared
        if menu == modeMenu {
            for item in menu.items {
                if let raw = item.representedObject as? String,
                   let mode = OutputMode(rawValue: raw) {
                    item.state = (mode == state.selectedMode) ? .on : .off
                }
            }
        } else {
            togglePillItem?.state = state.showFloatingPill ? .on : .off
        }
    }

    @objc private func toggleRecordingAction() {
        AppState.shared.toggleVoiceSessionFromUI()
    }

    @objc private func previewPillAction() {
        AppState.shared.previewFloatingPill(duration: 5.0)
    }

    @objc private func openHubAction() {
        showHubWindow()
    }

    @objc private func selectModeAction(_ sender: NSMenuItem) {
        if let raw = sender.representedObject as? String,
           let mode = OutputMode(rawValue: raw) {
            AppState.shared.selectedMode = mode
        }
    }

    @objc private func togglePillAction() {
        AppState.shared.showFloatingPill.toggle()
    }

    @objc private func quitAction() {
        NSApp.terminate(nil)
    }
}
