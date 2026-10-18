import Foundation
import AppKit

@MainActor
public final class GlobalHotkeyService: ObservableObject {
    public var selectedHotkey: HotkeyOption = .rightOption

    public var onStartPushToTalk: (() -> Void)?
    public var onPromoteToLockedMode: (() -> Void)?
    public var onStopRecording: (() -> Void)?
    public var onCancelRecording: (() -> Void)?
    public var isCurrentlyRecording: (() -> Bool)?
    public var isCurrentlyLocked: (() -> Bool)?

    private var globalFlagsMonitor: Any?
    private var localFlagsMonitor: Any?
    private var globalKeyMonitor: Any?
    private var localKeyMonitor: Any?

    private var isHotkeyPhysicallyDown: Bool = false
    private var keyDownTimestamp: Date?
    private var stopOnRelease: Bool = false

    public init() {
        setupMonitors()
    }

    public func setupMonitors() {
        removeMonitors()

        globalFlagsMonitor = NSEvent.addGlobalMonitorForEvents(matching: .flagsChanged) { [weak self] event in
            Task { @MainActor [weak self] in
                self?.handleFlagsChanged(event)
            }
        }

        localFlagsMonitor = NSEvent.addLocalMonitorForEvents(matching: .flagsChanged) { [weak self] event in
            Task { @MainActor [weak self] in
                self?.handleFlagsChanged(event)
            }
            return event
        }

        globalKeyMonitor = NSEvent.addGlobalMonitorForEvents(matching: [.keyDown, .keyUp]) { [weak self] event in
            Task { @MainActor [weak self] in
                self?.handleKeyEvent(event)
            }
        }

        localKeyMonitor = NSEvent.addLocalMonitorForEvents(matching: [.keyDown, .keyUp]) { [weak self] event in
            Task { @MainActor [weak self] in
                self?.handleKeyEvent(event)
            }
            return event
        }
    }

    public func removeMonitors() {
        if let m = globalFlagsMonitor { NSEvent.removeMonitor(m); globalFlagsMonitor = nil }
        if let m = localFlagsMonitor { NSEvent.removeMonitor(m); localFlagsMonitor = nil }
        if let m = globalKeyMonitor { NSEvent.removeMonitor(m); globalKeyMonitor = nil }
        if let m = localKeyMonitor { NSEvent.removeMonitor(m); localKeyMonitor = nil }
    }

    private func handleFlagsChanged(_ event: NSEvent) {
        switch selectedHotkey {
        case .rightOption:
            // Support both Right Option (61) and Left Option (58) when no other modifier (Cmd/Ctrl) is held
            guard event.keyCode == 61 || event.keyCode == 58 else { return }
            let flags = event.modifierFlags.intersection(.deviceIndependentFlagsMask)
            if flags.contains(.command) || flags.contains(.control) {
                if isHotkeyPhysicallyDown {
                    isHotkeyPhysicallyDown = false
                    stopOnRelease = false
                    onCancelRecording?()
                }
                return
            }
            let isDown = flags.contains(.option)
            processTriggerTransition(isDown: isDown)

        case .fnGlobe:
            guard event.keyCode == 63 || event.modifierFlags.contains(.function) != isHotkeyPhysicallyDown else { return }
            let isDown = event.modifierFlags.contains(.function)
            processTriggerTransition(isDown: isDown)

        case .optionSpace, .controlSpace:
            if isHotkeyPhysicallyDown {
                let requiredFlag: NSEvent.ModifierFlags = (selectedHotkey == .optionSpace) ? .option : .control
                if !event.modifierFlags.contains(requiredFlag) {
                    processTriggerTransition(isDown: false)
                }
            }
        }
    }

    private func handleKeyEvent(_ event: NSEvent) {
        // Escape (keyCode 53) always cancels and closes the pill immediately
        if event.type == .keyDown && event.keyCode == 53 {
            isHotkeyPhysicallyDown = false
            stopOnRelease = false
            onCancelRecording?()
            return
        }

        // If Option alone is the trigger and the user presses another key while holding Option (e.g. Option+Arrow or Option+Char), cancel so normal shortcuts work
        if selectedHotkey == .rightOption && isHotkeyPhysicallyDown && event.type == .keyDown {
            let heldSoFar = keyDownTimestamp.map { Date().timeIntervalSince($0) } ?? 0
            if heldSoFar < 0.8 {
                isHotkeyPhysicallyDown = false
                stopOnRelease = false
                onCancelRecording?()
                return
            }
        }

        if event.isARepeat { return }

        switch selectedHotkey {
        case .optionSpace:
            if event.keyCode == 49 {
                if event.type == .keyDown && event.modifierFlags.contains(.option) {
                    processTriggerTransition(isDown: true)
                } else if event.type == .keyUp && isHotkeyPhysicallyDown {
                    processTriggerTransition(isDown: false)
                }
            }
        case .controlSpace:
            if event.keyCode == 49 {
                if event.type == .keyDown && event.modifierFlags.contains(.control) {
                    processTriggerTransition(isDown: true)
                } else if event.type == .keyUp && isHotkeyPhysicallyDown {
                    processTriggerTransition(isDown: false)
                }
            }
        case .rightOption, .fnGlobe:
            break
        }
    }

    private func processTriggerTransition(isDown: Bool) {
        if isDown && !isHotkeyPhysicallyDown {
            isHotkeyPhysicallyDown = true
            keyDownTimestamp = Date()

            let recording = isCurrentlyRecording?() ?? false
            if recording {
                stopOnRelease = true
            } else {
                stopOnRelease = false
                onStartPushToTalk?()
            }
        } else if !isDown && isHotkeyPhysicallyDown {
            isHotkeyPhysicallyDown = false
            let heldDuration = keyDownTimestamp.map { Date().timeIntervalSince($0) } ?? 0
            keyDownTimestamp = nil

            if stopOnRelease {
                stopOnRelease = false
                onStopRecording?()
                return
            }

            // If held for 0.22s or longer, it's a push-to-talk release -> stop and paste
            if heldDuration >= 0.22 {
                onStopRecording?()
            } else {
                // Short tap promotes to hands-free locked mode if recording, or cancels if empty
                if isCurrentlyRecording?() == true {
                    onPromoteToLockedMode?()
                } else {
                    onStopRecording?()
                }
            }
        }
    }
}
