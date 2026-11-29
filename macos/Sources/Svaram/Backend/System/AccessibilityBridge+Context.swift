import Foundation
import AppKit
import ApplicationServices
import SvaramModels

extension AccessibilityBridge {
    // MARK: - Pure Context Sanitization & Extraction Helpers (Testable without AX permissions)
    nonisolated public static func isSecureSubrole(_ subrole: String?, role: String?) -> Bool {
        let secureToken = kAXSecureTextFieldSubrole as String
        return subrole == secureToken || role == secureToken
    }

    nonisolated public static func sanitizeWindowTitle(_ rawTitle: String?, maxLength: Int = 180) -> String {
        guard let rawTitle = rawTitle else { return "" }
        let collapsed = rawTitle
            .replacingOccurrences(of: #"[\r\n\t]+"#, with: " ", options: .regularExpression)
            .replacingOccurrences(of: #"\s{2,}"#, with: " ", options: .regularExpression)
            .trimmingCharacters(in: .whitespacesAndNewlines)
        guard !collapsed.isEmpty else { return "" }
        if collapsed.count <= maxLength {
            return collapsed
        }
        return String(collapsed.prefix(maxLength)).trimmingCharacters(in: .whitespacesAndNewlines) + "..."
    }

    nonisolated public static func sanitizeDocumentName(_ rawDoc: String?) -> String {
        guard let rawDoc = rawDoc?.trimmingCharacters(in: .whitespacesAndNewlines), !rawDoc.isEmpty else {
            return ""
        }
        let cleaned: String
        if let url = URL(string: rawDoc), url.isFileURL {
            cleaned = url.path
        } else if let url = URL(string: rawDoc), let scheme = url.scheme, !scheme.isEmpty {
            var components = URLComponents(url: url, resolvingAgainstBaseURL: false)
            components?.query = nil
            components?.fragment = nil
            cleaned = components?.path.isEmpty == false ? (components?.path ?? rawDoc) : (components?.host ?? rawDoc)
        } else {
            cleaned = rawDoc.components(separatedBy: "?").first ?? rawDoc
        }

        let parts = cleaned.split(separator: "/").map(String.init).filter { !$0.isEmpty }
        let compact: String
        if parts.count >= 2 {
            compact = parts.suffix(2).joined(separator: "/")
        } else if let last = parts.last {
            compact = last
        } else {
            compact = cleaned
        }
        let trimmed = compact.trimmingCharacters(in: .whitespacesAndNewlines)
        if trimmed.count <= 120 { return trimmed }
        return String(trimmed.suffix(120))
    }

    nonisolated public static func capSelectedText(_ rawSelected: String, maxChars: Int = 1200) -> String {
        let trimmed = rawSelected.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return "" }
        if trimmed.count <= maxChars {
            return trimmed
        }
        return String(trimmed.prefix(maxChars)).trimmingCharacters(in: .whitespacesAndNewlines) + "\n...[truncated]"
    }

    nonisolated public static func extractBalancedSurroundingText(
        _ fullText: String,
        selectedLocationUTF16: Int?,
        selectedLengthUTF16: Int? = nil,
        maxBeforeUTF16: Int = 500,
        maxAfterUTF16: Int = 350,
        maxTotalUTF16: Int = 1200
    ) -> String {
        let ns = fullText as NSString
        let totalLen = ns.length
        guard totalLen > 0 else { return "" }

        if totalLen <= maxTotalUTF16 {
            return fullText
        }

        if let selLoc = selectedLocationUTF16, selLoc >= 0, selLoc <= totalLen {
            let selLen = max(0, min(selectedLengthUTF16 ?? 0, totalLen - selLoc))
            let selEnd = selLoc + selLen
            let boundedSelEnd = min(selEnd, selLoc + max(0, maxTotalUTF16 - maxBeforeUTF16))
            let rawStart = max(0, selLoc - maxBeforeUTF16)
            let rawEnd = min(totalLen, max(boundedSelEnd + maxAfterUTF16, rawStart + min(maxTotalUTF16, totalLen - rawStart)))
            let clampedEnd = min(totalLen, min(rawEnd, rawStart + maxTotalUTF16))
            let composedRange = ns.rangeOfComposedCharacterSequences(for: NSRange(location: rawStart, length: max(0, clampedEnd - rawStart)))
            var snippet = ns.substring(with: composedRange)
            if composedRange.location > 0 { snippet = "... " + snippet }
            if composedRange.location + composedRange.length < totalLen { snippet += " ..." }
            return snippet
        } else {
            let fallbackWindow = min(totalLen, maxBeforeUTF16 + maxAfterUTF16)
            let start = max(0, totalLen - fallbackWindow)
            let composedRange = ns.rangeOfComposedCharacterSequences(for: NSRange(location: start, length: totalLen - start))
            var snippet = ns.substring(with: composedRange)
            if composedRange.location > 0 { snippet = "... " + snippet }
            return snippet
        }
    }

    nonisolated private static func extractFocusedWindowMetadata(
        appElement: AXUIElement,
        focusedElement: AXUIElement?
    ) -> (title: String, document: String) {
        var windowEl: AXUIElement?
        var winRef: CFTypeRef?

        if AXUIElementCopyAttributeValue(appElement, kAXFocusedWindowAttribute as CFString, &winRef) == .success,
           let obj = winRef {
            windowEl = (obj as! AXUIElement)
        } else if let el = focusedElement {
            var elWinRef: CFTypeRef?
            if AXUIElementCopyAttributeValue(el, kAXWindowAttribute as CFString, &elWinRef) == .success,
               let obj = elWinRef {
                windowEl = (obj as! AXUIElement)
            }
        }

        if windowEl == nil {
            var mainWinRef: CFTypeRef?
            if AXUIElementCopyAttributeValue(appElement, kAXMainWindowAttribute as CFString, &mainWinRef) == .success,
               let obj = mainWinRef {
                windowEl = (obj as! AXUIElement)
            }
        }

        guard let win = windowEl else { return ("", "") }
        Self.applyAXTimeout(win)

        var titleRef: CFTypeRef?
        var rawTitle: String? = nil
        if AXUIElementCopyAttributeValue(win, kAXTitleAttribute as CFString, &titleRef) == .success {
            rawTitle = titleRef as? String
        }

        var docRef: CFTypeRef?
        var rawDoc: String? = nil
        if AXUIElementCopyAttributeValue(win, kAXDocumentAttribute as CFString, &docRef) == .success {
            if let str = docRef as? String {
                rawDoc = str
            } else if let url = docRef as? URL {
                rawDoc = url.absoluteString
            }
        }

        return (
            title: Self.sanitizeWindowTitle(rawTitle),
            document: Self.sanitizeDocumentName(rawDoc)
        )
    }

    private struct AXCapturePayload: @unchecked Sendable {
        let focusedElement: AXUIElement?
        let windowTitle: String
        let documentName: String
        let selectedText: String
        let surroundingText: String
        let isSecureField: Bool
    }

    nonisolated private static func performAXCapture(pid: pid_t) -> AXCapturePayload {
        let appElement = AXUIElementCreateApplication(pid)
        Self.applyAXTimeout(appElement)
        AXUIElementSetAttributeValue(appElement, "AXManualAccessibility" as CFString, kCFBooleanTrue)
        Thread.sleep(forTimeInterval: 0.015)

        var focusedElement: AXUIElement?

        let systemWide = AXUIElementCreateSystemWide()
        Self.applyAXTimeout(systemWide)
        var sysFocusedValue: CFTypeRef?
        if AXUIElementCopyAttributeValue(systemWide, kAXFocusedUIElementAttribute as CFString, &sysFocusedValue) == .success,
           let sysObj = sysFocusedValue {
            let candidate = sysObj as! AXUIElement
            Self.applyAXTimeout(candidate)
            var elemPID: pid_t = 0
            if AXUIElementGetPid(candidate, &elemPID) == .success, elemPID == pid {
                focusedElement = candidate
            }
        }

        if focusedElement == nil {
            var appFocusedValue: CFTypeRef?
            if AXUIElementCopyAttributeValue(appElement, kAXFocusedUIElementAttribute as CFString, &appFocusedValue) == .success,
               let appObj = appFocusedValue {
                let candidate = (appObj as! AXUIElement)
                Self.applyAXTimeout(candidate)
                focusedElement = candidate
            }
        }

        let windowMeta = Self.extractFocusedWindowMetadata(appElement: appElement, focusedElement: focusedElement)
        var selectedText = ""
        var surroundingText = ""
        var isSecureField = false

        if let focusedEl = focusedElement {
            Self.applyAXTimeout(focusedEl)

            var subroleRef: CFTypeRef?
            AXUIElementCopyAttributeValue(focusedEl, kAXSubroleAttribute as CFString, &subroleRef)
            var roleRef: CFTypeRef?
            AXUIElementCopyAttributeValue(focusedEl, kAXRoleAttribute as CFString, &roleRef)
            isSecureField = Self.isSecureSubrole(subroleRef as? String, role: roleRef as? String)

            if !isSecureField {
                var selRef: CFTypeRef?
                if AXUIElementCopyAttributeValue(focusedEl, kAXSelectedTextAttribute as CFString, &selRef) == .success,
                   let selStr = selRef as? String {
                    selectedText = Self.capSelectedText(selStr)
                }

                var selectedLocationUTF16: Int? = nil
                var selectedLengthUTF16: Int? = nil
                var rangeRef: CFTypeRef?
                if AXUIElementCopyAttributeValue(focusedEl, kAXSelectedTextRangeAttribute as CFString, &rangeRef) == .success,
                   let rangeObj = rangeRef,
                   CFGetTypeID(rangeObj) == AXValueGetTypeID() {
                    var cfRange = CFRange(location: 0, length: 0)
                    if AXValueGetValue(rangeObj as! AXValue, .cfRange, &cfRange), cfRange.location >= 0 {
                        selectedLocationUTF16 = cfRange.location
                        selectedLengthUTF16 = max(0, cfRange.length)
                    }
                }

                var valRef: CFTypeRef?
                if AXUIElementCopyAttributeValue(focusedEl, kAXValueAttribute as CFString, &valRef) == .success,
                   let valStr = valRef as? String {
                    surroundingText = Self.extractBalancedSurroundingText(
                        valStr,
                        selectedLocationUTF16: selectedLocationUTF16,
                        selectedLengthUTF16: selectedLengthUTF16
                    )
                }
            }
        }

        return AXCapturePayload(
            focusedElement: focusedElement,
            windowTitle: windowMeta.title,
            documentName: windowMeta.document,
            selectedText: selectedText,
            surroundingText: surroundingText,
            isSecureField: isSecureField
        )
    }

    public func captureContext() -> ActiveAppContext {
        refreshTrustStatus()
        savedFocusedElement = nil
        savedTargetPID = 0

        let target = resolveFrontmostTargetApp()
        savedTargetPID = target.pid
        let category = ActiveAppContext.categorize(bundleId: target.bundleId, appName: target.appName)

        let context = ActiveAppContext(
            appName: target.appName,
            bundleId: target.bundleId,
            category: category,
            processIdentifier: target.pid
        )
        if !isIgnoredTarget(bundleId: target.bundleId, appName: target.appName, pid: target.pid) {
            self.lastTargetApp = context
        }
        return context
    }

    /// Captures full AX window, document, selection, and surrounding cursor buffer off MainActor with bounded timeout.
    public func captureContextAsync(budgetMs: Int = 180) async -> ActiveAppContext {
        refreshTrustStatus()
        savedFocusedElement = nil

        let target = resolveFrontmostTargetApp()
        savedTargetPID = target.pid
        let category = ActiveAppContext.categorize(bundleId: target.bundleId, appName: target.appName)

        guard isAccessibilityTrusted && target.pid > 0 else {
            let baseline = ActiveAppContext(
                appName: target.appName,
                bundleId: target.bundleId,
                category: category,
                processIdentifier: target.pid
            )
            if !isIgnoredTarget(bundleId: target.bundleId, appName: target.appName, pid: target.pid) {
                self.lastTargetApp = baseline
            }
            return baseline
        }

        let targetPID = target.pid
        let payload: AXCapturePayload? = await withTaskGroup(of: AXCapturePayload?.self) { group in
            group.addTask {
                await Task.detached(priority: .userInitiated) {
                    Self.performAXCapture(pid: targetPID)
                }.value
            }
            group.addTask {
                try? await Task.sleep(nanoseconds: UInt64(max(50, budgetMs)) * 1_000_000)
                return nil
            }
            if let first = await group.next() {
                group.cancelAll()
                return first
            }
            return nil
        }

        if let element = payload?.focusedElement {
            self.savedFocusedElement = element
        }

        let context = ActiveAppContext(
            appName: target.appName,
            bundleId: target.bundleId,
            category: category,
            windowTitle: payload?.windowTitle ?? "",
            documentName: payload?.documentName ?? "",
            selectedText: payload?.selectedText ?? "",
            surroundingText: payload?.surroundingText ?? "",
            isSecureField: payload?.isSecureField ?? false,
            processIdentifier: target.pid
        )
        if !isIgnoredTarget(bundleId: target.bundleId, appName: target.appName, pid: target.pid) {
            self.lastTargetApp = context
        }
        return context
    }

    internal func resolveFrontmostTargetApp() -> (appName: String, bundleId: String, pid: pid_t) {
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

        return (
            appName: targetApp?.localizedName ?? lastTargetApp.appName,
            bundleId: targetApp?.bundleIdentifier ?? lastTargetApp.bundleId,
            pid: targetApp?.processIdentifier ?? lastTargetApp.processIdentifier
        )
    }
}
