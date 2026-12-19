import Foundation
import AppKit
import Testing
import SvaramCore

@Suite("Accessibility, Hotkey State Machine & Pasteboard")
struct AccessibilityAndHotkeyTests {
    @Test("GlobalHotkeyService hold-to-talk, double-tap lock, single-tap non-lock cancel, Esc guard & chord cancellation")
    @MainActor
    func globalHotkeyStateMachine() async throws {
        let hotkey = GlobalHotkeyService(installMonitors: false)
        var recording = false
        var locked = false
        var sessionActive = false
        var starts = 0
        var promotes = 0
        var stops = 0
        var loudCancels = 0
        var silentCancels = 0
        let t0 = Date()

        hotkey.isCurrentlyRecording = { recording }
        hotkey.isCurrentlyLocked = { locked }
        hotkey.isSessionActive = { sessionActive }
        hotkey.onStartPushToTalk = {
            recording = true
            locked = false
            sessionActive = true
            starts += 1
        }
        hotkey.onPromoteToLockedMode = {
            locked = true
            promotes += 1
        }
        hotkey.onStopRecording = {
            recording = false
            locked = false
            sessionActive = false
            stops += 1
        }
        hotkey.onCancelRecording = {
            recording = false
            locked = false
            sessionActive = false
            loudCancels += 1
        }
        hotkey.onCancelSilently = {
            recording = false
            locked = false
            sessionActive = false
            silentCancels += 1
        }

        // Esc when idle must not cancel (BUG-02)
        hotkey.processKeyDown(keyCode: 53, now: t0)
        #expect(loudCancels == 0 && silentCancels == 0)

        // Left Option (58) ignored while Right Option (61) selected
        hotkey.selectedHotkey = .rightOption
        hotkey.processFlagsChangedForTesting(keyCode: 58, modifierFlags: [.option], now: t0)
        #expect(starts == 0)

        // 1. Hold-to-Talk: press Right Option >= 0.25s and release -> starts PTT, stops on release without locking.
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: t0)
        #expect(starts == 1 && recording && !locked)
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [], now: t0.addingTimeInterval(0.30))
        #expect(stops == 1 && !recording && !locked && promotes == 0)

        // 2. Single quick tap (< 0.25s) with NO second tap within 0.35s -> never locks, cancels silently.
        let tSingle = t0.addingTimeInterval(1.0)
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: tSingle)
        #expect(starts == 2 && recording && !locked)
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [], now: tSingle.addingTimeInterval(0.08))
        #expect(recording && !locked && stops == 1)
        #expect(!hotkey.expirePendingTapIfNeeded(now: tSingle.addingTimeInterval(0.40)))
        #expect(hotkey.expirePendingTapIfNeeded(now: tSingle.addingTimeInterval(0.44)))
        #expect(silentCancels == 1 && loudCancels == 0 && !recording && !locked)

        // 3. Double-tap within 0.35s locks hands-free; unclicking keeps recording; flutter < 0.25s ignored; third press stops.
        let tDouble = t0.addingTimeInterval(2.0)
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: tDouble)
        #expect(starts == 3 && recording && !locked)
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [], now: tDouble.addingTimeInterval(0.08))
        #expect(recording && !locked)

        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: tDouble.addingTimeInterval(0.20))
        #expect(promotes == 1 && locked && recording && stops == 1)
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [], now: tDouble.addingTimeInterval(0.26))
        #expect(recording && locked && stops == 1)

        // Flutter press 0.12s after lock (< 0.25s) ignored.
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: tDouble.addingTimeInterval(0.32))
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [], now: tDouble.addingTimeInterval(0.36))
        #expect(recording && locked && stops == 1)

        // Third click at 0.80s (>= 0.25s after lock) stops recording cleanly; release does not re-start.
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: tDouble.addingTimeInterval(0.80))
        #expect(stops == 2 && !recording && !locked)
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [], now: tDouble.addingTimeInterval(0.86))
        #expect(starts == 3 && stops == 2 && !recording)

        // 4. Async timer automatically cancels an isolated single tap after doubleTapTimeoutDelay without locking.
        hotkey.doubleTapTimeoutDelay = 0.05
        let tAsync = Date()
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: tAsync)
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [], now: tAsync.addingTimeInterval(0.02))
        await waitUntil(timeout: 15.0) { silentCancels == 2 }
        #expect(!recording && !locked && loudCancels == 0)
        hotkey.doubleTapTimeoutDelay = GlobalHotkeyService.doubleTapWindow

        // 5. Esc while processing (sessionActive == true) triggers loud cancel.
        sessionActive = true
        hotkey.processKeyDown(keyCode: 53, now: tDouble.addingTimeInterval(2.0))
        #expect(loudCancels == 1 && !sessionActive)

        // 6. Option+key combo < 0.8s silently cancels when recording, ignored when idle.
        hotkey.selectedHotkey = .leftOption
        let t1 = tDouble.addingTimeInterval(3.0)
        hotkey.processFlagsChangedForTesting(keyCode: 58, modifierFlags: [.option], now: t1)
        #expect(starts == 5)
        hotkey.processKeyDown(keyCode: 12, now: t1.addingTimeInterval(0.2))
        #expect(silentCancels == 3 && !recording)
        hotkey.processFlagsChangedForTesting(keyCode: 58, modifierFlags: [], now: t1.addingTimeInterval(0.25))

        recording = false
        sessionActive = false
        hotkey.processKeyDown(keyCode: 51, now: t1.addingTimeInterval(1.1))
        #expect(silentCancels == 3 && loudCancels == 1)

        // 7. Fn/Globe isolation (keyCode 63): hold stops on release; Right Option ignored while Fn selected.
        hotkey.selectedHotkey = .fnGlobe
        let t2 = t1.addingTimeInterval(2.0)
        let startsBeforeFn = starts
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: t2)
        #expect(starts == startsBeforeFn)
        hotkey.processFlagsChangedForTesting(keyCode: 63, modifierFlags: [.function], now: t2.addingTimeInterval(0.5))
        #expect(starts == startsBeforeFn + 1)
        hotkey.processFlagsChangedForTesting(keyCode: 63, modifierFlags: [], now: t2.addingTimeInterval(0.85))
        #expect(stops == 3 && !recording)
    }

    @Test("Option+Cmd and Option+Ctrl chord cancellation respects push-to-talk and double-tap lock")
    @MainActor
    func optionChordCancellationAndHandsFreeShortcuts() {
        let hotkey = GlobalHotkeyService(installMonitors: false)
        var recActive = false
        var locked = false
        var hkCancels = 0
        hotkey.isCurrentlyRecording = { recActive }
        hotkey.isCurrentlyLocked = { locked }
        hotkey.isSessionActive = { recActive }
        hotkey.onStartPushToTalk = { recActive = true; locked = false }
        hotkey.onPromoteToLockedMode = { locked = true }
        hotkey.onStopRecording = { recActive = false; locked = false }
        hotkey.onCancelSilently = {
            recActive = false
            locked = false
            hkCancels += 1
        }
        hotkey.onCancelRecording = {
            recActive = false
            locked = false
            hkCancels += 1
        }

        hotkey.selectedHotkey = .rightOption
        let base = Date()
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: base)
        #expect(recActive)
        hotkey.processFlagsChangedForTesting(keyCode: 55, modifierFlags: [.option, .command], now: base.addingTimeInterval(0.08))
        #expect(hkCancels == 1 && !recActive)
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.command], now: base.addingTimeInterval(0.12))
        hotkey.processFlagsChangedForTesting(keyCode: 55, modifierFlags: [], now: base.addingTimeInterval(0.14))

        // After releasing Right Option in pending double-tap window, pressing Cmd alone must not cancel.
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: base.addingTimeInterval(0.5))
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [], now: base.addingTimeInterval(0.55))
        #expect(recActive && !locked)
        hotkey.processFlagsChangedForTesting(keyCode: 55, modifierFlags: [.command], now: base.addingTimeInterval(0.70))
        #expect(hkCancels == 1 && recActive)
        #expect(hotkey.expirePendingTapIfNeeded(now: base.addingTimeInterval(0.95)))
        #expect(hkCancels == 2 && !recActive)

        hotkey.selectedHotkey = .leftOption
        hotkey.processFlagsChangedForTesting(keyCode: 58, modifierFlags: [.option], now: base.addingTimeInterval(1.5))
        #expect(recActive)
        hotkey.processFlagsChangedForTesting(keyCode: 62, modifierFlags: [.option, .control], now: base.addingTimeInterval(1.55))
        #expect(hkCancels == 3 && !recActive)
    }

    @Test("AX sanitization, balanced UTF-16 cursor window & browser sub-surface routing")
    func axSanitizationAndBrowserRouting() {
        #expect(AccessibilityBridge.isSecureSubrole("AXSecureTextField", role: "AXTextField"))
        #expect(AccessibilityBridge.isSecureSubrole(nil, role: "AXSecureTextField"))
        #expect(!AccessibilityBridge.isSecureSubrole("AXSearchField", role: "AXTextField"))

        #expect(AccessibilityBridge.sanitizeWindowTitle("  Main\n\t  Window  ") == "Main Window")
        let sanitizedLongTitle = AccessibilityBridge.sanitizeWindowTitle(String(repeating: "x", count: 220))
        #expect(sanitizedLongTitle.hasSuffix("...") && sanitizedLongTitle.count <= 183)

        #expect(
            AccessibilityBridge.sanitizeDocumentName("file:///Users/dev/Projects/svaram/Services/SmartPromptBuilder.swift")
            == "Services/SmartPromptBuilder.swift"
        )
        let sanitizedHTTPSDoc = AccessibilityBridge.sanitizeDocumentName("https://github.com/org/repo/pull/42?token=secret123#diff-1")
        #expect(sanitizedHTTPSDoc == "pull/42" && !sanitizedHTTPSDoc.contains("secret123"))

        let cappedSel = AccessibilityBridge.capSelectedText(String(repeating: "a", count: 1400), maxChars: 1200)
        #expect(cappedSel.hasSuffix("...[truncated]"))

        let emojiBoundaryPrefix = String(repeating: "a", count: 199) + "👩‍🔬" + String(repeating: "c", count: 495)
        let balancedSource = emojiBoundaryPrefix + "CURSOR_ANCHOR" + "🚀" + String(repeating: "b", count: 700)
        let anchorUTF16Loc = (emojiBoundaryPrefix as NSString).length
        let balancedSnippet = AccessibilityBridge.extractBalancedSurroundingText(
            balancedSource,
            selectedLocationUTF16: anchorUTF16Loc,
            selectedLengthUTF16: 6
        )
        #expect(balancedSnippet.hasPrefix("... ") && balancedSnippet.hasSuffix(" ..."))
        #expect(balancedSnippet.contains("CURSOR_ANCHOR🚀"))
        #expect(!String(decoding: Array(balancedSnippet.utf16), as: UTF16.self).contains("\u{FFFD}"))

        let tailFallback = AccessibilityBridge.extractBalancedSurroundingText(balancedSource, selectedLocationUTF16: nil)
        #expect(tailFallback.hasPrefix("... ") && tailFallback.hasSuffix(String(repeating: "b", count: 100)))

        #expect(ActiveAppContext.categorize(bundleId: "com.mitchellh.ghostty", appName: "Ghostty") == "Code / IDE")
        #expect(ActiveAppContext.categorize(bundleId: "dev.zed.Zed", appName: "Zed") == "Code / IDE")
        #expect(ActiveAppContext.categorize(bundleId: "com.readdle.smartemail-Mac", appName: "Spark") == "Email")
        #expect(ActiveAppContext.categorize(bundleId: "org.whispersystems.signal-desktop", appName: "Signal") == "Messaging / Chat")
        #expect(ActiveAppContext.categorize(bundleId: "com.example.signalflow", appName: "SignalFlowApp") == "General")
        #expect(ActiveAppContext.categorize(bundleId: "com.lukilabs.lukiapp", appName: "Craft") == "Notes / Docs")
        #expect(ActiveAppContext.categorize(bundleId: "com.mojang.minecraft", appName: "Minecraft") == "General")

        let chromeGmail = ActiveAppContext(appName: "Google Chrome", bundleId: "com.google.Chrome", category: "General", windowTitle: "Inbox (3) - Gmail", documentName: "", selectedText: "Hi Priya", surroundingText: "Thread")
        #expect(chromeGmail.isBrowserApp)
        #expect(chromeGmail.effectiveCategory == "Email")
        #expect(chromeGmail.inferredSurface == "Google Chrome [Browser Tab: Inbox (3) - Gmail] (Email)")

        #expect(ActiveAppContext(appName: "Google Chrome", bundleId: "com.google.Chrome", category: "General", windowTitle: "Fix retry guard · Pull Request #42 · acme/repo").effectiveCategory == "Code / IDE")
        #expect(ActiveAppContext(appName: "Safari", bundleId: "com.apple.Safari", category: "General", windowTitle: "Claude - Architecture Session").effectiveCategory == "AI Assistant")
        #expect(ActiveAppContext(appName: "Google Chrome", bundleId: "com.google.Chrome", category: "General", windowTitle: "#releases | Acme Slack").effectiveCategory == "Messaging / Chat")
        #expect(ActiveAppContext(appName: "Arc", bundleId: "company.thebrowser.Browser", category: "General", windowTitle: "Q4 Eng Spec - Notion").effectiveCategory == "Notes / Docs")
        #expect(ActiveAppContext(appName: "Google Chrome", bundleId: "com.google.Chrome", category: "General", windowTitle: "New Tab").effectiveCategory == "General")

        let obsidianCtx = ActiveAppContext(appName: "Obsidian", bundleId: "md.obsidian", category: "Notes / Docs", windowTitle: "Architecture Notes - Obsidian")
        #expect(!obsidianCtx.isBrowserApp)
        let diaCtx = ActiveAppContext(appName: "Dia", bundleId: "company.thebrowser.dia", category: "General", windowTitle: "New Tab")
        #expect(diaCtx.isBrowserApp)

        let googleDocsCtx = ActiveAppContext(
            appName: "Safari",
            bundleId: "com.apple.Safari",
            category: "General",
            windowTitle: "Q4 Architecture - Google Docs",
            documentName: "https://docs.google.com/document/d/123"
        )
        #expect(googleDocsCtx.effectiveCategory == "Notes / Docs")

        let stripped = chromeGmail.withoutCursorContext()
        #expect(stripped.appName == "Google Chrome" && stripped.bundleId == "com.google.Chrome")
        #expect(stripped.windowTitle.isEmpty && stripped.selectedText.isEmpty && stripped.surroundingText.isEmpty)
    }

    @Test("Multi-type PasteboardItemSnapshot preserves custom types and strings on isolated pasteboard (TCK-905)")
    @MainActor
    func pasteboardSnapshotRoundtrip() {
        let isolatedPB = NSPasteboard(name: NSPasteboard.Name("com.deepakganapathi.svaram.test.\(UUID().uuidString)"))
        defer { isolatedPB.releaseGlobally() }

        let pbItem = NSPasteboardItem()
        let customData = Data([0xDE, 0xAD, 0xBE, 0xEF])
        let customType = NSPasteboard.PasteboardType("com.svaram.test.custom")
        pbItem.setString("rich text backup", forType: .string)
        pbItem.setData(customData, forType: customType)
        isolatedPB.clearContents()
        isolatedPB.writeObjects([pbItem])

        let snapshot = AccessibilityBridge.capturePasteboardSnapshot(from: isolatedPB)
        isolatedPB.clearContents()
        isolatedPB.setString("temporary dictated paste", forType: .string)
        AccessibilityBridge.restorePasteboardSnapshot(snapshot, to: isolatedPB)

        #expect(isolatedPB.string(forType: .string) == "rich text backup")
        #expect(isolatedPB.data(forType: customType) == customData)
    }

    @Test("Switching active hotkey option preserves hold-to-speak and double-tap lock across all options")
    @MainActor
    func switchingHotkeyOptionWorksAcrossAllCases() {
        let hotkey = GlobalHotkeyService()
        var recActive = false
        var locked = false
        var starts = 0
        var stops = 0
        var promotes = 0

        hotkey.isCurrentlyRecording = { recActive }
        hotkey.isSessionActive = { recActive }
        hotkey.isCurrentlyLocked = { locked }
        hotkey.onStartPushToTalk = {
            starts += 1
            recActive = true
            locked = false
        }
        hotkey.onPromoteToLockedMode = {
            promotes += 1
            locked = true
        }
        hotkey.onStopRecording = {
            stops += 1
            recActive = false
            locked = false
        }
        hotkey.onCancelRecording = {
            recActive = false
            locked = false
        }
        hotkey.onCancelSilently = {
            recActive = false
            locked = false
        }

        let configs: [(HotkeyOption, UInt16, NSEvent.ModifierFlags)] = [
            (.rightOption, 61, [.option]),
            (.leftOption, 58, [.option]),
            (.fnGlobe, 63, [.function]),
        ]

        var offset: TimeInterval = 0
        let base = Date()
        for (option, keyCode, flags) in configs {
            hotkey.selectedHotkey = option

            // 1. Long hold (PTT): press, hold > 0.25s, release -> stop.
            hotkey.processFlagsChangedForTesting(keyCode: keyCode, modifierFlags: flags, now: base.addingTimeInterval(offset))
            #expect(recActive && !locked)
            hotkey.processFlagsChangedForTesting(keyCode: keyCode, modifierFlags: [], now: base.addingTimeInterval(offset + 0.45))
            #expect(!recActive && !locked)

            // 2. Double-tap to lock, then single tap to stop.
            let tLock = base.addingTimeInterval(offset + 1.0)
            hotkey.processFlagsChangedForTesting(keyCode: keyCode, modifierFlags: flags, now: tLock)
            hotkey.processFlagsChangedForTesting(keyCode: keyCode, modifierFlags: [], now: tLock.addingTimeInterval(0.06))
            hotkey.processFlagsChangedForTesting(keyCode: keyCode, modifierFlags: flags, now: tLock.addingTimeInterval(0.18))
            hotkey.processFlagsChangedForTesting(keyCode: keyCode, modifierFlags: [], now: tLock.addingTimeInterval(0.24))
            #expect(recActive && locked)

            hotkey.processFlagsChangedForTesting(keyCode: keyCode, modifierFlags: flags, now: tLock.addingTimeInterval(0.75))
            hotkey.processFlagsChangedForTesting(keyCode: keyCode, modifierFlags: [], now: tLock.addingTimeInterval(0.81))
            #expect(!recActive && !locked)

            offset += 3.0
        }

        #expect(starts == 6)
        #expect(promotes == 3)
        #expect(stops == 6)
    }
}
