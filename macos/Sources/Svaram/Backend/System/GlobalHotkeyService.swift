import Foundation
import AppKit
import SvaramModels

@MainActor
public final class GlobalHotkeyService: ObservableObject {
    /// Minimum physical hold duration on key-up that stops Push-to-Talk directly.
    public static let holdThreshold: TimeInterval = 0.25
    /// Maximum gap after a short release to accept a second tap as double-tap lock.
    public static let doubleTapWindow: TimeInterval = 0.35
    /// Minimum interval after starting or locking before a tap stops hands-free recording.
    public static let flutterGuardWindow: TimeInterval = 0.25
    /// Interval while holding Option during which another key cancels as a native shortcut chord.
    public static let chordCancelWindow: TimeInterval = 0.8

    public var selectedHotkey: HotkeyOption = .rightOption {
        didSet {
            if oldValue != selectedHotkey {
                resetAllTracking()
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

    private var isHotkeyPhysicallyDown: Bool = false
    private var pressDownTime: Date?
    private var sessionStartTime: Date?
    private var lockStartTime: Date?
    private var pendingDoubleTapDeadline: Date?
    private var isLockedSession: Bool = false
    private var ignoreReleaseUntilNextPress: Bool = false
    private var pendingTapWorkItem: DispatchWorkItem?
    private var pendingTapTimerId: UUID?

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
            if Thread.isMainThread {
                MainActor.assumeIsolated {
                    self?.handleFlagsChanged(event)
                }
            } else {
                Task { @MainActor [weak self] in
                    self?.handleFlagsChanged(event)
                }
            }
            return event
        }

        globalKeyMonitor = NSEvent.addGlobalMonitorForEvents(matching: [.keyDown, .keyUp]) { [weak self] event in
            Task { @MainActor [weak self] in
                self?.handleKeyEvent(event)
            }
        }

        localKeyMonitor = NSEvent.addLocalMonitorForEvents(matching: [.keyDown, .keyUp]) { [weak self] event in
            if Thread.isMainThread {
                MainActor.assumeIsolated {
                    self?.handleKeyEvent(event)
                }
            } else {
                Task { @MainActor [weak self] in
                    self?.handleKeyEvent(event)
                }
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
        // Escape (keyCode 53) cancels ONLY when an active recording, pending tap, or listening pill exists.
        if keyCode == 53 {
            let active = (isSessionActive?() ?? (isCurrentlyRecording?() ?? false)) || (pendingDoubleTapDeadline != nil)
            resetAllTracking()
            if active {
                onCancelRecording?()
            }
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

    public func processFlagsChangedForTesting(keyCode: UInt16, modifierFlags: NSEvent.ModifierFlags, now: Date = Date()) {
        let flags = modifierFlags.intersection(.deviceIndependentFlagsMask)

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
    }

    private func emitSilentCancel() {
        if let onCancelSilently {
            onCancelSilently()
        } else {
            onCancelRecording?()
        }
    }
}
