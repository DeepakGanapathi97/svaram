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

    public init(observeSystemEvents: Bool = true) {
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

    public struct PasteboardItemSnapshot: Sendable, Equatable {
        public let typesData: [NSPasteboard.PasteboardType: Data]
        public init(typesData: [NSPasteboard.PasteboardType: Data]) {
            self.typesData = typesData
        }
    }

    public var isTextFieldFocusedInSvaram: Bool {
        guard NSApp?.isActive == true, let keyWindow = NSApp?.keyWindow else { return false }
        return keyWindow.firstResponder is NSTextView
    }

    nonisolated private static func applyAXTimeout(_ element: AXUIElement, seconds: Float = 0.25) {
        AXUIElementSetMessagingTimeout(element, seconds)
    }

    @inline(__always)
    private func applyAXTimeout(_ element: AXUIElement, seconds: Float = 0.25) {
        Self.applyAXTimeout(element, seconds: seconds)
    }

    nonisolated public static func capturePasteboardSnapshot(from pasteboard: NSPasteboard) -> [PasteboardItemSnapshot] {
        guard let items = pasteboard.pasteboardItems else { return [] }
        return items.compactMap { item in
            var map: [NSPasteboard.PasteboardType: Data] = [:]
            for pbType in item.types {
                if let data = item.data(forType: pbType) {
                    map[pbType] = data
                }
            }
            return map.isEmpty ? nil : PasteboardItemSnapshot(typesData: map)
        }
    }

    nonisolated public static func restorePasteboardSnapshot(
        _ snapshot: [PasteboardItemSnapshot],
        to pasteboard: NSPasteboard
    ) {
        guard !snapshot.isEmpty else { return }
        pasteboard.clearContents()
        let items: [NSPasteboardItem] = snapshot.map { entry in
            let item = NSPasteboardItem()
            for (pbType, data) in entry.typesData {
                item.setData(data, forType: pbType)
            }
            return item
        }
        pasteboard.writeObjects(items)
    }

    public func writeTextToClipboard(_ text: String) {
        let pasteboard = NSPasteboard.general
        pasteboard.clearContents()
        pasteboard.setString(text, forType: .string)
    }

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
            // Strip query string and fragment to avoid exposing auth tokens in URLs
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

        let rawStart: Int
        let rawEnd: Int
        if let selLoc = selectedLocationUTF16, selLoc >= 0, selLoc <= totalLen {
            let selLen = max(0, min(selectedLengthUTF16 ?? 0, totalLen - selLoc))
            let selEnd = selLoc + selLen
            let boundedSelEnd = min(selEnd, selLoc + max(0, maxTotalUTF16 - maxBeforeUTF16))
            rawStart = max(0, selLoc - maxBeforeUTF16)
            rawEnd = min(totalLen, max(boundedSelEnd + maxAfterUTF16, rawStart + min(maxTotalUTF16, totalLen - rawStart)))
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
        // Enable AXManualAccessibility for Electron / Chromium apps (VS Code, Cursor, Chrome)
        AXUIElementSetAttributeValue(appElement, "AXManualAccessibility" as CFString, kCFBooleanTrue)
        // Brief settle on background worker thread so newly-enabled Chromium AX trees populate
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

    // MARK: - Store Focused App & Element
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

    /// Captures full AX window, document, selection, and surrounding cursor buffer off MainActor with a bounded timeout budget.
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

    private func resolveFrontmostTargetApp() -> (appName: String, bundleId: String, pid: pid_t) {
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

    // MARK: - Detect Virtual KeyCode for 'v' (Cached & recomputed on keyboard input source change)
    private func detectVKeyCode() -> CGKeyCode {
        if let cached = cachedVKeyCode {
            return cached
        }
        let code = computeVKeyCode()
        cachedVKeyCode = code
        return code
    }

    private func computeVKeyCode() -> CGKeyCode {
        guard let source = TISCopyCurrentKeyboardInputSource()?.takeRetainedValue(),
              let ptr = TISGetInputSourceProperty(source, kTISPropertyUnicodeKeyLayoutData) else {
            return 0x09 // kVK_ANSI_V
        }
        let layoutData = unsafeBitCast(ptr, to: CFData.self)
        guard let bytes = CFDataGetBytePtr(layoutData) else {
            return 0x09
        }
        let keyboardLayout = UnsafeRawPointer(bytes).assumingMemoryBound(to: UCKeyboardLayout.self)
        let keyboardType = UInt32(LMGetKbdType())

        for keyCode in UInt16(0)..<UInt16(128) {
            var deadKeyState: UInt32 = 0
            var chars = [UniChar](repeating: 0, count: 4)
            var actualLength: Int = 0
            let status = UCKeyTranslate(
                keyboardLayout,
                keyCode,
                UInt16(kUCKeyActionDown),
                0,
                keyboardType,
                UInt32(kUCKeyTranslateNoDeadKeysBit),
                &deadKeyState,
                chars.count,
                &actualLength,
                &chars
            )
            if status == noErr && actualLength == 1 && chars[0] == 0x76 { // 'v'
                return CGKeyCode(keyCode)
            }
        }
        return 0x09
    }

    // MARK: - Read AXValue Snapshot for Paste Verification
    private func readAXValue(of element: AXUIElement?) -> String? {
        guard let element = element else { return nil }
        var valRef: CFTypeRef?
        if AXUIElementCopyAttributeValue(element, kAXValueAttribute as CFString, &valRef) == .success,
           let str = valRef as? String {
            return str
        }
        return nil
    }

    // MARK: - Direct AXUIElement Insertion Fallback
    private func tryDirectAXTextInsertion(_ text: String, into element: AXUIElement) -> Bool {
        var isSettable = DarwinBoolean(false)
        if AXUIElementIsAttributeSettable(element, kAXSelectedTextAttribute as CFString, &isSettable) == .success,
           isSettable.boolValue {
            if AXUIElementSetAttributeValue(element, kAXSelectedTextAttribute as CFString, text as CFTypeRef) == .success {
                return true
            }
        }
        return false
    }

    // MARK: - Execute Paste Pipeline
    public func pasteText(
        _ text: String,
        into context: ActiveAppContext,
        restoreClipboard: Bool = false
    ) async -> Bool {
        refreshTrustStatus()

        let pasteboard = NSPasteboard.general
        let previousSnapshot = Self.capturePasteboardSnapshot(from: pasteboard)
        let previousChangeCount = pasteboard.changeCount

        // 1. Write structured text to NSPasteboard.general and verify changeCount immediately
        pasteboard.clearContents()
        pasteboard.setString(text, forType: .string)

        if pasteboard.changeCount == previousChangeCount {
            pasteboard.declareTypes([.string], owner: nil)
            pasteboard.setString(text, forType: .string)
            try? await Task.sleep(nanoseconds: 8_000_000)
        } else {
            try? await Task.sleep(nanoseconds: 4_000_000) // Brief pasteboard IPC settle
        }
        let writtenChangeCount = pasteboard.changeCount

        let myPID = ProcessInfo.processInfo.processIdentifier

        // 2. If focused inside Svaram's own window text box, paste directly via responder chain
        if (context.processIdentifier == myPID || NSApp?.isActive == true) && isTextFieldFocusedInSvaram {
            NSApp?.sendAction(#selector(NSText.paste(_:)), to: nil, from: nil)
            lastPasteDiagnostic = "Pasted into Svaram text field"
            scheduleClipboardRestoreIfNeeded(
                restoreClipboard: restoreClipboard,
                previousSnapshot: previousSnapshot,
                writtenChangeCount: writtenChangeCount
            )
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

        // 4. Focus stored target app and element only if not already focused (avoids unnecessary settle waits)
        let targetPID = (!isIgnoredTarget(bundleId: context.bundleId, appName: context.appName, pid: context.processIdentifier))
            ? context.processIdentifier
            : (savedTargetPID > 0 ? savedTargetPID : lastTargetApp.processIdentifier)

        var didSwitchAppOrFocus = false
        if targetPID > 0 && targetPID != myPID {
            if let runningApp = NSRunningApplication(processIdentifier: targetPID) {
                if !runningApp.isActive {
                    runningApp.activate()
                    didSwitchAppOrFocus = true
                    try? await Task.sleep(nanoseconds: 35_000_000) // 35ms focus settle
                }
            }
        }

        var targetElement = savedFocusedElement
        if isAccessibilityTrusted {
            if let savedEl = targetElement {
                applyAXTimeout(savedEl)
                var isAlreadyFocused = false
                if !didSwitchAppOrFocus {
                    var focusedRef: CFTypeRef?
                    if AXUIElementCopyAttributeValue(savedEl, kAXFocusedAttribute as CFString, &focusedRef) == .success,
                       let flag = focusedRef as? Bool {
                        isAlreadyFocused = flag
                    }
                }
                if !isAlreadyFocused {
                    let focusErr = AXUIElementSetAttributeValue(savedEl, kAXFocusedAttribute as CFString, kCFBooleanTrue)
                    if focusErr != .success && targetPID > 0 {
                        // Fallback: query current focus from the activated target app
                        let appEl = AXUIElementCreateApplication(targetPID)
                        applyAXTimeout(appEl)
                        var currentFocus: CFTypeRef?
                        if AXUIElementCopyAttributeValue(appEl, kAXFocusedUIElementAttribute as CFString, &currentFocus) == .success,
                           let currentObj = currentFocus {
                            let fallbackEl = currentObj as! AXUIElement
                            applyAXTimeout(fallbackEl)
                            AXUIElementSetAttributeValue(fallbackEl, kAXFocusedAttribute as CFString, kCFBooleanTrue)
                            targetElement = fallbackEl
                        }
                    }
                    try? await Task.sleep(nanoseconds: 25_000_000) // 25ms settle after focus recovery
                }
            } else if targetPID > 0 {
                let appEl = AXUIElementCreateApplication(targetPID)
                applyAXTimeout(appEl)
                var currentFocus: CFTypeRef?
                if AXUIElementCopyAttributeValue(appEl, kAXFocusedUIElementAttribute as CFString, &currentFocus) == .success,
                   let currentObj = currentFocus {
                    let fallbackEl = currentObj as! AXUIElement
                    applyAXTimeout(fallbackEl)
                    AXUIElementSetAttributeValue(fallbackEl, kAXFocusedAttribute as CFString, kCFBooleanTrue)
                    targetElement = fallbackEl
                    try? await Task.sleep(nanoseconds: 25_000_000)
                }
            }
        }

        let prePasteAXValue = isAccessibilityTrusted ? readAXValue(of: targetElement) : nil

        // 5. Primary Paste: CGEvent with nil source, flags = .maskCommand, posted to .cgSessionEventTap
        let vKeyCode = detectVKeyCode()
        var postedSessionEvent = false

        if let vDown = CGEvent(keyboardEventSource: nil, virtualKey: vKeyCode, keyDown: true),
           let vUp = CGEvent(keyboardEventSource: nil, virtualKey: vKeyCode, keyDown: false) {
            vDown.flags = .maskCommand
            vUp.flags = .maskCommand

            vDown.post(tap: .cgSessionEventTap)
            try? await Task.sleep(nanoseconds: 5_000_000) // 5ms keydown hold
            vUp.post(tap: .cgSessionEventTap)
            try? await Task.sleep(nanoseconds: 8_000_000) // 8ms keyup settle
            postedSessionEvent = true
        }

        // 6. Verify if paste landed when AXValue is readable; fallback to Direct AXSelectedText if unchanged
        if isAccessibilityTrusted, let element = targetElement, let beforeVal = prePasteAXValue {
            try? await Task.sleep(nanoseconds: 28_000_000)
            var afterVal = readAXValue(of: element)
            if afterVal == beforeVal {
                try? await Task.sleep(nanoseconds: 18_000_000)
                afterVal = readAXValue(of: element)
            }
            if let afterVal, afterVal == beforeVal {
                if tryDirectAXTextInsertion(text, into: element) {
                    lastPasteDiagnostic = "Pasted via direct AXSelectedText fallback into \(context.appName)"
                } else if let hidSource = CGEventSource(stateID: .combinedSessionState),
                          let hidDown = CGEvent(keyboardEventSource: hidSource, virtualKey: vKeyCode, keyDown: true),
                          let hidUp = CGEvent(keyboardEventSource: hidSource, virtualKey: vKeyCode, keyDown: false) {
                    // HID event tap fallback
                    hidDown.flags = .maskCommand
                    hidUp.flags = .maskCommand
                    hidDown.post(tap: .cghidEventTap)
                    try? await Task.sleep(nanoseconds: 5_000_000)
                    hidUp.post(tap: .cghidEventTap)
                    lastPasteDiagnostic = "Pasted via HID fallback into \(context.appName)"
                }
            } else {
                lastPasteDiagnostic = "Pasted via ⌘V into \(context.appName)"
            }
        } else if isAccessibilityTrusted && postedSessionEvent {
            lastPasteDiagnostic = "Pasted via ⌘V into \(context.appName)"
        } else {
            lastPasteDiagnostic = "Copied to clipboard (Accessibility permission needs reset in Settings)"
        }

        // 7. Restore clipboard asynchronously after 500ms if enabled so UI completion returns immediately
        scheduleClipboardRestoreIfNeeded(
            restoreClipboard: restoreClipboard,
            previousSnapshot: previousSnapshot,
            writtenChangeCount: writtenChangeCount
        )

        return isAccessibilityTrusted
    }

    private func scheduleClipboardRestoreIfNeeded(
        restoreClipboard: Bool,
        previousSnapshot: [PasteboardItemSnapshot],
        writtenChangeCount: Int
    ) {
        guard restoreClipboard, !previousSnapshot.isEmpty else { return }
        Task { @MainActor in
            try? await Task.sleep(nanoseconds: 500_000_000)
            let pb = NSPasteboard.general
            // Only restore if the user has not subsequently copied something else
            guard pb.changeCount == writtenChangeCount else { return }
            Self.restorePasteboardSnapshot(previousSnapshot, to: pb)
        }
    }
}
