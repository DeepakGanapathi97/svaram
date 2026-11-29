import Foundation
import AppKit
import ApplicationServices
import Carbon.HIToolbox
import SvaramModels

@MainActor
public final class AccessibilityBridge: ObservableObject {
    @Published public var isAccessibilityTrusted: Bool = false
    @Published public var isPostEventTrusted: Bool = false
    @Published public var lastTargetApp: ActiveAppContext = .empty
    @Published public var lastPasteDiagnostic: String = "Ready"

    internal var workspaceObserver: NSObjectProtocol?
    internal var keyboardSourceObserver: NSObjectProtocol?
    internal var trustPollTimer: Timer?
    internal var cachedVKeyCode: CGKeyCode?
    internal var savedFocusedElement: AXUIElement?
    internal var savedTargetPID: pid_t = 0

    internal static let ignoredBundleIds: Set<String> = [
        "com.deepakganapathi.svaram",
        "com.deepakganapathi.svara",
        "com.apple.UserNotificationCenter",
        "com.apple.systempreferences",
        "com.apple.controlcenter"
    ]

    internal static let ignoredAppNames: Set<String> = [
        "Svaram",
        "Svara",
        "UserNotificationCenter",
        "System Settings"
    ]

    /// The general pasteboard in the app; a private one when system events are off (tests),
    /// so automated runs never overwrite the user's clipboard.
    public let pasteboard: NSPasteboard

    /// True when Svaram itself is the frontmost app. Context capture skips Svaram on purpose,
    /// so this is the reliable way to know a dictation started inside the hub.
    public var isOwnAppFrontmost: Bool {
        NSWorkspace.shared.frontmostApplication?.processIdentifier == ProcessInfo.processInfo.processIdentifier
    }

    public init(observeSystemEvents: Bool = true) {
        self.pasteboard = observeSystemEvents
            ? .general
            : NSPasteboard(name: NSPasteboard.Name("com.deepakganapathi.svaram.isolated.\(UUID().uuidString)"))
        if observeSystemEvents {
            refreshTrustStatus()
            captureInitialExternalApp()
            observeWorkspaceActivation()
            observeKeyboardSourceChange()
            if !isAccessibilityTrusted || !isPostEventTrusted {
                startTrustPolling()
            }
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
        self.isAccessibilityTrusted = checkAXTrust(prompt: true)
        if !CGPreflightPostEventAccess() {
            _ = CGRequestPostEventAccess()
        }
        refreshTrustStatus()
        if !isAccessibilityTrusted || !isPostEventTrusted {
            startTrustPolling()
        }
    }

    /// Clears stale cdhash requirements in macOS TCC asynchronously and triggers fresh registration.
    public func resetAndReauthorizeAccessibility() {
        let bundleId = Bundle.main.bundleIdentifier ?? "com.deepakganapathi.svaram"
        Task.detached(priority: .userInitiated) {
            let proc = Process()
            proc.executableURL = URL(fileURLWithPath: "/usr/bin/tccutil")
            proc.arguments = ["reset", "Accessibility", bundleId]
            try? proc.run()
        }

        self.isAccessibilityTrusted = checkAXTrust(prompt: true)
        self.isPostEventTrusted = CGPreflightPostEventAccess()
        startTrustPolling()
        openAccessibilitySettings()
    }

    private func checkAXTrust(prompt: Bool) -> Bool {
        guard prompt else { return AXIsProcessTrusted() }
        // Literal string key matches kAXTrustedCheckOptionPrompt without touching a non-Sendable C global var in Swift 6.
        let options = ["AXTrustedCheckOptionPrompt": true] as CFDictionary
        return AXIsProcessTrustedWithOptions(options)
    }

    public func openAccessibilitySettings() {
        if let url = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility") {
            NSWorkspace.shared.open(url)
        }
    }

    internal func isIgnoredTarget(bundleId: String, appName: String, pid: pid_t) -> Bool {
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
            let name = app.localizedName ?? "Application"
            let bundleId = app.bundleIdentifier ?? ""
            let pid = app.processIdentifier
            Task { @MainActor [weak self] in
                guard let self = self else { return }
                if !self.isIgnoredTarget(bundleId: bundleId, appName: name, pid: pid) {
                    self.lastTargetApp = ActiveAppContext(
                        appName: name,
                        bundleId: bundleId,
                        category: ActiveAppContext.categorize(bundleId: bundleId, appName: name),
                        selectedText: "",
                        surroundingText: "",
                        processIdentifier: pid
                    )
                }
            }
        }
    }

    public var isTextFieldFocusedInSvaram: Bool {
        guard NSApp?.isActive == true, let keyWindow = NSApp?.keyWindow else { return false }
        return keyWindow.firstResponder is NSTextView
    }

    nonisolated internal static func applyAXTimeout(_ element: AXUIElement, seconds: Float = 0.25) {
        AXUIElementSetMessagingTimeout(element, seconds)
    }

    @inline(__always)
    internal func applyAXTimeout(_ element: AXUIElement, seconds: Float = 0.25) {
        Self.applyAXTimeout(element, seconds: seconds)
    }
}
