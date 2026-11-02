// macOS/Sources/Svaram/App/AppDelegate.swift
// Application lifecycle, deep-linking handler for auth callbacks, and status-bar coordination.

import SwiftUI
import AppKit

@MainActor
public final class SvaramAppDelegate: NSObject, NSApplicationDelegate, NSWindowDelegate, NSMenuDelegate {
    public var pillController: StatusPillWindowController?
    public var statusItem: NSStatusItem?
    public var hubWindow: NSWindow?
    private var balanceMenuItem: NSMenuItem?
    private var topUpMenuItem: NSMenuItem?
    private var modeParentItem: NSMenuItem?
    private var modeMenuItems: [NSMenuItem] = []
    private var togglePillItem: NSMenuItem?

    public func applicationDidFinishLaunching(_ notification: Notification) {
        let state = AppState.shared

        // Apply Svaram AppIcon explicitly to Dock & App Switcher
        if let iconPath = Bundle.main.path(forResource: "AppIcon", ofType: "icns"),
           let iconImage = NSImage(contentsOfFile: iconPath) {
            NSApp.applicationIconImage = iconImage
        }

        // Setup standard macOS Main Menu
        setupMainMenu()

        // Start the Non-Activating Floating Bottom Pill
        self.pillController = StatusPillWindowController(appState: state)

        // Setup the Menu Bar Status Item
        setupStatusBarItem()

        // Wire Open Hub callback
        state.onOpenHubRequested = { [weak self] in
            self?.showHubWindow()
        }

        // Check initial authentication and approval status
        Task { @MainActor in
            await AuthService.shared.checkInitialAuth()
        }

        // Open Svaram Window on launch
        showHubWindow()

        // Check Accessibility trust status
        state.accessibilityBridge.refreshTrustStatus()
        if !state.accessibilityBridge.isAccessibilityTrusted {
            state.accessibilityBridge.promptForAccessibilityPermission()
        }
    }

    // MARK: - Deep Link Authorization Callback (FND-14 / MAC-04)

    public func application(_ application: NSApplication, open urls: [URL]) {
        for url in urls {
            if url.scheme == SvaramConfig.callbackScheme {
                Task { @MainActor in
                    await AuthService.shared.handleCallbackURL(url)
                    showHubWindow()
                }
            }
        }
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
        window.backgroundColor = NSColor(SvaramTheme.canvasBg)
        window.contentViewController = hostingController
        window.center()
        window.isReleasedWhenClosed = false
        window.delegate = self
        window.orderFrontRegardless()
        window.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)

        self.hubWindow = window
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

        // Edit Menu (Enables standard keyboard operations)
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

    private func setupStatusBarItem() {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        if let button = item.button {
            button.image = NSImage(systemSymbolName: "waveform.and.mic", accessibilityDescription: "Svaram")
            button.title = " Svaram"
        }

        let menu = NSMenu()

        let balanceItem = NSMenuItem(
            title: "Svaram · \(AppState.shared.walletStore.totalMinutesRemaining) min left",
            action: nil,
            keyEquivalent: ""
        )
        balanceItem.isEnabled = false
        menu.addItem(balanceItem)
        self.balanceMenuItem = balanceItem

        let topUpItem = NSMenuItem(
            title: "Top up…",
            action: #selector(topUpAction),
            keyEquivalent: ""
        )
        topUpItem.target = self
        menu.addItem(topUpItem)
        self.topUpMenuItem = topUpItem

        menu.addItem(.separator())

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
        modeMenuItems.removeAll()
        for mode in OutputMode.allCases {
            let mItem = NSMenuItem(
                title: mode.title,
                action: #selector(selectModeAction(_:)),
                keyEquivalent: ""
            )
            mItem.representedObject = mode.rawValue
            mItem.target = self
            modeMenu.addItem(mItem)
            modeMenuItems.append(mItem)
        }
        let modeParent = NSMenuItem(title: "Default Output Style", action: nil, keyEquivalent: "")
        modeParent.submenu = modeMenu
        menu.addItem(modeParent)
        self.modeParentItem = modeParent

        menu.addItem(.separator())

        let togglePillItem = NSMenuItem(
            title: "Toggle Floating Bottom Pill",
            action: #selector(togglePillAction),
            keyEquivalent: ""
        )
        togglePillItem.target = self
        menu.addItem(togglePillItem)
        self.togglePillItem = togglePillItem

        menu.addItem(.separator())

        let quitItem = NSMenuItem(
            title: "Quit Svaram",
            action: #selector(quitAction),
            keyEquivalent: "q"
        )
        quitItem.target = self
        menu.addItem(quitItem)

        menu.delegate = self
        item.menu = menu
        self.statusItem = item
    }

    // MARK: - NSMenuDelegate (BUG-13)
    public func menuNeedsUpdate(_ menu: NSMenu) {
        let isSmart = AppState.shared.isSmartContextualPolishingEnabled
        if isSmart {
            // BUG-13: Disable style submenu with note "Auto (Smart)" while Smart Contextual is on
            modeParentItem?.title = "Default Output Style: Auto (Smart)"
            modeParentItem?.isEnabled = false
            for item in modeMenuItems {
                item.isEnabled = false
                item.state = .off
            }
        } else {
            modeParentItem?.title = "Default Output Style"
            modeParentItem?.isEnabled = true
            let currentMode = AppState.shared.selectedMode
            for item in modeMenuItems {
                item.isEnabled = true
                if let raw = item.representedObject as? String,
                   let mode = OutputMode(rawValue: raw) {
                    item.state = (mode == currentMode) ? .on : .off
                } else {
                    item.state = .off
                }
            }
        }

        togglePillItem?.state = AppState.shared.showFloatingPill ? .on : .off

        // Refresh balance in menu bar (MAC-06)
        let mins = AppState.shared.walletStore.totalMinutesRemaining
        balanceMenuItem?.title = "Svaram · \(mins) min left"
    }

    @objc private func topUpAction() {
        AppState.shared.openTopUp()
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
