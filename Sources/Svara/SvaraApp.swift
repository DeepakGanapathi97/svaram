import SwiftUI
import AppKit

@main
public struct SvaraMain {
    public static func main() {
        let app = NSApplication.shared
        let delegate = SvaraAppDelegate()
        app.delegate = delegate
        app.setActivationPolicy(.regular)
        app.run()
    }
}

@MainActor
public final class SvaraAppDelegate: NSObject, NSApplicationDelegate, NSWindowDelegate {
    private var hubWindow: NSWindow?
    private var pillController: StatusPillWindowController?
    private var statusItem: NSStatusItem?

    public func applicationDidFinishLaunching(_ notification: Notification) {
        let state = AppState.shared

        // 1. Start the Non-Activating Floating Bottom Pill
        self.pillController = StatusPillWindowController(appState: state)

        // 2. Setup the Menu Bar Status Item
        setupStatusBarItem()

        // 3. Wire Open Hub callback
        state.onOpenHubRequested = { [weak self] in
            self?.showHubWindow()
        }

        // 4. Open Svara Window on launch
        showHubWindow()
    }

    public func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        if !flag {
            showHubWindow()
        }
        return true
    }

    public func showHubWindow() {
        if let window = hubWindow {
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
        window.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)

        self.hubWindow = window
    }

    private func setupStatusBarItem() {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        if let button = item.button {
            button.image = NSImage(systemSymbolName: "waveform.and.mic", accessibilityDescription: "Svara")
            button.title = " Svara"
        }

        let menu = NSMenu()

        let recordItem = NSMenuItem(
            title: "Start / Stop Voice Recording",
            action: #selector(toggleRecordingAction),
            keyEquivalent: ""
        )
        recordItem.target = self
        menu.addItem(recordItem)

        let openHubItem = NSMenuItem(
            title: "Open Svara...",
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
            title: "Quit Svara",
            action: #selector(quitAction),
            keyEquivalent: "q"
        )
        quitItem.target = self
        menu.addItem(quitItem)

        item.menu = menu
        self.statusItem = item
    }

    @objc private func toggleRecordingAction() {
        AppState.shared.toggleVoiceSessionFromUI()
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
            AppState.shared.useCustomModelId = false
            AppState.shared.selectedModelId = modelId
        }
    }

    @objc private func togglePillAction() {
        AppState.shared.showFloatingPill.toggle()
    }

    @objc private func quitAction() {
        NSApp.terminate(nil)
    }
}
