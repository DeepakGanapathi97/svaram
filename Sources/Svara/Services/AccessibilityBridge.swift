import Foundation
import AppKit
import ApplicationServices

@MainActor
public final class AccessibilityBridge: ObservableObject {
    @Published public var isAccessibilityTrusted: Bool = false
    @Published public var lastTargetApp: ActiveAppContext = .empty

    private var workspaceObserver: NSObjectProtocol?

    public init() {
        refreshTrustStatus()
        observeWorkspaceActivation()
    }

    public func refreshTrustStatus() {
        self.isAccessibilityTrusted = AXIsProcessTrusted()
    }

    public func promptForAccessibilityPermission() {
        let options = [kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String: true] as CFDictionary
        self.isAccessibilityTrusted = AXIsProcessTrustedWithOptions(options)
    }

    public func openAccessibilitySettings() {
        if let url = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility") {
            NSWorkspace.shared.open(url)
        }
    }

    private func observeWorkspaceActivation() {
        workspaceObserver = NSWorkspace.shared.notificationCenter.addObserver(
            forName: NSWorkspace.didActivateApplicationNotification,
            object: nil,
            queue: .main
        ) { [weak self] notification in
            guard let app = notification.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication else {
                return
            }
            let myBundleId = Bundle.main.bundleIdentifier ?? "com.deepakganapathi.svara"
            if app.bundleIdentifier != myBundleId, app.localizedName != "Svara" {
                Task { @MainActor [weak self] in
                    guard let self = self else { return }
                    let name = app.localizedName ?? "Application"
                    let bundleId = app.bundleIdentifier ?? ""
                    self.lastTargetApp = ActiveAppContext(
                        appName: name,
                        bundleId: bundleId,
                        category: ActiveAppContext.categorize(bundleId: bundleId, appName: name),
                        selectedText: "",
                        surroundingText: "",
                        processIdentifier: app.processIdentifier
                    )
                }
            }
        }
    }

    public func captureContext() -> ActiveAppContext {
        refreshTrustStatus()

        let myPID = ProcessInfo.processInfo.processIdentifier
        var targetApp = NSWorkspace.shared.frontmostApplication
        if targetApp?.processIdentifier == myPID, lastTargetApp.processIdentifier != 0 {
            targetApp = NSRunningApplication(processIdentifier: lastTargetApp.processIdentifier)
        }

        let appName = targetApp?.localizedName ?? lastTargetApp.appName
        let bundleId = targetApp?.bundleIdentifier ?? lastTargetApp.bundleId
        let pid = targetApp?.processIdentifier ?? lastTargetApp.processIdentifier
        let category = ActiveAppContext.categorize(bundleId: bundleId, appName: appName)

        var selectedText = ""
        var surroundingText = ""

        if isAccessibilityTrusted && pid > 0 {
            let appElement = AXUIElementCreateApplication(pid)
            AXUIElementSetAttributeValue(appElement, "AXManualAccessibility" as CFString, kCFBooleanTrue)

            var focusedValue: CFTypeRef?
            let err = AXUIElementCopyAttributeValue(appElement, kAXFocusedUIElementAttribute as CFString, &focusedValue)
            if err == .success, let focusedObj = focusedValue {
                let focusedElement = focusedObj as! AXUIElement

                var selRef: CFTypeRef?
                if AXUIElementCopyAttributeValue(focusedElement, kAXSelectedTextAttribute as CFString, &selRef) == .success,
                   let selStr = selRef as? String {
                    selectedText = selStr.trimmingCharacters(in: .whitespacesAndNewlines)
                }

                var valRef: CFTypeRef?
                if AXUIElementCopyAttributeValue(focusedElement, kAXValueAttribute as CFString, &valRef) == .success,
                   let valStr = valRef as? String {
                    if valStr.count > 600 {
                        surroundingText = String(valStr.suffix(600))
                    } else {
                        surroundingText = valStr
                    }
                }
            }
        }

        let context = ActiveAppContext(
            appName: appName,
            bundleId: bundleId,
            category: category,
            selectedText: selectedText,
            surroundingText: surroundingText,
            processIdentifier: pid
        )
        if pid != myPID && pid > 0 {
            self.lastTargetApp = context
        }
        return context
    }

    public func pasteText(
        _ text: String,
        into context: ActiveAppContext,
        restoreClipboard: Bool = false
    ) async -> Bool {
        refreshTrustStatus()

        let pasteboard = NSPasteboard.general
        let previousClipboard = pasteboard.string(forType: .string)

        pasteboard.clearContents()
        pasteboard.setString(text, forType: .string)

        let myPID = ProcessInfo.processInfo.processIdentifier
        if context.processIdentifier > 0 && context.processIdentifier != myPID {
            if let runningApp = NSRunningApplication(processIdentifier: context.processIdentifier),
               !runningApp.isActive {
                runningApp.activate()
                try? await Task.sleep(nanoseconds: 90_000_000)
            }
        }

        guard isAccessibilityTrusted else {
            return false
        }

        let source = CGEventSource(stateID: .combinedSessionState)
        let keyV: CGKeyCode = 0x09
        guard let keyDown = CGEvent(keyboardEventSource: source, virtualKey: keyV, keyDown: true),
              let keyUp = CGEvent(keyboardEventSource: source, virtualKey: keyV, keyDown: false) else {
            return false
        }

        keyDown.flags = .maskCommand
        keyUp.flags = .maskCommand

        keyDown.post(tap: .cghidEventTap)
        try? await Task.sleep(nanoseconds: 25_000_000)
        keyUp.post(tap: .cghidEventTap)

        if restoreClipboard, let prev = previousClipboard {
            try? await Task.sleep(nanoseconds: 300_000_000)
            pasteboard.clearContents()
            pasteboard.setString(prev, forType: .string)
        }

        return true
    }
}
