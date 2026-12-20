import Foundation
import AppKit
import ApplicationServices
import os
import SvaramModels

@MainActor
public final class GlobalHotkeyService: ObservableObject {
    /// Minimum physical hold duration on key-up that stops Push-to-Talk directly.
    public static let holdThreshold: TimeInterval = 0.25
    /// Maximum gap after a short release to accept a second tap as double-tap lock.
    public static let doubleTapWindow: TimeInterval = 0.35
    /// Minimum interval after starting or locking before a tap stops hands-free recording.
    public static let flutterGuardWindow: TimeInterval = 0.25
    /// Interval while holding a modifier trigger during which another key cancels as a native shortcut chord.
    public static let chordCancelWindow: TimeInterval = 0.8

    public var selectedHotkey: HotkeyOption = .rightOption {
        didSet {
            if oldValue != selectedHotkey {
                resetAllTracking()
            }
        }
    }

    public var customHotkey: CustomHotkeyBinding? {
        didSet {
            if oldValue != customHotkey {
                resetAllTracking()
                syncSuppressionSnapshot()
                updateEventTapStateIfNeeded()
            }
        }
    }

    public var onStartPushToTalk: (() -> Void)?
    public var onPromoteToLockedMode: (() -> Void)?
    public var onStopRecording: (() -> Void)?
    public var onCancelRecording: (() -> Void)?
    /// Silent cancellation used when a single short tap expires or an Option chord aborts.
    public var onCancelSilently: (() -> Void)?
    public var isCurrentlyRecording: (() -> Bool)?
    public var isCurrentlyLocked: (() -> Bool)?
    public var isSessionActive: (() -> Bool)?

    /// Delay used by the runtime timer before expiring an isolated short tap; tests may shorten it.
    public var doubleTapTimeoutDelay: TimeInterval = GlobalHotkeyService.doubleTapWindow

    private var globalFlagsMonitor: Any?
    private var localFlagsMonitor: Any?
    private var globalKeyMonitor: Any?
    private var localKeyMonitor: Any?
    private var activeEventTap: CFMachPort?
    private var eventTapRunLoopSource: CFRunLoopSource?
    private let monitorsInstalled: Bool

    private var isHotkeyPhysicallyDown: Bool = false
    private var pressDownTime: Date?
    private var sessionStartTime: Date?
    private var lockStartTime: Date?
    private var pendingDoubleTapDeadline: Date?
    private var isLockedSession: Bool = false
    private var ignoreReleaseUntilNextPress: Bool = false
    private var pendingTapWorkItem: DispatchWorkItem?
    private var pendingTapTimerId: UUID?

    private struct SuppressionSnapshot: Sendable {
        var isCapturing: Bool = false
        var nonModifierTriggerKeys: Set<UInt16> = []
    }

    private let suppressionLock = OSAllocatedUnfairLock(initialState: SuppressionSnapshot())
    private var pressedCustomKeyCodes: Set<UInt16> = []
    private var shortcutCaptureCallback: ((_ keyCodes: [UInt16], _ isRelease: Bool) -> Void)?
    private var captureKeysDown: Set<UInt16> = []

    public init(installMonitors: Bool = true) {
        self.monitorsInstalled = installMonitors
        if installMonitors {
            setupMonitors()
        }
    }

    public func beginShortcutCapture(_ callback: @escaping (_ keyCodes: [UInt16], _ isRelease: Bool) -> Void) {
        captureKeysDown.removeAll()
        shortcutCaptureCallback = callback
        syncSuppressionSnapshot()
        updateEventTapStateIfNeeded()
    }

    public func endShortcutCapture() {
        shortcutCaptureCallback = nil
        captureKeysDown.removeAll()
        syncSuppressionSnapshot()
        updateEventTapStateIfNeeded()
    }

    public func setupMonitors() {
        removeMonitors()

        globalFlagsMonitor = NSEvent.addGlobalMonitorForEvents(matching: .flagsChanged) { [weak self] event in
            let code = event.keyCode
            let flags = event.modifierFlags
            Task { @MainActor [weak self] in
                self?.handleFlagsChangedValues(keyCode: code, modifierFlags: flags)
            }
        }

        localFlagsMonitor = NSEvent.addLocalMonitorForEvents(matching: .flagsChanged) { [weak self] event in
            let code = event.keyCode
            let flags = event.modifierFlags
            Task { @MainActor [weak self] in
                self?.handleFlagsChangedValues(keyCode: code, modifierFlags: flags)
            }
            return event
        }

        globalKeyMonitor = NSEvent.addGlobalMonitorForEvents(matching: [.keyDown, .keyUp]) { [weak self] event in
            let isDown = event.type == .keyDown
            let isRepeat = isDown && event.isARepeat
            let code = event.keyCode
            let flags = event.modifierFlags
            Task { @MainActor [weak self] in
                guard !isRepeat else { return }
                if isDown {
                    self?.processKeyDown(keyCode: code, modifierFlags: flags)
                } else {
                    self?.processKeyUp(keyCode: code, modifierFlags: flags)
                }
            }
        }

        localKeyMonitor = NSEvent.addLocalMonitorForEvents(matching: [.keyDown, .keyUp]) { [weak self] event in
            let isDown = event.type == .keyDown
            let isRepeat = isDown && event.isARepeat
            let code = event.keyCode
            let flags = event.modifierFlags
            let suppressLocal = isDown && self?.shouldSuppressNonIsolated(keyCode: code) == true
            Task { @MainActor [weak self] in
                guard !isRepeat else { return }
                if isDown {
                    self?.processKeyDown(keyCode: code, modifierFlags: flags)
                } else {
                    self?.processKeyUp(keyCode: code, modifierFlags: flags)
                }
            }
            return suppressLocal ? nil : event
        }

        updateEventTapStateIfNeeded()
    }

    public func removeMonitors() {
        if let m = globalFlagsMonitor { NSEvent.removeMonitor(m); globalFlagsMonitor = nil }
        if let m = localFlagsMonitor { NSEvent.removeMonitor(m); localFlagsMonitor = nil }
        if let m = globalKeyMonitor { NSEvent.removeMonitor(m); globalKeyMonitor = nil }
        if let m = localKeyMonitor { NSEvent.removeMonitor(m); localKeyMonitor = nil }
        teardownEventTap()
    }

    private func handleFlagsChangedValues(keyCode: UInt16, modifierFlags: NSEvent.ModifierFlags) {
        processFlagsChangedForTesting(keyCode: keyCode, modifierFlags: modifierFlags)
    }

    public func processKeyDown(keyCode: UInt16, now: Date = Date()) {
        processKeyDown(keyCode: keyCode, modifierFlags: [], now: now)
    }

    public func processKeyDown(keyCode: UInt16, modifierFlags: NSEvent.ModifierFlags, now: Date = Date()) {
        if shortcutCaptureCallback != nil {
            handleCaptureKeyTransition(keyCode: keyCode, isDown: true, modifierFlags: modifierFlags)
            return
        }

        // Escape (keyCode 53) cancels ONLY when an active recording, pending tap, or listening pill exists.
        if keyCode == HotkeyKeyCatalog.escape {
            let active = (isSessionActive?() ?? (isCurrentlyRecording?() ?? false)) || (pendingDoubleTapDeadline != nil)
            resetAllTracking()
            if active {
                onCancelRecording?()
            }
            return
        }

        if let customHotkey {
            pressedCustomKeyCodes.insert(keyCode)
            evaluateCustomTrigger(eventKeyCode: keyCode, isDown: true, customHotkey: customHotkey, now: now)
            return
        }

        // If Option alone is the trigger and the user presses another key while holding Option (< 0.8s),
        // silently cancel so native shortcuts (Option+Arrow, Option+Backspace) work without interruption.
        let recordingOrPending = (isCurrentlyRecording?() ?? false) || (isSessionActive?() ?? false) || (pendingDoubleTapDeadline != nil)
        if (selectedHotkey == .rightOption || selectedHotkey == .leftOption) && isHotkeyPhysicallyDown && recordingOrPending {
            let heldSoFar = sessionStartTime.map { now.timeIntervalSince($0) } ?? 0
            if heldSoFar < Self.chordCancelWindow {
                resetAllTracking()
                emitSilentCancel()
                return
            }
        }
    }

    public func processKeyUp(keyCode: UInt16, modifierFlags: NSEvent.ModifierFlags = [], now: Date = Date()) {
        if shortcutCaptureCallback != nil {
            handleCaptureKeyTransition(keyCode: keyCode, isDown: false, modifierFlags: modifierFlags)
            return
        }

        guard let customHotkey else { return }
        pressedCustomKeyCodes.remove(keyCode)
        evaluateCustomTrigger(eventKeyCode: keyCode, isDown: false, customHotkey: customHotkey, now: now)
    }

    public func processFlagsChangedForTesting(keyCode: UInt16, modifierFlags: NSEvent.ModifierFlags, now: Date = Date()) {
        let flags = modifierFlags.intersection(.deviceIndependentFlagsMask)

        if shortcutCaptureCallback != nil {
            if let isDown = isModifierKeyDown(keyCode: keyCode, flags: flags) {
                handleCaptureKeyTransition(keyCode: keyCode, isDown: isDown, modifierFlags: flags)
            }
            return
        }

        if let customHotkey {
            if let isDown = isModifierKeyDown(keyCode: keyCode, flags: flags) {
                if isDown {
                    pressedCustomKeyCodes.insert(keyCode)
                } else {
                    pressedCustomKeyCodes.remove(keyCode)
                }
                clearReleasedModifiersFromPressedSet(flags: flags)
                evaluateCustomTrigger(eventKeyCode: keyCode, isDown: isDown, customHotkey: customHotkey, now: now)
            }
            return
        }

        switch selectedHotkey {
        case .rightOption, .leftOption:
            // Cancel Option press immediately when Cmd or Ctrl is pressed at any keyCode so Option+Cmd/Ctrl shortcuts never record.
            if isHotkeyPhysicallyDown && (flags.contains(.command) || flags.contains(.control)) {
                let active = (isSessionActive?() ?? (isCurrentlyRecording?() ?? false)) || (pendingDoubleTapDeadline != nil)
                resetAllTracking()
                if active {
                    emitSilentCancel()
                }
                return
            }

            let expectedKeyCode: UInt16 = (selectedHotkey == .rightOption) ? 61 : 58
            guard keyCode == expectedKeyCode else { return }
            if flags.contains(.command) || flags.contains(.control) {
                return
            }
            processTriggerTransition(isDown: flags.contains(.option), now: now)

        case .fnGlobe:
            guard keyCode == 63 || modifierFlags.contains(.function) != isHotkeyPhysicallyDown else { return }
            processTriggerTransition(isDown: modifierFlags.contains(.function), now: now)
        }
    }

    /// Clears transient double-tap/lock tracking when a UI action stops or cancels the active session.
    public func resetInteractionState() {
        cancelPendingTapTimer()
        pendingDoubleTapDeadline = nil
        sessionStartTime = nil
        lockStartTime = nil
        isLockedSession = false
        pressDownTime = nil
        ignoreReleaseUntilNextPress = isHotkeyPhysicallyDown
    }

    /// Deterministically expires a pending isolated single tap in unit tests when advancing fake timestamps.
    @discardableResult
    public func expirePendingTapIfNeeded(now: Date = Date()) -> Bool {
        guard let deadline = pendingDoubleTapDeadline, now > deadline else { return false }
        return performPendingTapExpiration()
    }

    private func evaluateCustomTrigger(
        eventKeyCode: UInt16,
        isDown: Bool,
        customHotkey: CustomHotkeyBinding,
        now: Date
    ) {
        let targetSet = Set(customHotkey.keyCodes)
        guard targetSet.contains(eventKeyCode) else {
            let modifierOnly = customHotkey.keyCodes.allSatisfy(HotkeyKeyCatalog.isModifier)
            let recordingOrPending = (isCurrentlyRecording?() ?? false) || (isSessionActive?() ?? false) || (pendingDoubleTapDeadline != nil)
            if modifierOnly && isDown && isHotkeyPhysicallyDown && recordingOrPending {
                let heldSoFar = sessionStartTime.map { now.timeIntervalSince($0) } ?? 0
                if heldSoFar < Self.chordCancelWindow {
                    resetAllTracking()
                    emitSilentCancel()
                }
            }
            return
        }

        let allTargetsDown = targetSet.isSubset(of: pressedCustomKeyCodes)
        let hasExtraKeys = pressedCustomKeyCodes.contains { !targetSet.contains($0) }

        if isDown {
            if allTargetsDown && !hasExtraKeys && !isHotkeyPhysicallyDown {
                processTriggerTransition(isDown: true, now: now)
            }
        } else if isHotkeyPhysicallyDown && !allTargetsDown {
            processTriggerTransition(isDown: false, now: now)
        }
    }

    private func handleCaptureKeyTransition(keyCode: UInt16, isDown: Bool, modifierFlags: NSEvent.ModifierFlags) {
        guard let callback = shortcutCaptureCallback else { return }

        if keyCode == HotkeyKeyCatalog.escape && isDown {
            captureKeysDown.removeAll()
            callback([HotkeyKeyCatalog.escape], false)
            return
        }

        if isDown {
            if keyCode == HotkeyKeyCatalog.capsLock && captureKeysDown.isEmpty {
                callback([HotkeyKeyCatalog.capsLock], false)
                callback([HotkeyKeyCatalog.capsLock], true)
                return
            }

            if captureKeysDown.insert(keyCode).inserted {
                let snapshot = HotkeyKeyCatalog.sortCanonical(Array(captureKeysDown))
                callback(snapshot, false)
            }
        } else if captureKeysDown.contains(keyCode) {
            let releaseSnapshot = HotkeyKeyCatalog.sortCanonical(Array(captureKeysDown))
            captureKeysDown.remove(keyCode)
            callback(releaseSnapshot, true)
        }
    }

    private func isModifierKeyDown(keyCode: UInt16, flags: NSEvent.ModifierFlags) -> Bool? {
        switch keyCode {
        case HotkeyKeyCatalog.leftOption, HotkeyKeyCatalog.rightOption:
            return flags.contains(.option)
        case HotkeyKeyCatalog.leftControl, HotkeyKeyCatalog.rightControl:
            return flags.contains(.control)
        case HotkeyKeyCatalog.leftShift, HotkeyKeyCatalog.rightShift:
            return flags.contains(.shift)
        case HotkeyKeyCatalog.leftCommand, HotkeyKeyCatalog.rightCommand:
            return flags.contains(.command)
        case HotkeyKeyCatalog.fnGlobe:
            return flags.contains(.function)
        case HotkeyKeyCatalog.capsLock:
            return flags.contains(.capsLock)
        default:
            return nil
        }
    }

    private func clearReleasedModifiersFromPressedSet(flags: NSEvent.ModifierFlags) {
        if !flags.contains(.option) {
            pressedCustomKeyCodes.remove(HotkeyKeyCatalog.leftOption)
            pressedCustomKeyCodes.remove(HotkeyKeyCatalog.rightOption)
        }
        if !flags.contains(.control) {
            pressedCustomKeyCodes.remove(HotkeyKeyCatalog.leftControl)
            pressedCustomKeyCodes.remove(HotkeyKeyCatalog.rightControl)
        }
        if !flags.contains(.shift) {
            pressedCustomKeyCodes.remove(HotkeyKeyCatalog.leftShift)
            pressedCustomKeyCodes.remove(HotkeyKeyCatalog.rightShift)
        }
        if !flags.contains(.command) {
            pressedCustomKeyCodes.remove(HotkeyKeyCatalog.leftCommand)
            pressedCustomKeyCodes.remove(HotkeyKeyCatalog.rightCommand)
        }
        if !flags.contains(.function) {
            pressedCustomKeyCodes.remove(HotkeyKeyCatalog.fnGlobe)
        }
    }

    private func syncSuppressionSnapshot() {
        let capturing = shortcutCaptureCallback != nil
        let nonModKeys: Set<UInt16> = {
            guard let customHotkey, customHotkey.containsNonModifierKey else { return [] }
            return Set(customHotkey.keyCodes.filter { !HotkeyKeyCatalog.isModifier($0) })
        }()
        suppressionLock.withLock { state in
            state.isCapturing = capturing
            state.nonModifierTriggerKeys = nonModKeys
        }
    }

    nonisolated private func shouldSuppressNonIsolated(keyCode: UInt16) -> Bool {
        suppressionLock.withLock { state in
            if state.isCapturing {
                return keyCode != HotkeyKeyCatalog.escape
            }
            return state.nonModifierTriggerKeys.contains(keyCode)
        }
    }

    private func updateEventTapStateIfNeeded() {
        guard monitorsInstalled else { return }
        let needsSuppressionTap = (shortcutCaptureCallback != nil) || (customHotkey?.containsNonModifierKey == true)
        guard needsSuppressionTap else {
            teardownEventTap()
            return
        }
        guard activeEventTap == nil, AXIsProcessTrusted() else { return }

        let mask = (1 << CGEventType.keyDown.rawValue) | (1 << CGEventType.keyUp.rawValue)
        let refcon = Unmanaged.passUnretained(self).toOpaque()
        guard let tap = CGEvent.tapCreate(
            tap: .cgSessionEventTap,
            place: .headInsertEventTap,
            options: .defaultTap,
            eventsOfInterest: CGEventMask(mask),
            callback: { _, type, event, userInfo in
                guard let userInfo else { return Unmanaged.passUnretained(event) }
                let service = Unmanaged<GlobalHotkeyService>.fromOpaque(userInfo).takeUnretainedValue()
                if type == .tapDisabledByTimeout || type == .tapDisabledByUserInput {
                    Task { @MainActor [weak service] in
                        if let activeTap = service?.activeEventTap {
                            CGEvent.tapEnable(tap: activeTap, enable: true)
                        }
                    }
                    return Unmanaged.passUnretained(event)
                }
                let keyCode = UInt16(event.getIntegerValueField(.keyboardEventKeycode))
                return service.shouldSuppressNonIsolated(keyCode: keyCode) ? nil : Unmanaged.passUnretained(event)
            },
            userInfo: refcon
        ) else {
            return
        }

        let source = CFMachPortCreateRunLoopSource(kCFAllocatorDefault, tap, 0)
        if let source {
            CFRunLoopAddSource(CFRunLoopGetMain(), source, .commonModes)
            CGEvent.tapEnable(tap: tap, enable: true)
            activeEventTap = tap
            eventTapRunLoopSource = source
        }
    }

    private func teardownEventTap() {
        if let source = eventTapRunLoopSource {
            CFRunLoopRemoveSource(CFRunLoopGetMain(), source, .commonModes)
            eventTapRunLoopSource = nil
        }
        if let tap = activeEventTap {
            CGEvent.tapEnable(tap: tap, enable: false)
            CFMachPortInvalidate(tap)
            activeEventTap = nil
        }
    }

    private func processTriggerTransition(isDown: Bool, now: Date = Date()) {
        if isDown {
            _ = expirePendingTapIfNeeded(now: now)
            guard !isHotkeyPhysicallyDown else { return }

            isHotkeyPhysicallyDown = true
            pressDownTime = now

            if pendingDoubleTapDeadline != nil {
                cancelPendingTapTimer()
                pendingDoubleTapDeadline = nil
                if (isCurrentlyRecording?() ?? false) || (isSessionActive?() ?? false) {
                    isLockedSession = true
                    lockStartTime = now
                    ignoreReleaseUntilNextPress = false
                    onPromoteToLockedMode?()
                    return
                }
            }

            let recording = isCurrentlyRecording?() ?? false
            if recording {
                // Guard against accidental switch flutter right after start or double-tap lock.
                if let guardOrigin = lockStartTime ?? sessionStartTime,
                   now.timeIntervalSince(guardOrigin) < Self.flutterGuardWindow {
                    return
                }
                cancelPendingTapTimer()
                pendingDoubleTapDeadline = nil
                sessionStartTime = nil
                lockStartTime = nil
                isLockedSession = false
                ignoreReleaseUntilNextPress = true
                onStopRecording?()
            } else {
                cancelPendingTapTimer()
                pendingDoubleTapDeadline = nil
                sessionStartTime = now
                lockStartTime = nil
                isLockedSession = false
                ignoreReleaseUntilNextPress = false
                onStartPushToTalk?()
            }
        } else if isHotkeyPhysicallyDown {
            isHotkeyPhysicallyDown = false
            let heldDuration = pressDownTime.map { now.timeIntervalSince($0) } ?? 0
            pressDownTime = nil

            if ignoreReleaseUntilNextPress {
                ignoreReleaseUntilNextPress = false
                return
            }

            let recording = isCurrentlyRecording?() ?? false
            let active = recording || (isSessionActive?() ?? false)
            let locked = isLockedSession || (isCurrentlyLocked?() ?? false)

            guard active else {
                cancelPendingTapTimer()
                pendingDoubleTapDeadline = nil
                sessionStartTime = nil
                lockStartTime = nil
                isLockedSession = false
                return
            }

            if locked {
                // Releasing after double-tap lock keeps listening hands-free until the user taps again.
                return
            }

            if heldDuration >= Self.holdThreshold {
                // Held >= 0.25s: Push-to-Talk release stops and finishes immediately.
                cancelPendingTapTimer()
                pendingDoubleTapDeadline = nil
                sessionStartTime = nil
                lockStartTime = nil
                isLockedSession = false
                onStopRecording?()
            } else {
                // Released quickly (< 0.25s): wait briefly for a second tap to lock, or silently cancel an isolated tap.
                schedulePendingTapTimeout(from: now)
            }
        }
    }

    private func schedulePendingTapTimeout(from releaseTime: Date) {
        cancelPendingTapTimer()
        let deadline = releaseTime.addingTimeInterval(Self.doubleTapWindow)
        pendingDoubleTapDeadline = deadline
        let timerId = UUID()
        pendingTapTimerId = timerId
        let delay = max(0.01, doubleTapTimeoutDelay)
        let workItem = DispatchWorkItem { [weak self] in
            Task { @MainActor [weak self] in
                guard let self = self,
                      self.pendingTapTimerId == timerId,
                      self.pendingDoubleTapDeadline == deadline,
                      !self.isHotkeyPhysicallyDown,
                      !self.isLockedSession else { return }
                _ = self.performPendingTapExpiration()
            }
        }
        pendingTapWorkItem = workItem
        DispatchQueue.main.asyncAfter(deadline: .now() + delay, execute: workItem)
    }

    @discardableResult
    private func performPendingTapExpiration() -> Bool {
        cancelPendingTapTimer()
        let wasPending = (pendingDoubleTapDeadline != nil)
        pendingDoubleTapDeadline = nil
        sessionStartTime = nil
        lockStartTime = nil
        isLockedSession = false
        guard wasPending else { return false }
        if (isCurrentlyRecording?() ?? false) || (isSessionActive?() ?? false) {
            emitSilentCancel()
        }
        return true
    }

    private func cancelPendingTapTimer() {
        pendingTapWorkItem?.cancel()
        pendingTapWorkItem = nil
        pendingTapTimerId = nil
    }

    private func resetAllTracking() {
        cancelPendingTapTimer()
        isHotkeyPhysicallyDown = false
        pressDownTime = nil
        sessionStartTime = nil
        lockStartTime = nil
        pendingDoubleTapDeadline = nil
        isLockedSession = false
        ignoreReleaseUntilNextPress = false
        pressedCustomKeyCodes.removeAll()
    }

    private func emitSilentCancel() {
        if let onCancelSilently {
            onCancelSilently()
        } else {
            onCancelRecording?()
        }
    }
}
