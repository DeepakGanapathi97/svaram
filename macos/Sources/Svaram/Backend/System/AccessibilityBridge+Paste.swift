import Foundation
import AppKit
import ApplicationServices
import Carbon.HIToolbox
import SvaramModels

extension AccessibilityBridge {
    public struct PasteboardItemSnapshot: @unchecked Sendable, Equatable {
        public let typesData: [NSPasteboard.PasteboardType: Data]
        public init(typesData: [NSPasteboard.PasteboardType: Data]) {
            self.typesData = typesData
        }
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
        let pasteboard = self.pasteboard
        pasteboard.clearContents()
        pasteboard.setString(text, forType: .string)
    }

    public func readTextFromClipboard() -> String? {
        pasteboard.string(forType: .string)
    }

    // MARK: - Detect Virtual KeyCode for 'v'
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
            return 0x09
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
            if status == noErr && actualLength == 1 && chars[0] == 0x76 {
                return CGKeyCode(keyCode)
            }
        }
        return 0x09
    }

    private func readAXValue(of element: AXUIElement?) -> String? {
        guard let element = element else { return nil }
        var valRef: CFTypeRef?
        if AXUIElementCopyAttributeValue(element, kAXValueAttribute as CFString, &valRef) == .success,
           let str = valRef as? String {
            return str
        }
        return nil
    }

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

    public func pasteText(
        _ text: String,
        into context: ActiveAppContext,
        restoreClipboard: Bool = false
    ) async -> Bool {
        refreshTrustStatus()

        let pasteboard = self.pasteboard
        let previousSnapshot = Self.capturePasteboardSnapshot(from: pasteboard)
        let previousChangeCount = pasteboard.changeCount

        pasteboard.clearContents()
        pasteboard.setString(text, forType: .string)

        if pasteboard.changeCount == previousChangeCount {
            pasteboard.declareTypes([.string], owner: nil)
            pasteboard.setString(text, forType: .string)
            try? await Task.sleep(nanoseconds: 8_000_000)
        } else {
            try? await Task.sleep(nanoseconds: 4_000_000)
        }
        let writtenChangeCount = pasteboard.changeCount

        let myPID = ProcessInfo.processInfo.processIdentifier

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

        for _ in 0..<16 {
            let flags = CGEventSource.flagsState(.combinedSessionState)
            if !flags.contains(.maskAlternate) {
                break
            }
            try? await Task.sleep(nanoseconds: 15_000_000)
        }

        let targetPID = (!isIgnoredTarget(bundleId: context.bundleId, appName: context.appName, pid: context.processIdentifier))
            ? context.processIdentifier
            : (savedTargetPID > 0 ? savedTargetPID : lastTargetApp.processIdentifier)

        var didSwitchAppOrFocus = false
        if targetPID > 0 && targetPID != myPID {
            if let runningApp = NSRunningApplication(processIdentifier: targetPID) {
                if !runningApp.isActive {
                    runningApp.activate()
                    didSwitchAppOrFocus = true
                    try? await Task.sleep(nanoseconds: 35_000_000)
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
                    try? await Task.sleep(nanoseconds: 25_000_000)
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

        let vKeyCode = detectVKeyCode()
        var postedSessionEvent = false

        if let vDown = CGEvent(keyboardEventSource: nil, virtualKey: vKeyCode, keyDown: true),
           let vUp = CGEvent(keyboardEventSource: nil, virtualKey: vKeyCode, keyDown: false) {
            vDown.flags = .maskCommand
            vUp.flags = .maskCommand

            vDown.post(tap: .cgSessionEventTap)
            try? await Task.sleep(nanoseconds: 5_000_000)
            vUp.post(tap: .cgSessionEventTap)
            try? await Task.sleep(nanoseconds: 8_000_000)
            postedSessionEvent = true
        }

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
            let pb = self.pasteboard
            guard pb.changeCount == writtenChangeCount else { return }
            Self.restorePasteboardSnapshot(previousSnapshot, to: pb)
        }
    }
}
