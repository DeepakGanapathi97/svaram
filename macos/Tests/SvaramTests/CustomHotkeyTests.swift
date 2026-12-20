import Foundation
import AppKit
import Testing
import SvaramCore

@Suite("Custom Shortcut Binding, Validation & State Machine")
struct CustomHotkeyTests {
    @Test("CustomHotkeyBinding canonicalizes ordering, badges, and JSON round-trip")
    func canonicalizationAndCodable() throws {
        let combo = try #require(CustomHotkeyBinding(keyCodes: [HotkeyKeyCatalog.space, HotkeyKeyCatalog.leftControl, HotkeyKeyCatalog.space]))
        #expect(combo.keyCodes == [HotkeyKeyCatalog.leftControl, HotkeyKeyCatalog.space])
        #expect(combo.displayName == "Control + Space")
        #expect(combo.pillBadge == "⌃ Left Space")
        #expect(combo.keyCapLabels == ["⌃ Control", "Space"])
        #expect(combo.containsNonModifierKey)

        let f13 = try #require(CustomHotkeyBinding(keyCodes: [HotkeyKeyCatalog.f13]))
        #expect(f13.displayName == "F13")
        #expect(f13.pillBadge == "F13")
        #expect(f13.keyCapLabels == ["F13"])

        let encoded = try JSONEncoder().encode(combo)
        let decoded = try JSONDecoder().decode(CustomHotkeyBinding.self, from: encoded)
        #expect(decoded == combo)
    }

    @Test("CustomHotkeyValidator enforces safe standalone keys, modifiers, length, and macOS reserved shortcuts")
    func validatorRules() {
        for safeKey in [HotkeyKeyCatalog.capsLock, HotkeyKeyCatalog.helpInsert, HotkeyKeyCatalog.f13, HotkeyKeyCatalog.f19, HotkeyKeyCatalog.rightShift, HotkeyKeyCatalog.rightControl] {
            #expect(CustomHotkeyValidator.validate([safeKey]).isValid)
        }

        for unsafeKey in [HotkeyKeyCatalog.keyA, HotkeyKeyCatalog.key1, HotkeyKeyCatalog.space, HotkeyKeyCatalog.returnKey, HotkeyKeyCatalog.escape, HotkeyKeyCatalog.f5] {
            #expect(!CustomHotkeyValidator.validate([unsafeKey]).isValid)
        }

        #expect(CustomHotkeyValidator.validate([HotkeyKeyCatalog.leftControl, HotkeyKeyCatalog.space]).isValid)
        #expect(CustomHotkeyValidator.validate([HotkeyKeyCatalog.leftOption, HotkeyKeyCatalog.space]).isValid)

        // Preset matches snap cleanly
        #expect(CustomHotkeyValidator.validate([HotkeyKeyCatalog.rightOption]).matchingPreset == .rightOption)
        #expect(CustomHotkeyValidator.validate([HotkeyKeyCatalog.leftOption]).matchingPreset == .leftOption)
        #expect(CustomHotkeyValidator.validate([HotkeyKeyCatalog.fnGlobe]).matchingPreset == .fnGlobe)

        // Left + right same side rejected
        #expect(!CustomHotkeyValidator.validate([HotkeyKeyCatalog.leftOption, HotkeyKeyCatalog.rightOption]).isValid)
        #expect(!CustomHotkeyValidator.validate([HotkeyKeyCatalog.leftCommand, HotkeyKeyCatalog.rightCommand]).isValid)

        // > 3 keys rejected
        #expect(!CustomHotkeyValidator.validate([HotkeyKeyCatalog.leftControl, HotkeyKeyCatalog.leftOption, HotkeyKeyCatalog.leftShift, HotkeyKeyCatalog.space]).isValid)

        // macOS reserved shortcuts rejected
        #expect(!CustomHotkeyValidator.validate([HotkeyKeyCatalog.leftCommand, HotkeyKeyCatalog.keyC]).isValid)
        #expect(!CustomHotkeyValidator.validate([HotkeyKeyCatalog.leftCommand, HotkeyKeyCatalog.keyV]).isValid)
        #expect(!CustomHotkeyValidator.validate([HotkeyKeyCatalog.leftCommand, HotkeyKeyCatalog.tab]).isValid)
        #expect(!CustomHotkeyValidator.validate([HotkeyKeyCatalog.leftCommand, HotkeyKeyCatalog.space]).isValid)
    }

    @Test("GlobalHotkeyService handles standalone F13 hold/double-tap and Control+Space chords")
    @MainActor
    func customTriggerTransitions() throws {
        let service = GlobalHotkeyService(installMonitors: false)
        var recording = false
        var locked = false
        var starts = 0
        var promotes = 0
        var stops = 0
        var cancels = 0

        service.isCurrentlyRecording = { recording }
        service.isCurrentlyLocked = { locked }
        service.isSessionActive = { recording }
        service.onStartPushToTalk = { recording = true; locked = false; starts += 1 }
        service.onPromoteToLockedMode = { locked = true; promotes += 1 }
        service.onStopRecording = { recording = false; locked = false; stops += 1 }
        service.onCancelSilently = { recording = false; locked = false; cancels += 1 }
        service.onCancelRecording = { recording = false; locked = false; cancels += 1 }

        service.customHotkey = try #require(CustomHotkeyBinding(keyCodes: [HotkeyKeyCatalog.f13]))
        let t0 = Date()
        service.processKeyDown(keyCode: HotkeyKeyCatalog.f13, now: t0)
        #expect(starts == 1 && recording)
        service.processKeyUp(keyCode: HotkeyKeyCatalog.f13, now: t0.addingTimeInterval(0.32))
        #expect(stops == 1 && !recording)

        // Double-tap F13 locks hands-free
        let t1 = t0.addingTimeInterval(1.0)
        service.processKeyDown(keyCode: HotkeyKeyCatalog.f13, now: t1)
        service.processKeyUp(keyCode: HotkeyKeyCatalog.f13, now: t1.addingTimeInterval(0.06))
        service.processKeyDown(keyCode: HotkeyKeyCatalog.f13, now: t1.addingTimeInterval(0.18))
        #expect(promotes == 1 && locked)
        service.processKeyUp(keyCode: HotkeyKeyCatalog.f13, now: t1.addingTimeInterval(0.24))
        #expect(locked && recording)
        service.processKeyDown(keyCode: HotkeyKeyCatalog.f13, now: t1.addingTimeInterval(0.80))
        service.processKeyUp(keyCode: HotkeyKeyCatalog.f13, now: t1.addingTimeInterval(0.86))
        #expect(stops == 2 && !recording && !locked)

        // Chord: Control + Space
        service.customHotkey = try #require(CustomHotkeyBinding(keyCodes: [HotkeyKeyCatalog.leftControl, HotkeyKeyCatalog.space]))
        let t2 = t0.addingTimeInterval(3.0)
        service.processFlagsChangedForTesting(keyCode: HotkeyKeyCatalog.leftControl, modifierFlags: [.control], now: t2)
        #expect(starts == 2)
        service.processKeyDown(keyCode: HotkeyKeyCatalog.space, modifierFlags: [.control], now: t2.addingTimeInterval(0.02))
        #expect(starts == 3 && recording)
        service.processKeyUp(keyCode: HotkeyKeyCatalog.space, modifierFlags: [.control], now: t2.addingTimeInterval(0.35))
        #expect(stops == 3 && !recording)
        service.processFlagsChangedForTesting(keyCode: HotkeyKeyCatalog.leftControl, modifierFlags: [], now: t2.addingTimeInterval(0.38))
        #expect(cancels == 0)
    }

    @Test("AppState records, persists, snaps presets, and clears custom shortcuts")
    @MainActor
    func appStateCustomHotkeyPersistence() throws {
        let suiteName = "com.deepakganapathi.svaram.customhotkeytests.\(UUID().uuidString)"
        let defaults = try #require(UserDefaults(suiteName: suiteName))
        defer { defaults.removePersistentDomain(forName: suiteName) }
        let storageDir = FileManager.default.temporaryDirectory.appendingPathComponent("svaram_hk_test_\(UUID().uuidString)", isDirectory: true)
        defer { try? FileManager.default.removeItem(at: storageDir) }

        let state = AppState(
            defaults: defaults,
            storageDirectory: storageDir,
            enableSystemMonitors: false,
            useKeychain: false
        )

        #expect(!state.isUsingCustomHotkey)
        #expect(state.activeHotkeyDisplayName == HotkeyOption.rightOption.displayName)

        state.beginShortcutRecording()
        #expect(state.isRecordingShortcut)
        state.hotkeyService.processKeyDown(keyCode: HotkeyKeyCatalog.keyA)
        #expect(state.shortcutRecordingLiveKeys == ["A"])
        state.hotkeyService.processKeyUp(keyCode: HotkeyKeyCatalog.keyA)
        #expect(!state.isRecordingShortcut)
        #expect(state.shortcutRecordingError != nil)
        #expect(!state.isUsingCustomHotkey)

        state.beginShortcutRecording()
        state.hotkeyService.processKeyDown(keyCode: HotkeyKeyCatalog.f13)
        state.hotkeyService.processKeyUp(keyCode: HotkeyKeyCatalog.f13)
        #expect(state.isUsingCustomHotkey)
        #expect(state.activeHotkeyDisplayName == "F13")
        #expect(state.shortcutRecordingError == nil)

        let reloaded = AppState(
            defaults: defaults,
            storageDirectory: storageDir,
            enableSystemMonitors: false,
            useKeychain: false
        )
        #expect(reloaded.isUsingCustomHotkey)
        #expect(reloaded.activeHotkeyDisplayName == "F13")

        reloaded.selectPresetHotkey(.fnGlobe)
        #expect(!reloaded.isUsingCustomHotkey)
        #expect(reloaded.selectedHotkey == .fnGlobe)
    }
}
