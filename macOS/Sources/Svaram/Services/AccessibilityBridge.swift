import Foundation
import AppKit
import ApplicationServices
import Carbon.HIToolbox

@MainActor
public final class AccessibilityBridge: ObservableObject {
    @Published public var isAccessibilityTrusted: Bool = false
    @Published public var isPostEventTrusted: Bool = false
    @Published public var lastTargetApp: ActiveAppContext = .empty
    @Published public var lastPasteDiagnostic: String = "Ready"

    private var workspaceObserver: NSObjectProtocol?
    private var keyboardSourceObserver: NSObjectProtocol?
    private var trustPollTimer: Timer?
    private var cachedVKeyCode: CGKeyCode?
    private var savedFocusedElement: AXUIElement?
    private var savedTargetPID: pid_t = 0

    private static let ignoredBundleIds: Set<String> = [
        "com.deepakganapathi.svaram",
        "com.deepakganapathi.svara",
        "com.apple.UserNotificationCenter",
        "com.apple.systempreferences",
        "com.apple.controlcenter"
    ]

    private static let ignoredAppNames: Set<String> = [
        "Svaram",
        "Svara",
        "UserNotificationCenter",
        "System Settings"
    ]

    public init() {
        refreshTrustStatus()
        captureInitialExternalApp()
        observeWorkspaceActivation()
        observeKeyboardSourceChange()
        if !isAccessibilityTrusted || !isPostEventTrusted {
            startTrustPolling()
        }
    }

    private func observeKeyboardSourceChange() {
        keyboardSourceObserver = DistributedNotificationCenter.default().addObserver(
            forName: NSNotification.Name(kTISNotifySelectedKeyboardInputSourceChanged as String),
            object: nil,
            queue: .main
        ) { [weak self] _ in
            Task { @MainActor [weak self] in
                self?.cachedVKeyCode = nil
            }
        }
    }

    public func refreshTrustStatus() {
        let axTrusted = AXIsProcessTrusted()
        let postTrusted = CGPreflightPostEventAccess()
        if self.isAccessibilityTrusted != axTrusted {
            self.isAccessibilityTrusted = axTrusted
        }
        if self.isPostEventTrusted != postTrusted {
            self.isPostEventTrusted = postTrusted
        }
        if axTrusted && postTrusted {
            stopTrustPolling()
        }
    }

    public func startTrustPolling() {
        guard trustPollTimer == nil, !(isAccessibilityTrusted && isPostEventTrusted) else { return }
        trustPollTimer = Timer.scheduledTimer(withTimeInterval: 1.5, repeats: true) { [weak self] _ in
            Task { @MainActor [weak self] in
                self?.refreshTrustStatus()
            }
        }
    }

    public func stopTrustPolling() {
        trustPollTimer?.invalidate()
        trustPollTimer = nil
    }

    public func promptForAccessibilityPermission() {
        let options = [kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String: true] as CFDictionary
        self.isAccessibilityTrusted = AXIsProcessTrustedWithOptions(options)
        if !CGPreflightPostEventAccess() {
            _ = CGRequestPostEventAccess()
        }
        refreshTrustStatus()
        if !isAccessibilityTrusted || !isPostEventTrusted {
            startTrustPolling()
        }
    }

    /// Clears stale cdhash code requirements in macOS TCC.db asynchronously without blocking UI
    /// and immediately triggers a fresh registration with Svaram's stable designated requirement.
    public func resetAndReauthorizeAccessibility() {
        let bundleId = Bundle.main.bundleIdentifier ?? "com.deepakganapathi.svaram"
        Task.detached(priority: .userInitiated) {
            let proc = Process()
            proc.executableURL = URL(fileURLWithPath: "/usr/bin/tccutil")
            proc.arguments = ["reset", "Accessibility", bundleId]
            try? proc.run()
        }

        let options = [kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String: true] as CFDictionary
        self.isAccessibilityTrusted = AXIsProcessTrustedWithOptions(options)
        self.isPostEventTrusted = CGPreflightPostEventAccess()
        startTrustPolling()
        openAccessibilitySettings()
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

    private var isTextFieldFocusedInSvaram: Bool {
        guard NSApp.isActive, let keyWindow = NSApp.keyWindow else { return false }
        return keyWindow.firstResponder is NSTextView
    }

    // MARK: - Store Focused App & Element (Replicates Wispr Flow's storeFocusedAppAndElement)
    public func captureContext() -> ActiveAppContext {
        refreshTrustStatus()
        savedFocusedElement = nil
        savedTargetPID = 0

        let myPID = ProcessInfo.processInfo.processIdentifier
        var targetApp = NSWorkspace.shared.frontmostApplication

        if let front = targetApp {
            let fName = front.localizedName ?? ""
            let fBundle = front.bundleIdentifier ?? ""
            if (front.processIdentifier == myPID && !isTextFieldFocusedInSvaram)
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
        self.savedTargetPID = pid

        var selectedText = ""
        var surroundingText = ""

        if isAccessibilityTrusted && pid > 0 {
            let appElement = AXUIElementCreateApplication(pid)
            // Enable AXManualAccessibility for Electron / Chromium apps (Antigravity, VS Code, Cursor, Chrome)
            AXUIElementSetAttributeValue(appElement, "AXManualAccessibility" as CFString, kCFBooleanTrue)

            var focusedElement: AXUIElement?

            // 1. Try system-wide focused element first (Wispr Flow's getFocusedUIElementFromSystem)
            let systemWide = AXUIElementCreateSystemWide()
            var sysFocusedValue: CFTypeRef?
            if AXUIElementCopyAttributeValue(systemWide, kAXFocusedUIElementAttribute as CFString, &sysFocusedValue) == .success,
               let sysObj = sysFocusedValue {
                let candidate = sysObj as! AXUIElement
                var elemPID: pid_t = 0
                if AXUIElementGetPid(candidate, &elemPID) == .success, elemPID == pid {
                    focusedElement = candidate
                }
            }

            // 2. Fallback to application-level kAXFocusedUIElementAttribute
            if focusedElement == nil {
                var appFocusedValue: CFTypeRef?
                if AXUIElementCopyAttributeValue(appElement, kAXFocusedUIElementAttribute as CFString, &appFocusedValue) == .success,
                   let appObj = appFocusedValue {
                    focusedElement = (appObj as! AXUIElement)
                }
            }

            if let focusedEl = focusedElement {
                self.savedFocusedElement = focusedEl

                var selRef: CFTypeRef?
                if AXUIElementCopyAttributeValue(focusedEl, kAXSelectedTextAttribute as CFString, &selRef) == .success,
                   let selStr = selRef as? String {
                    selectedText = selStr.trimmingCharacters(in: .whitespacesAndNewlines)
                }

                var valRef: CFTypeRef?
                if AXUIElementCopyAttributeValue(focusedEl, kAXValueAttribute as CFString, &valRef) == .success,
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

    // MARK: - Execute Paste Pipeline (Delegates to TextInsertionService)
    public func pasteText(
        _ text: String,
        into context: ActiveAppContext,
        restoreClipboard: Bool = true
    ) async -> Bool {
        refreshTrustStatus()

        let result = await TextInsertionService.shared.pasteText(
            text,
            into: context,
            isAccessibilityTrusted: isAccessibilityTrusted,
            isTextFieldFocusedInSvaram: isTextFieldFocusedInSvaram,
            savedFocusedElement: savedFocusedElement,
            savedTargetPID: savedTargetPID,
            lastTargetApp: (bundleId: lastTargetApp.bundleId, appName: lastTargetApp.appName, processIdentifier: lastTargetApp.processIdentifier),
            restoreClipboard: restoreClipboard
        )

        lastPasteDiagnostic = result.diagnostic
        return result.success
    }
}
