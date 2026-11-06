// macOS/Sources/Svaram/Services/ContextCaptureService.swift
// Captures frontmost window context and selected text off the main thread with a strict 150ms budget.
// Conforms to Clean Code standards: strictly under 400 lines.

import Foundation
import AppKit
import ApplicationServices

@MainActor
public final class ContextCaptureService {
    public static let shared = ContextCaptureService()

    public var lastTargetApp: ActiveAppContext = .empty
    public var savedFocusedElement: AXUIElement?
    public var savedTargetPID: pid_t = 0

    public init() {}

    public func captureContext(budgetMs: Int = 150) async -> ActiveAppContext {
        let frontmost = NSWorkspace.shared.frontmostApplication
        let appName = frontmost?.localizedName ?? "Desktop"
        let bundleId = frontmost?.bundleIdentifier ?? ""
        let pid = frontmost?.processIdentifier ?? 0
        let category = ActiveAppContext.categorize(bundleId: bundleId, appName: appName)

        let targetContext: ActiveAppContext
        if isIgnoredTarget(bundleId: bundleId, appName: appName, pid: pid) {
            targetContext = (lastTargetApp != .empty) ? lastTargetApp : ActiveAppContext(
                appName: appName,
                bundleId: bundleId,
                category: category,
                selectedText: "",
                surroundingText: "",
                processIdentifier: pid
            )
        } else {
            targetContext = ActiveAppContext(
                appName: appName,
                bundleId: bundleId,
                category: category,
                selectedText: "",
                surroundingText: "",
                processIdentifier: pid
            )
        }

        self.savedTargetPID = targetContext.processIdentifier

        guard AXIsProcessTrusted() && targetContext.processIdentifier > 0 else {
            self.lastTargetApp = targetContext
            return targetContext
        }

        let targetPID = targetContext.processIdentifier

        // Background execution with strict timeout budget (150 ms)
        let captured: (selected: String, surrounding: String, element: AXUIElement?, windowTitle: String) = await withTaskGroup(
            of: (String, String, AXUIElement?, String)?.self
        ) { group in
            group.addTask {
                return await Task.detached(priority: .userInitiated) {
                    return Self.performAXCapture(pid: targetPID)
                }.value
            }

            group.addTask {
                try? await Task.sleep(nanoseconds: UInt64(budgetMs) * 1_000_000)
                return nil
            }

            if let first = await group.next() {
                group.cancelAll()
                return first ?? ("", "", nil, "")
            }
            return ("", "", nil, "")
        }

        if let el = captured.element {
            self.savedFocusedElement = el
        }

        let refinedCategory = ActiveAppContext.categorize(
            bundleId: targetContext.bundleId,
            appName: targetContext.appName,
            windowTitle: captured.windowTitle
        )

        let fullContext = ActiveAppContext(
            appName: targetContext.appName,
            bundleId: targetContext.bundleId,
            category: refinedCategory,
            selectedText: captured.selected,
            surroundingText: captured.surrounding,
            processIdentifier: targetContext.processIdentifier
        )

        if !isIgnoredTarget(bundleId: fullContext.bundleId, appName: fullContext.appName, pid: fullContext.processIdentifier) {
            self.lastTargetApp = fullContext
        }

        return fullContext
    }

    nonisolated private static func performAXCapture(pid: pid_t) -> (String, String, AXUIElement?, String) {
        let appElement = AXUIElementCreateApplication(pid)
        AXUIElementSetAttributeValue(appElement, "AXManualAccessibility" as CFString, kCFBooleanTrue)

        var windowTitle = ""
        var windowRef: CFTypeRef?
        if AXUIElementCopyAttributeValue(appElement, kAXFocusedWindowAttribute as CFString, &windowRef) == .success,
           let winObj = windowRef {
            let winElement = (winObj as! AXUIElement)
            var titleRef: CFTypeRef?
            if AXUIElementCopyAttributeValue(winElement, kAXTitleAttribute as CFString, &titleRef) == .success,
               let titleStr = titleRef as? String {
                windowTitle = titleStr
            }
        }

        var focusedElement: AXUIElement?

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

        if focusedElement == nil {
            var appFocusedValue: CFTypeRef?
            if AXUIElementCopyAttributeValue(appElement, kAXFocusedUIElementAttribute as CFString, &appFocusedValue) == .success,
               let appObj = appFocusedValue {
                focusedElement = (appObj as! AXUIElement)
            }
        }

        guard let focusedEl = focusedElement else {
            return ("", "", nil, windowTitle)
        }

        var selectedText = ""
        var selRef: CFTypeRef?
        if AXUIElementCopyAttributeValue(focusedEl, kAXSelectedTextAttribute as CFString, &selRef) == .success,
           let selStr = selRef as? String {
            selectedText = selStr.trimmingCharacters(in: .whitespacesAndNewlines)
        }

        var surroundingText = ""
        var valRef: CFTypeRef?
        if AXUIElementCopyAttributeValue(focusedEl, kAXValueAttribute as CFString, &valRef) == .success,
           let valStr = valRef as? String {
            if valStr.count > 600 {
                surroundingText = String(valStr.suffix(600))
            } else {
                surroundingText = valStr
            }
        }

        return (selectedText, surroundingText, focusedEl, windowTitle)
    }

    private func isIgnoredTarget(bundleId: String, appName: String, pid: pid_t) -> Bool {
        let b = bundleId.lowercased()
        let a = appName.lowercased()
        if b.contains("svaram") || b.contains("svara") || a.contains("svaram") || a.contains("svara") {
            return true
        }
        let ignored: Set<String> = [
            "com.apple.controlcenter",
            "com.apple.notificationcenterui",
            "com.apple.systemuiserver",
            "com.apple.spotlight",
            "com.apple.dock",
            "com.apple.windowserver"
        ]
        return ignored.contains(b)
    }
}
