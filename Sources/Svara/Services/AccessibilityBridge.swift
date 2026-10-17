import Foundation
import AppKit
import ApplicationServices

@MainActor
public final class AccessibilityBridge: ObservableObject {
    @Published public var isAccessibilityTrusted: Bool = false
    @Published public var lastTargetApp: ActiveAppContext = .empty

    private var workspaceObserver: NSObjectProtocol?
    private var trustPollTimer: Timer?
    private var savedFocusedElement: AXUIElement?

    private static let ignoredBundleIds: Set<String> = [
        "com.deepakganapathi.svara",
        "com.apple.UserNotificationCenter",
        "com.apple.systempreferences",
        "com.apple.controlcenter"
    ]

    private static let ignoredAppNames: Set<String> = [
        "Svara",
        "UserNotificationCenter",
        "System Settings"
    ]

    public init() {
        refreshTrustStatus()
        captureInitialExternalApp()
        observeWorkspaceActivation()
        startTrustPolling()
    }

    public func refreshTrustStatus() {
        let trusted = AXIsProcessTrusted()
        if self.isAccessibilityTrusted != trusted {
            self.isAccessibilityTrusted = trusted
        }
    }

    private func startTrustPolling() {
        trustPollTimer = Timer.scheduledTimer(withTimeInterval: 1.5, repeats: true) { [weak self] _ in
            Task { @MainActor [weak self] in
                self?.refreshTrustStatus()
            }
        }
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

    private func isIgnoredTarget(bundleId: String, appName: String, pid: pid_t) -> Bool {
        let myPID = ProcessInfo.processInfo.processIdentifier
        if pid == myPID || pid <= 0 { return true }
        if Self.ignoredBundleIds.contains(bundleId) { return true }
        if Self.ignoredAppNames.contains(appName) { return true }
        return false
    }

    private func captureInitialExternalApp() {
        if let front = NSWorkspace.shared.frontmostApplication {
            let name = front.localizedName ?? "Application"
            let bundleId = front.bundleIdentifier ?? ""
            if !isIgnoredTarget(bundleId: bundleId, appName: name, pid: front.processIdentifier) {
                self.lastTargetApp = ActiveAppContext(
                    appName: name,
                    bundleId: bundleId,
                    category: ActiveAppContext.categorize(bundleId: bundleId, appName: name),
                    selectedText: "",
                    surroundingText: "",
                    processIdentifier: front.processIdentifier
                )
            }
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
            Task { @MainActor [weak self] in
                guard let self = self else { return }
                let name = app.localizedName ?? "Application"
                let bundleId = app.bundleIdentifier ?? ""
                if !self.isIgnoredTarget(bundleId: bundleId, appName: name, pid: app.processIdentifier) {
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

    private var isTextFieldFocusedInSvara: Bool {
        guard NSApp.isActive, let keyWindow = NSApp.keyWindow else { return false }
        return keyWindow.firstResponder is NSTextView
    }

    public func captureContext() -> ActiveAppContext {
        refreshTrustStatus()
        savedFocusedElement = nil

        let myPID = ProcessInfo.processInfo.processIdentifier
        var targetApp = NSWorkspace.shared.frontmostApplication

        if let front = targetApp {
            let fName = front.localizedName ?? ""
            let fBundle = front.bundleIdentifier ?? ""
            if (front.processIdentifier == myPID && !isTextFieldFocusedInSvara)
                || Self.ignoredBundleIds.contains(fBundle)
                || Self.ignoredAppNames.contains(fName) {
                if lastTargetApp.processIdentifier > 0 {
                    targetApp = NSRunningApplication(processIdentifier: lastTargetApp.processIdentifier)
                }
            }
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
                self.savedFocusedElement = focusedElement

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
        if !isIgnoredTarget(bundleId: bundleId, appName: appName, pid: pid) {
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

        // 1. Always write the structured text to NSPasteboard first
        pasteboard.clearContents()
        pasteboard.setString(text, forType: .string)

        let myPID = ProcessInfo.processInfo.processIdentifier

        // 2. If the user is actively focused inside a text box in Svara itself, paste directly via responder chain
        if (context.processIdentifier == myPID || NSApp.isActive) && isTextFieldFocusedInSvara {
            NSApp.sendAction(#selector(NSText.paste(_:)), to: nil, from: nil)
            return true
        }

        // 3. Wait up to 240ms for physical Option/Alt modifier key release so held Option never turns Cmd+V into Cmd+Option+V
        for _ in 0..<16 {
            let flags = CGEventSource.flagsState(.combinedSessionState)
            if !flags.contains(.maskAlternate) {
                break
            }
            try? await Task.sleep(nanoseconds: 15_000_000)
        }

        // 4. Ensure the target external application is active and frontmost before posting Cmd+V
        let targetPID = (!isIgnoredTarget(bundleId: context.bundleId, appName: context.appName, pid: context.processIdentifier))
            ? context.processIdentifier
            : lastTargetApp.processIdentifier

        if targetPID > 0 && targetPID != myPID {
            if let runningApp = NSRunningApplication(processIdentifier: targetPID) {
                if !runningApp.isActive {
                    runningApp.activate(options: [.activateIgnoringOtherApps])
                    try? await Task.sleep(nanoseconds: 120_000_000)
                }
            }
        }

        // 5. Refocus the saved AXUIElement if Accessibility is trusted and focus drifted
        if isAccessibilityTrusted, let savedEl = savedFocusedElement {
            AXUIElementSetAttributeValue(savedEl, kAXFocusedAttribute as CFString, kCFBooleanTrue)
        }

        // IMPORTANT: Never call promptForAccessibilityPermission() inside pasteText()!
        // Triggering the macOS UserNotificationCenter modal during paste steals focus away from the active text field.
        guard let source = CGEventSource(stateID: .privateState) else {
            return false
        }

        // 6. Clear any lingering Option key-down state and post complete 4-event Cmd+V sequence (Cmd Down -> V Down -> V Up -> Cmd Up)
        let keyLeftOption: CGKeyCode = 0x3A
        let keyRightOption: CGKeyCode = 0x3D
        let keyCommand: CGKeyCode = 0x37
        let keyV: CGKeyCode = 0x09

        if let optLeftUp = CGEvent(keyboardEventSource: source, virtualKey: keyLeftOption, keyDown: false),
           let optRightUp = CGEvent(keyboardEventSource: source, virtualKey: keyRightOption, keyDown: false) {
            optLeftUp.flags = []
            optRightUp.flags = []
            optLeftUp.post(tap: .cghidEventTap)
            optRightUp.post(tap: .cghidEventTap)
        }

        guard let cmdDown = CGEvent(keyboardEventSource: source, virtualKey: keyCommand, keyDown: true),
              let vDown = CGEvent(keyboardEventSource: source, virtualKey: keyV, keyDown: true),
              let vUp = CGEvent(keyboardEventSource: source, virtualKey: keyV, keyDown: false),
              let cmdUp = CGEvent(keyboardEventSource: source, virtualKey: keyCommand, keyDown: false) else {
            return false
        }

        cmdDown.flags = .maskCommand
        vDown.flags = .maskCommand
        vUp.flags = .maskCommand
        cmdUp.flags = []

        cmdDown.post(tap: .cghidEventTap)
        vDown.post(tap: .cghidEventTap)
        try? await Task.sleep(nanoseconds: 25_000_000)
        vUp.post(tap: .cghidEventTap)
        cmdUp.post(tap: .cghidEventTap)

        if restoreClipboard, let prev = previousClipboard {
            try? await Task.sleep(nanoseconds: 350_000_000)
            pasteboard.clearContents()
            pasteboard.setString(prev, forType: .string)
        }

        return isAccessibilityTrusted
    }
}
