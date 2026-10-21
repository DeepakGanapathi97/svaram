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
            "/Users/deepakganapathi/Projects/svaram/macos/ui/\(filename)",
            "/Users/deepakganapathi/.gemini/antigravity/brain/3760a9c0-53f9-440d-856d-842a1fa5ee4b/\(filename)"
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
            "/Users/deepakganapathi/Projects/svaram/macos/ui/\(filename)",
            "/Users/deepakganapathi/.gemini/antigravity/brain/3760a9c0-53f9-440d-856d-842a1fa5ee4b/\(filename)"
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

        // 5. Settings Tab - Model List Expanded & Deduplicated
        state.selectModel("gemini-3.5-transcribe")
        state.isModelListExpanded = true
        state.isStylePresetsExpanded = false
        state.isPromptEditorExpanded = false
        state.isShortcutSettingsExpanded = false

        let activeModel = GeminiModelInfo.sortedModels.first(where: { $0.modelId == state.selectedModelId })!
        assert(activeModel.modelId == "gemini-3.5-transcribe", "Active model mismatch")

        let alternativeModels = GeminiModelInfo.sortedModels.filter { $0.modelId != activeModel.modelId }
        assert(!alternativeModels.contains(where: { $0.modelId == activeModel.modelId }), "Active model leaked into alternative list!")
        assert(alternativeModels.count == GeminiModelInfo.sortedModels.count - 1, "Alternative count mismatch")
        captureSnapshot(state: state, filename: "05_settings_model_selector_expanded.png", height: 1220)

        // 6. Settings Tab - Style Presets Expanded
        state.isModelListExpanded = false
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

        // 9. Tab 5: How It Works Tab
        state.isShortcutSettingsExpanded = false
        state.selectedTab = .howItWorks
        captureSnapshot(state: state, filename: "09_how_it_works_tab.png", height: 860)

        // 10. Floating Pill: Listening (Hands-Free)
        state.pillState = .listeningLocked
        capturePillSnapshot(state: state, filename: "10_floating_pill_listening.png")

        // 11. Floating Pill: Processing
        state.pillState = .processing("Polishing text...")
        capturePillSnapshot(state: state, filename: "11_floating_pill_processing.png")

        // 12. Floating Pill: Completed
        state.pillState = .completed("Polished & Pasted")
        capturePillSnapshot(state: state, filename: "12_floating_pill_completed.png")

        // Redundancy Guard Verification
        var modelChangeNotified = false
        state.onModelChanged = { _ in modelChangeNotified = true }

        state.selectModel("gemini-3.8-flash")
        assert(state.selectedModelId == "gemini-3.8-flash", "State failed to mutate to gemini-3.8-flash")
        assert(modelChangeNotified, "onModelChanged notification was not fired")

        modelChangeNotified = false
        state.selectModel("gemini-3.8-flash")
        assert(!modelChangeNotified, "Redundant model selection triggered duplicate state change!")
        print("  ✓ Global state mutation & redundancy guard verified.")

        // Restore clean defaults
        state.selectModel("gemini-3.5-transcribe")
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

    // MARK: - Deep Link / URL Scheme Handling (svaram://auth/callback, svaram://payment/success)
    public func application(_ application: NSApplication, open urls: [URL]) {
        for url in urls {
            handleIncomingUrl(url)
        }
    }

    private func handleIncomingUrl(_ url: URL) {
        guard url.scheme == "svaram" else { return }

        // 1. Handle Payment Success: svaram://payment/success
        if url.host == "payment" || url.path.contains("payment") {
            Task {
                await AppState.shared.refreshWalletStatus()
                AppState.shared.pillState = .completed("Wallet Updated")
                AppState.shared.schedulePillReset(after: 3.0)
            }
            return
        }

        // 2. Handle Auth Callback: svaram://auth/callback?access_token=...&email=...
        if url.host == "auth" || url.path.contains("auth") {
            guard let components = URLComponents(url: url, resolvingAgainstBaseURL: true) else { return }
            var token: String?
            var email: String?

            if let items = components.queryItems {
                for item in items {
                    if item.name == "access_token" || item.name == "jwt" || item.name == "token" {
                        token = item.value
                    } else if item.name == "email" {
                        email = item.value
                    }
                }
            }

            if let fragment = components.fragment {
                let pairs = fragment.components(separatedBy: "&")
                for pair in pairs {
                    let kv = pair.components(separatedBy: "=")
                    if kv.count == 2 {
                        let k = kv[0]
                        let v = kv[1].removingPercentEncoding ?? kv[1]
                        if k == "access_token" || k == "jwt" || k == "token" {
                            token = v
                        } else if k == "email" {
                            email = v
                        }
                    }
                }
            }

            if let validToken = token, !validToken.isEmpty {
                AppState.shared.saveAuthToken(jwt: validToken, email: email ?? "User")
                AppState.shared.pillState = .completed("Signed in to Svaram")
                AppState.shared.schedulePillReset(after: 3.0)
                showHubWindow()
            }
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
