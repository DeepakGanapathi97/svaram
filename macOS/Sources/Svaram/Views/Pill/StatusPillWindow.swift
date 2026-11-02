// macOS/Sources/Svaram/Views/Pill/StatusPillWindow.swift
// Non-activating floating NSPanel controller for the Svaram floating pill (< 120 lines).

import SwiftUI
import AppKit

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

@MainActor
public final class StatusPillWindowController {
    private var panel: NonActivatingStatusPanel?
    private let appState: AppState

    public init(appState: AppState) {
        self.appState = appState
        setupPanel()
    }

    private func setupPanel() {
        let width: CGFloat = 260
        let height: CGFloat = 64
        let rect = NSRect(x: 0, y: 0, width: width, height: height)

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

        positionAtBottomCenter(panel: panel, width: width, height: height)
        self.panel = panel

        // Start hidden until hotkey is pressed
        panel.orderOut(nil)

        appState.onFloatingPillVisibilityChanged = { [weak self] visible in
            guard let self = self, let panel = self.panel else { return }
            if visible && self.appState.pillState != .resting {
                self.reposition()
                NSAnimationContext.runAnimationGroup { ctx in
                    ctx.duration = 0.15
                    panel.alphaValue = 1.0
                }
                panel.orderFrontRegardless()
            } else {
                NSAnimationContext.runAnimationGroup({ ctx in
                    ctx.duration = 0.20
                    panel.animator().alphaValue = 0.0
                }, completionHandler: { [weak self] in
                    Task { @MainActor in
                        guard let self = self, let panel = self.panel else { return }
                        if self.appState.pillState == .resting {
                            panel.orderOut(nil)
                            panel.alphaValue = 1.0
                        }
                    }
                })
            }
        }
    }

    public func reposition() {
        guard let panel = panel else { return }
        positionAtBottomCenter(panel: panel, width: 260, height: 64)
    }

    private func positionAtBottomCenter(panel: NSPanel, width: CGFloat, height: CGFloat) {
        let mouseLocation = NSEvent.mouseLocation
        let screen = NSScreen.screens.first(where: { NSMouseInRect(mouseLocation, $0.frame, false) })
            ?? NSScreen.main
            ?? NSScreen.screens.first

        guard let targetScreen = screen else { return }
        let visibleFrame = targetScreen.visibleFrame
        let x = visibleFrame.midX - (width / 2.0)
        let y = visibleFrame.minY + 44.0
        panel.setFrame(NSRect(x: x, y: y, width: width, height: height), display: true)
    }
}
