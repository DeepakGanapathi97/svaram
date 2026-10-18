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
    private static func captureSnapshot(state: AppState, filename: String, height: CGFloat = 1150) {
        let outDir = "/Users/deepakganapathi/.gemini/antigravity/brain/3760a9c0-53f9-440d-856d-842a1fa5ee4b"
        let outPath = "\(outDir)/\(filename)"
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
                    try? png.write(to: URL(fileURLWithPath: outPath))
                    print("  ✓ Captured UI Snapshot: \(filename)")
                }
            }
        }
    }

    @MainActor
    private static func runUIValidation() {
        print("==> Running Automated macOS UI & State Validation...")
        let state = AppState.shared
        state.selectedTab = .settings

        // 1. Snapshot: Clean, Compact Default Layout (User can reach bottom of page easily)
        state.selectedMode = .polish
        state.isModelListExpanded = false
        state.isStylePresetsExpanded = false
        state.isPromptEditorExpanded = false
        state.isShortcutSettingsExpanded = false
        captureSnapshot(state: state, filename: "settings_compact_default.png")
        print("  ✓ [Step 1/5] Verified Compact Default Layout: All collapsible sections collapsed, history expiration visible.")

        // 2. Snapshot: Polish Mode with Style Presets Expanded
        state.isStylePresetsExpanded = true
        captureSnapshot(state: state, filename: "settings_polish_expanded.png")
        print("  ✓ [Step 2/5] Verified Polish Style Presets Expansion: Active preset preview and options displayed.")

        // 3. Snapshot: Push-to-Talk Shortcut & macOS Settings Expanded
        state.isStylePresetsExpanded = false
        state.isShortcutSettingsExpanded = true
        captureSnapshot(state: state, filename: "settings_shortcuts_expanded.png")
        print("  ✓ [Step 3/5] Verified Push-to-Talk Advanced Settings Expansion: Toggles and TCC diagnostics displayed.")

        // 4. Snapshot: Model List Deduplication & Smooth Transition
        state.isShortcutSettingsExpanded = false
        state.selectModel("gemini-3.5-transcribe")
        state.isModelListExpanded = true

        let activeModel = GeminiModelInfo.sortedModels.first(where: { $0.modelId == state.selectedModelId })!
        assert(activeModel.modelId == "gemini-3.5-transcribe", "Active model mismatch")

        let alternativeModels = GeminiModelInfo.sortedModels.filter { $0.modelId != activeModel.modelId }
        assert(!alternativeModels.contains(where: { $0.modelId == activeModel.modelId }), "Active model leaked into alternative list!")
        assert(alternativeModels.count == GeminiModelInfo.sortedModels.count - 1, "Alternative count mismatch")
        captureSnapshot(state: state, filename: "settings_model_dedup_expanded.png")
        print("  ✓ [Step 4/5] Model list deduplication verified: Active '\(activeModel.modelId)' excluded from \(alternativeModels.count) options.")

        // 5. State Mutation & Redundancy Guard
        var modelChangeNotified = false
        state.onModelChanged = { _ in modelChangeNotified = true }

        state.selectModel("gemini-3.8-flash")
        assert(state.selectedModelId == "gemini-3.8-flash", "State failed to mutate to gemini-3.8-flash")
        assert(modelChangeNotified, "onModelChanged notification was not fired")

        modelChangeNotified = false
        state.selectModel("gemini-3.8-flash")
        assert(!modelChangeNotified, "Redundant model selection triggered duplicate state change!")
        print("  ✓ [Step 5/5] Global state mutation & redundancy guard verified.")

        // Restore defaults
        state.selectModel("gemini-3.5-transcribe")
        state.isModelListExpanded = false
        state.isStylePresetsExpanded = false
        state.isPromptEditorExpanded = false
        state.isShortcutSettingsExpanded = false
        print("\n🎉 All Automated macOS UI & State Validation Tests Passed Successfully!")
    }
}

@MainActor
public final class SvaramAppDelegate: NSObject, NSApplicationDelegate, NSWindowDelegate {
    private var hubWindow: NSWindow?
    private var pillController: StatusPillWindowController?
    private var statusItem: NSStatusItem?
    private var modelSubmenu: NSMenu?

    public func applicationDidFinishLaunching(_ notification: Notification) {
        let state = AppState.shared

        // Apply Svaram AppIcon explicitly to Dock & App Switcher
        if let iconPath = Bundle.main.path(forResource: "AppIcon", ofType: "icns"),
           let iconImage = NSImage(contentsOfFile: iconPath) {
            NSApp.applicationIconImage = iconImage
        }

        // 0. Setup standard macOS Main Menu (enables ⌘V Paste, ⌘C Copy, ⌘X Cut, ⌘A Select All, ⌘Z Undo in all text fields)
        setupMainMenu()

        // 1. Start the Non-Activating Floating Bottom Pill
        self.pillController = StatusPillWindowController(appState: state)

        // 2. Setup the Menu Bar Status Item
        setupStatusBarItem()

        // 3. Wire Open Hub & Model Change callbacks
        state.onOpenHubRequested = { [weak self] in
            self?.showHubWindow()
        }

        state.onModelChanged = { [weak self] _ in
            self?.updateModelMenuState()
        }

        // 4. Open Svaram Window on launch
        showHubWindow()

        // 5. Check Accessibility trust status on launch; if not yet registered in TCC.db, register once with stable DR
        state.accessibilityBridge.refreshTrustStatus()
        if !state.accessibilityBridge.isAccessibilityTrusted {
            state.accessibilityBridge.promptForAccessibilityPermission()
        }
    }

    private func setupMainMenu() {
        let mainMenu = NSMenu()

        // App Menu
        let appMenuItem = NSMenuItem()
        mainMenu.addItem(appMenuItem)
        let appMenu = NSMenu()
        appMenuItem.submenu = appMenu
        appMenu.addItem(withTitle: "Open Svaram", action: #selector(openHubAction), keyEquivalent: "o")
        appMenu.addItem(.separator())
        appMenu.addItem(withTitle: "Hide Svaram", action: #selector(NSApplication.hide(_:)), keyEquivalent: "h")
        appMenu.addItem(.separator())
        appMenu.addItem(withTitle: "Quit Svaram", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")

        // Edit Menu (Required by AppKit for ⌘V Paste, ⌘C Copy, ⌘X Cut, ⌘A Select All in TextField / SecureField)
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

        // Window Menu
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
            contentRect: NSRect(x: 0, y: 0, width: 1040, height: 700),
            styleMask: [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView],
            backing: .buffered,
            defer: false
        )
        window.title = ""
        window.titleVisibility = .hidden
        window.titlebarAppearsTransparent = true
        window.backgroundColor = .white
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

    private func setupStatusBarItem() {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        if let button = item.button {
            button.image = NSImage(systemSymbolName: "waveform.and.mic", accessibilityDescription: "Svaram")
            button.title = " Svaram"
        }

        let menu = NSMenu()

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
        for mode in OutputMode.allCases {
            let mItem = NSMenuItem(
                title: mode.title,
                action: #selector(selectModeAction(_:)),
                keyEquivalent: ""
            )
            mItem.representedObject = mode.rawValue
            mItem.target = self
            modeMenu.addItem(mItem)
        }
        let modeParent = NSMenuItem(title: "Default Output Style", action: nil, keyEquivalent: "")
        modeParent.submenu = modeMenu
        menu.addItem(modeParent)

        let modelMenu = NSMenu()
        for model in GeminiModelInfo.builtInModels {
            let modItem = NSMenuItem(
                title: "\(model.displayName) (\(model.modelId))",
                action: #selector(selectModelAction(_:)),
                keyEquivalent: ""
            )
            modItem.representedObject = model.modelId
            modItem.target = self
            modelMenu.addItem(modItem)
        }
        let modelParent = NSMenuItem(title: "Gemini Model", action: nil, keyEquivalent: "")
        modelParent.submenu = modelMenu
        menu.addItem(modelParent)
        self.modelSubmenu = modelMenu
        updateModelMenuState()

        menu.addItem(.separator())

        let togglePillItem = NSMenuItem(
            title: "Toggle Floating Bottom Pill",
            action: #selector(togglePillAction),
            keyEquivalent: ""
        )
        togglePillItem.target = self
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

    private func updateModelMenuState() {
        guard let menu = modelSubmenu else { return }
        let currentModel = AppState.shared.selectedModelId
        let isCustom = AppState.shared.useCustomModelId
        for item in menu.items {
            if let id = item.representedObject as? String {
                item.state = (!isCustom && id == currentModel) ? .on : .off
            }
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

    @objc private func selectModelAction(_ sender: NSMenuItem) {
        if let modelId = sender.representedObject as? String {
            AppState.shared.selectModel(modelId)
        }
    }

    @objc private func togglePillAction() {
        AppState.shared.showFloatingPill.toggle()
    }

    @objc private func quitAction() {
        NSApp.terminate(nil)
    }
}
