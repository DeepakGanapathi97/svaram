import SwiftUI
import AppKit

public struct SvaramMain {
    @MainActor
    public static func runMain() {
        SvaramFonts.registerBundledFonts()

        #if DEBUG
        if CommandLine.arguments.contains("--validate-ui") {
            UIValidationHarness.run()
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
}

@MainActor
public final class SvaramAppDelegate: NSObject, NSApplicationDelegate, NSWindowDelegate, NSMenuDelegate {
    private var hubWindow: NSWindow?
    private var toolbarController: HubToolbarController?
    private var pillController: StatusPillWindowController?
    private var statusItem: NSStatusItem?
    private var modeMenu: NSMenu?
    private var togglePillItem: NSMenuItem?
    private var terminationSignalSource: DispatchSourceSignal?

    public func applicationDidFinishLaunching(_ notification: Notification) {
        SvaramFonts.registerBundledFonts()
        let state = AppState.shared
        installTerminationSignalHandler()
        applyAppearance(state.appearance)
        state.onAppearanceChanged = { [weak self] preference in
            self?.applyAppearance(preference)
        }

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

        state.prepareLaunchTab()
        showHubWindow()

        // New users grant permissions from Setup; afterwards, remind only if pasting is still blocked.
        state.refreshAccessibilityTrustStatus()
        if state.hasCompletedSetup && !state.isAccessibilityTrusted {
            state.promptForAccessibilityPermission()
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

        let viewMenuItem = NSMenuItem()
        mainMenu.addItem(viewMenuItem)
        let viewMenu = NSMenu(title: "View")
        viewMenuItem.submenu = viewMenu
        let fullScreenItem = viewMenu.addItem(withTitle: "Enter Full Screen", action: #selector(NSWindow.toggleFullScreen(_:)), keyEquivalent: "f")
        fullScreenItem.keyEquivalentModifierMask = [.command, .control]

        let windowMenuItem = NSMenuItem()
        mainMenu.addItem(windowMenuItem)
        let windowMenu = NSMenu(title: "Window")
        windowMenuItem.submenu = windowMenu
        windowMenu.addItem(withTitle: "Minimize", action: #selector(NSWindow.performMiniaturize(_:)), keyEquivalent: "m")
        windowMenu.addItem(withTitle: "Zoom", action: #selector(NSWindow.performZoom(_:)), keyEquivalent: "")
        windowMenu.addItem(withTitle: "Close", action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w")
        NSApp.windowsMenu = windowMenu

        let helpMenuItem = NSMenuItem()
        mainMenu.addItem(helpMenuItem)
        let helpMenu = NSMenu(title: "Help")
        helpMenuItem.submenu = helpMenu
        helpMenu.addItem(withTitle: "Svaram Setup", action: #selector(openSetupAction), keyEquivalent: "")
        NSApp.helpMenu = helpMenu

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

        let contentView = HubWindowView(appState: AppState.shared, showsTopBar: false)
        let hostingController = NSHostingController(rootView: contentView)
        // The window owns its size; SwiftUI must not shrink it to the content's minimum.
        hostingController.sizingOptions = []

        // Open at a size that fits the screen (at most 90% of it), then restore the user's last size.
        let visible = NSScreen.main?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1440, height: 900)
        let width = min(1100, (visible.width * 0.9).rounded())
        let height = min(720, (visible.height * 0.9).rounded())
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: width, height: height),
            styleMask: [.titled, .closable, .miniaturizable, .resizable],
            backing: .buffered,
            defer: false
        )
        window.minSize = NSSize(width: 900, height: 600)
        window.title = "Svaram"
        window.titleVisibility = .hidden
        window.titlebarAppearsTransparent = true
        window.titlebarSeparatorStyle = .line
        // The title bar area shows the surface color; the appearance follows NSApp (System, Light or Dark).
        window.backgroundColor = SvaramTokens.nsBgSurface
        window.collectionBehavior.insert(.fullScreenPrimary)
        window.contentViewController = hostingController
        window.setContentSize(NSSize(width: width, height: height))

        // Native toolbar: window buttons align with the brand, empty space drags and double-click zooms.
        let toolbarController = HubToolbarController(appState: AppState.shared)
        window.toolbar = toolbarController.makeToolbar()
        window.toolbarStyle = .unified
        self.toolbarController = toolbarController

        window.center()
        window.setFrameAutosaveName("SvaramMainWindow")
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

    @objc private func openSetupAction() {
        AppState.shared.openSetup()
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

    // MARK: - Appearance

    /// Applies the hub theme app-wide; adaptive token colors resolve from `NSApp.appearance`.
    private func applyAppearance(_ preference: AppearancePreference) {
        switch preference {
        case .system: NSApp.appearance = nil
        case .light: NSApp.appearance = NSAppearance(named: .aqua)
        case .dark: NSApp.appearance = NSAppearance(named: .darkAqua)
        }
    }

    // MARK: - Quit without losing a dictation

    /// Quitting while a dictation is still formatting waits for it to paste, up to a timeout.
    public func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        let state = AppState.shared
        guard state.isProcessingDictation else { return .terminateNow }
        Task { @MainActor in
            _ = await state.waitForPendingDictations(timeout: AppState.quitDeferralTimeoutSeconds)
            NSApp.reply(toApplicationShouldTerminate: true)
        }
        return .terminateLater
    }

    /// Routes SIGTERM (used by build_app.sh and `kill`) through the normal quit path so the
    /// deferral above applies instead of the process dying mid-dictation.
    private func installTerminationSignalHandler() {
        signal(SIGTERM, SIG_IGN)
        let source = DispatchSource.makeSignalSource(signal: SIGTERM, queue: .main)
        source.setEventHandler {
            NSApp.terminate(nil)
        }
        source.resume()
        terminationSignalSource = source
    }
}

// MARK: - Hub toolbar

/// Hosts the brand, the section tabs (centered) and the usage/help controls as native toolbar items.
@MainActor
final class HubToolbarController: NSObject, NSToolbarDelegate {
    private static let brandId = NSToolbarItem.Identifier("svaram.brand")
    private static let tabsId = NSToolbarItem.Identifier("svaram.tabs")
    private static let trailingId = NSToolbarItem.Identifier("svaram.trailing")

    private let appState: AppState

    init(appState: AppState) {
        self.appState = appState
    }

    func makeToolbar() -> NSToolbar {
        let toolbar = NSToolbar(identifier: "SvaramHubToolbar")
        toolbar.delegate = self
        toolbar.displayMode = .iconOnly
        toolbar.allowsUserCustomization = false
        toolbar.centeredItemIdentifiers = [Self.tabsId]
        return toolbar
    }

    func toolbarDefaultItemIdentifiers(_ toolbar: NSToolbar) -> [NSToolbarItem.Identifier] {
        [Self.brandId, .flexibleSpace, Self.tabsId, .flexibleSpace, Self.trailingId]
    }

    func toolbarAllowedItemIdentifiers(_ toolbar: NSToolbar) -> [NSToolbarItem.Identifier] {
        toolbarDefaultItemIdentifiers(toolbar)
    }

    func toolbar(_ toolbar: NSToolbar, itemForItemIdentifier itemIdentifier: NSToolbarItem.Identifier, willBeInsertedIntoToolbar flag: Bool) -> NSToolbarItem? {
        let item = NSToolbarItem(itemIdentifier: itemIdentifier)
        item.isBordered = false
        switch itemIdentifier {
        case Self.brandId:
            item.view = hosting(TopBarBrandView(appState: appState))
            item.label = "Svaram"
        case Self.tabsId:
            item.view = hosting(TopBarTabsView(appState: appState))
            item.label = "Sections"
        case Self.trailingId:
            item.view = hosting(TopBarTrailingView(appState: appState))
            item.label = "Usage and help"
        default:
            return nil
        }
        return item
    }

    private func hosting<V: View>(_ view: V) -> NSView {
        let host = NSHostingView(rootView: view)
        host.sizingOptions = [.intrinsicContentSize]
        return host
    }
}
