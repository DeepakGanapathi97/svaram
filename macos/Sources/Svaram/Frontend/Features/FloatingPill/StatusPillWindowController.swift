import SwiftUI
import AppKit
import SvaramModels
import SvaramState

/// Borderless, non-activating floating NSPanel that never steals keyboard focus from the target app.
public final class NonActivatingStatusPanel: NSPanel {
    public init(contentRect: NSRect) {
        super.init(
            contentRect: contentRect,
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false
        )

        self.isFloatingPanel = true
        self.level = .statusBar
        self.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        self.isOpaque = false
        self.backgroundColor = .clear
        self.hasShadow = false
        self.hidesOnDeactivate = false
        self.isMovableByWindowBackground = false

        let selector = NSSelectorFromString("_setPreventsActivation:")
        if self.responds(to: selector) {
            self.perform(selector, with: NSNumber(value: true))
        }
    }

    public override var canBecomeKey: Bool { false }
    public override var canBecomeMain: Bool { false }
}

/// Manages the lifecycle and bottom-center screen positioning of Svaram's floating dictation pill.
@MainActor
public final class StatusPillWindowController {
    private var panel: NonActivatingStatusPanel?
    private let appState: AppState

    public init(appState: AppState) {
        self.appState = appState
        setupPanel()
    }

    public static let panelSize = CGSize(width: 360, height: 58)
    public static let bottomOffset: CGFloat = 34

    private func setupPanel() {
        let size = Self.panelSize
        let rect = NSRect(origin: .zero, size: size)

        let panel = NonActivatingStatusPanel(contentRect: rect)
        panel.hasShadow = false
        panel.isOpaque = false
        panel.backgroundColor = .clear
        panel.invalidateShadow()

        let hostingView = NSHostingView(rootView: StatusPillView(appState: appState))
        hostingView.frame = rect
        hostingView.wantsLayer = true
        hostingView.layer?.backgroundColor = NSColor.clear.cgColor
        panel.contentView = hostingView

        positionAtBottomCenter(panel: panel, size: size)
        self.panel = panel
        panel.orderOut(nil)

        appState.onFloatingPillVisibilityChanged = { [weak self] visible in
            guard let self = self, let panel = self.panel else { return }
            if visible && self.appState.pillState != .resting {
                self.reposition()
                panel.alphaValue = 1.0
                panel.orderFrontRegardless()
            } else {
                panel.orderOut(nil)
            }
        }
    }

    public func reposition() {
        guard let panel = panel else { return }
        positionAtBottomCenter(panel: panel, size: Self.panelSize)
    }

    private func positionAtBottomCenter(panel: NSPanel, size: CGSize) {
        let mouseLocation = NSEvent.mouseLocation
        let screen = NSScreen.screens.first(where: { NSMouseInRect(mouseLocation, $0.frame, false) })
            ?? NSScreen.main
            ?? NSScreen.screens.first

        guard let targetScreen = screen else { return }
        let visibleFrame = targetScreen.visibleFrame
        let x = visibleFrame.midX - (size.width / 2.0)
        let y = visibleFrame.minY + Self.bottomOffset
        panel.setFrame(NSRect(x: x, y: y, width: size.width, height: size.height), display: true)
    }
}
