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
    public var isSessionActive: (() -> Bool)?

    private var globalFlagsMonitor: Any?
    private var localFlagsMonitor: Any?
    private var globalKeyMonitor: Any?
    private var localKeyMonitor: Any?

    private var isHotkeyPhysicallyDown: Bool = false
    private var sessionStartTime: Date?

    public init(installMonitors: Bool = true) {
        if installMonitors {
            setupMonitors()
        }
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
        processFlagsChangedForTesting(keyCode: event.keyCode, modifierFlags: event.modifierFlags)
    }

    private func handleKeyEvent(_ event: NSEvent) {
        guard event.type == .keyDown else { return }
        processKeyDown(keyCode: event.keyCode)
    }

    public func processKeyDown(keyCode: UInt16, now: Date = Date()) {
        // Escape (keyCode 53) cancels ONLY when an active recording or non-resting floating pill session exists
        if keyCode == 53 {
            let active = isSessionActive?() ?? (isCurrentlyRecording?() ?? false)
            isHotkeyPhysicallyDown = false
            sessionStartTime = nil
            if active {
                onCancelRecording?()
            }
            return
        }

        // If Option alone is the trigger and the user presses another key while holding Option during an active recording (< 0.8s),
        // cancel so normal Option shortcuts (e.g., Option+Arrow, Option+Backspace) work seamlessly.
        let recording = isCurrentlyRecording?() ?? false
        if (selectedHotkey == .rightOption || selectedHotkey == .leftOption) && isHotkeyPhysicallyDown && recording {
            let heldSoFar = sessionStartTime.map { now.timeIntervalSince($0) } ?? 0
            if heldSoFar < 0.8 {
                isHotkeyPhysicallyDown = false
                sessionStartTime = nil
                onCancelRecording?()
                return
            }
        }
    }

    public func processFlagsChangedForTesting(keyCode: UInt16, modifierFlags: NSEvent.ModifierFlags, now: Date = Date()) {
        switch selectedHotkey {
        case .rightOption:
            guard keyCode == 61 else { return }
            let flags = modifierFlags.intersection(.deviceIndependentFlagsMask)
            if flags.contains(.command) || flags.contains(.control) {
                if isHotkeyPhysicallyDown {
                    isHotkeyPhysicallyDown = false
                    sessionStartTime = nil
                    if isSessionActive?() ?? (isCurrentlyRecording?() ?? false) {
                        onCancelRecording?()
                    }
                }
                return
            }
            processTriggerTransition(isDown: flags.contains(.option), now: now)

        case .leftOption:
            guard keyCode == 58 else { return }
            let flags = modifierFlags.intersection(.deviceIndependentFlagsMask)
            if flags.contains(.command) || flags.contains(.control) {
                if isHotkeyPhysicallyDown {
                    isHotkeyPhysicallyDown = false
                    sessionStartTime = nil
                    if isSessionActive?() ?? (isCurrentlyRecording?() ?? false) {
                        onCancelRecording?()
                    }
                }
                return
            }
            processTriggerTransition(isDown: flags.contains(.option), now: now)

        case .fnGlobe:
            guard keyCode == 63 || modifierFlags.contains(.function) != isHotkeyPhysicallyDown else { return }
            processTriggerTransition(isDown: modifierFlags.contains(.function), now: now)
        }
    }

    private func processTriggerTransition(isDown: Bool, now: Date = Date()) {
        if isDown && !isHotkeyPhysicallyDown {
            isHotkeyPhysicallyDown = true

            let recording = isCurrentlyRecording?() ?? false
            if recording {
                // If recording started very recently (< 0.25s), guard against accidental switch flutter
                if let start = sessionStartTime, now.timeIntervalSince(start) < 0.25 {
                    return
                }
                sessionStartTime = nil
                onStopRecording?()
            } else {
                // Press once to start hands-free voice session
                sessionStartTime = now
                onStartPushToTalk?()
                onPromoteToLockedMode?()
            }
        } else if !isDown && isHotkeyPhysicallyDown {
            // Releasing the key does NOT stop recording — Svaram listens hands-free until pressed again!
            isHotkeyPhysicallyDown = false
        }
    }
}
