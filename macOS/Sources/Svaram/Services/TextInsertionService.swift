import Foundation
import AppKit
import Carbon.HIToolbox

/// TextInsertionService handles synthesized keyboard events, direct AX text injection,
/// and comprehensive pasteboard snapshotting and restoration.
/// Conforms to Clean Code standards: strictly under 400 lines.
@MainActor
public final class TextInsertionService {
    public static let shared = TextInsertionService()

    // MARK: - Types
    public struct PasteboardItemSnapshot: Sendable {
        public let typesAndData: [(NSPasteboard.PasteboardType, Data)]
    }

    public init() {}

    // MARK: - Pasteboard Snapshot & Restore (BUG-11)

    public func captureSnapshot(of pasteboard: NSPasteboard = .general) -> [PasteboardItemSnapshot] {
        guard let items = pasteboard.pasteboardItems, !items.isEmpty else { return [] }
        return items.map { item in
            var entries: [(NSPasteboard.PasteboardType, Data)] = []
            for type in item.types {
                if let data = item.data(forType: type) {
                    entries.append((type, data))
                }
            }
            return PasteboardItemSnapshot(typesAndData: entries)
        }
    }

    public func restoreSnapshot(_ snapshot: [PasteboardItemSnapshot], to pasteboard: NSPasteboard = .general) {
        pasteboard.clearContents()
        guard !snapshot.isEmpty else { return }

        var newItems: [NSPasteboardItem] = []
        for itemSnap in snapshot {
            let pbItem = NSPasteboardItem()
            for (type, data) in itemSnap.typesAndData {
                pbItem.setData(data, forType: type)
            }
            newItems.append(pbItem)
        }
        pasteboard.writeObjects(newItems)
    }

    // MARK: - Execute Paste Pipeline

    public func pasteText(
        _ text: String,
        into context: ActiveAppContext,
        isAccessibilityTrusted: Bool,
        isTextFieldFocusedInSvaram: Bool,
        savedFocusedElement: AXUIElement?,
        savedTargetPID: pid_t,
        lastTargetApp: (bundleId: String, appName: String, processIdentifier: pid_t),
        restoreClipboard: Bool = true
    ) async -> (success: Bool, diagnostic: String) {
        let pasteboard = NSPasteboard.general
        let previousSnapshot = captureSnapshot(of: pasteboard)
        let previousChangeCount = pasteboard.changeCount

        // 1. Write structured text to NSPasteboard.general and verify changeCount
        pasteboard.clearContents()
        pasteboard.setString(text, forType: .string)
        try? await Task.sleep(nanoseconds: 10_000_000) // 10ms

        if pasteboard.changeCount == previousChangeCount {
            pasteboard.declareTypes([.string], owner: nil)
            pasteboard.setString(text, forType: .string)
            try? await Task.sleep(nanoseconds: 10_000_000)
        }

        let myPID = ProcessInfo.processInfo.processIdentifier

        // 2. If focused inside Svaram's own window text box, paste directly via responder chain
        if (context.processIdentifier == myPID || NSApp.isActive) && isTextFieldFocusedInSvaram {
            NSApp.sendAction(#selector(NSText.paste(_:)), to: nil, from: nil)
            scheduleClipboardRestore(previousSnapshot, enabled: restoreClipboard)
            return (true, "Pasted into Svaram text field")
        }

        // 3. Wait up to 240ms for physical Option/Alt modifier key release
        for _ in 0..<16 {
            let flags = CGEventSource.flagsState(.combinedSessionState)
            if !flags.contains(.maskAlternate) {
                break
            }
            try? await Task.sleep(nanoseconds: 15_000_000)
        }

        // 4. Focus target application and element
        let targetPID = (!isIgnoredTarget(bundleId: context.bundleId, appName: context.appName, pid: context.processIdentifier))
            ? context.processIdentifier
            : (savedTargetPID > 0 ? savedTargetPID : lastTargetApp.processIdentifier)

        if targetPID > 0 && targetPID != myPID {
            if let runningApp = NSRunningApplication(processIdentifier: targetPID) {
                if !runningApp.isActive {
                    runningApp.activate()
                    try? await Task.sleep(nanoseconds: 42_000_000)
                }
            }
        }

        var targetElement = savedFocusedElement
        if isAccessibilityTrusted {
            if let savedEl = targetElement {
                let focusErr = AXUIElementSetAttributeValue(savedEl, kAXFocusedAttribute as CFString, kCFBooleanTrue)
                if focusErr != .success && targetPID > 0 {
                    let appEl = AXUIElementCreateApplication(targetPID)
                    var currentFocus: CFTypeRef?
                    if AXUIElementCopyAttributeValue(appEl, kAXFocusedUIElementAttribute as CFString, &currentFocus) == .success,
                       let currentObj = currentFocus {
                        let fallbackEl = currentObj as! AXUIElement
                        AXUIElementSetAttributeValue(fallbackEl, kAXFocusedAttribute as CFString, kCFBooleanTrue)
                        targetElement = fallbackEl
                    }
                }
                try? await Task.sleep(nanoseconds: 42_000_000)
            } else if targetPID > 0 {
                let appEl = AXUIElementCreateApplication(targetPID)
                var currentFocus: CFTypeRef?
                if AXUIElementCopyAttributeValue(appEl, kAXFocusedUIElementAttribute as CFString, &currentFocus) == .success,
                   let currentObj = currentFocus {
                    let fallbackEl = currentObj as! AXUIElement
                    AXUIElementSetAttributeValue(fallbackEl, kAXFocusedAttribute as CFString, kCFBooleanTrue)
                    targetElement = fallbackEl
                    try? await Task.sleep(nanoseconds: 42_000_000)
                }
            }
        }

        let prePasteAXValue = isAccessibilityTrusted ? readAXValue(of: targetElement) : nil

        // 5. Primary Paste: Cmd+V synthesis via session event tap
        let vKeyCode = detectVKeyCode()
        var postedSessionEvent = false

        if let vDown = CGEvent(keyboardEventSource: nil, virtualKey: vKeyCode, keyDown: true),
           let vUp = CGEvent(keyboardEventSource: nil, virtualKey: vKeyCode, keyDown: false) {
            vDown.flags = .maskCommand
            vUp.flags = .maskCommand

            vDown.post(tap: .cgSessionEventTap)
            try? await Task.sleep(nanoseconds: 5_000_000)
            vUp.post(tap: .cgSessionEventTap)
            try? await Task.sleep(nanoseconds: 10_000_000)
            postedSessionEvent = true
        }

        var diagnostic = ""

        // 6. Verification & fallback
        if isAccessibilityTrusted, let element = targetElement, let beforeVal = prePasteAXValue {
            try? await Task.sleep(nanoseconds: 45_000_000)
            if let afterVal = readAXValue(of: element), afterVal == beforeVal {
                if tryDirectAXTextInsertion(text, into: element) {
                    diagnostic = "Pasted via direct AXSelectedText fallback into \(context.appName)"
                } else if let hidSource = CGEventSource(stateID: .combinedSessionState),
                          let hidDown = CGEvent(keyboardEventSource: hidSource, virtualKey: vKeyCode, keyDown: true),
                          let hidUp = CGEvent(keyboardEventSource: hidSource, virtualKey: vKeyCode, keyDown: false) {
                    hidDown.flags = .maskCommand
                    hidUp.flags = .maskCommand
                    hidDown.post(tap: .cghidEventTap)
                    try? await Task.sleep(nanoseconds: 5_000_000)
                    hidUp.post(tap: .cghidEventTap)
                    diagnostic = "Pasted via HID fallback into \(context.appName)"
                }
            } else {
                diagnostic = "Pasted via ⌘V into \(context.appName)"
            }
        } else if isAccessibilityTrusted && postedSessionEvent {
            diagnostic = "Pasted via ⌘V into \(context.appName)"
        } else {
            diagnostic = "Copied to clipboard (Accessibility permission needs reset in Settings)"
        }

        // 7. Asynchronously restore clipboard without holding the pill (BUG-11 / MAC-05)
        scheduleClipboardRestore(previousSnapshot, enabled: restoreClipboard)

        return (isAccessibilityTrusted, diagnostic)
    }

    private func scheduleClipboardRestore(_ snapshot: [PasteboardItemSnapshot], enabled: Bool) {
        guard enabled && !snapshot.isEmpty else { return }
        Task.detached(priority: .utility) {
            try? await Task.sleep(nanoseconds: 500_000_000)
            await MainActor.run {
                TextInsertionService.shared.restoreSnapshot(snapshot)
            }
        }
    }

    // MARK: - Helpers

    public func detectVKeyCode() -> CGKeyCode {
        guard let source = TISCopyCurrentKeyboardInputSource()?.takeRetainedValue() else {
            return CGKeyCode(kVK_ANSI_V)
        }
        guard let layoutDataRef = TISGetInputSourceProperty(source, kTISPropertyUnicodeKeyLayoutData) else {
            return CGKeyCode(kVK_ANSI_V)
        }
        let layoutData = unsafeBitCast(layoutDataRef, to: CFData.self)
        guard let layoutPtr = CFDataGetBytePtr(layoutData) else {
            return CGKeyCode(kVK_ANSI_V)
        }

        let header = layoutPtr.withMemoryRebound(to: UCKeyboardLayout.self, capacity: 1) { $0 }
        let candidateKeyCodes: [CGKeyCode] = [
            CGKeyCode(kVK_ANSI_V), 0x09, 0x0B, 0x2D, 0x2E, 0x2F, 0x08
        ]

        var deadKeyState: UInt32 = 0
        var actualStringLength = 0
        var unicodeString = [UniChar](repeating: 0, count: 4)

        for keyCode in candidateKeyCodes {
            let status = UCKeyTranslate(
                header,
                keyCode,
                UInt16(kUCKeyActionDown),
                0,
                UInt32(LMGetKbdType()),
                OptionBits(kUCKeyTranslateNoDeadKeysBit),
                &deadKeyState,
                4,
                &actualStringLength,
                &unicodeString
            )
            if status == noErr && actualStringLength > 0 {
                let char = Character(UnicodeScalar(unicodeString[0])!)
                if char == "v" || char == "V" {
                    return keyCode
                }
            }
        }
        return CGKeyCode(kVK_ANSI_V)
    }

    public func readAXValue(of element: AXUIElement?) -> String? {
        guard let el = element else { return nil }
        var valueRef: CFTypeRef?
        if AXUIElementCopyAttributeValue(el, kAXValueAttribute as CFString, &valueRef) == .success,
           let val = valueRef as? String {
            return val
        }
        return nil
    }

    public func tryDirectAXTextInsertion(_ text: String, into element: AXUIElement) -> Bool {
        var isSettable: DarwinBoolean = false
        if AXUIElementIsAttributeSettable(element, kAXSelectedTextAttribute as CFString, &isSettable) == .success,
           isSettable.boolValue {
            if AXUIElementSetAttributeValue(element, kAXSelectedTextAttribute as CFString, text as CFTypeRef) == .success {
                return true
            }
        }
        return false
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
