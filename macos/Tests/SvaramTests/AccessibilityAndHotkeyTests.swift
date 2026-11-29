import Foundation
import AppKit
import Testing
import SvaramCore

@Suite("Accessibility, Hotkey State Machine & Pasteboard")
struct AccessibilityAndHotkeyTests {
    @Test("GlobalHotkeyService isolation, flutter guard, Esc guard (BUG-02) & Option+Cmd chord cancellation")
    @MainActor
    func globalHotkeyStateMachine() {
        let hotkey = GlobalHotkeyService(installMonitors: false)
        var recording = false
        var sessionActive = false
        var starts = 0
        var stops = 0
        var cancels = 0
        let t0 = Date()

        hotkey.isCurrentlyRecording = { recording }
        hotkey.isSessionActive = { sessionActive }
        hotkey.onStartPushToTalk = {
            recording = true
            sessionActive = true
            starts += 1
        }
        hotkey.onStopRecording = {
            recording = false
            sessionActive = false
            stops += 1
        }
        hotkey.onCancelRecording = {
            recording = false
            sessionActive = false
            cancels += 1
        }

        // Esc when idle must not cancel (BUG-02)
        hotkey.processKeyDown(keyCode: 53, now: t0)
        #expect(cancels == 0)

        // Left Option (58) ignored while Right Option (61) selected
        hotkey.selectedHotkey = .rightOption
        hotkey.processFlagsChangedForTesting(keyCode: 58, modifierFlags: [.option], now: t0)
        #expect(starts == 0)

        // Tap Right Option -> starts hands-free recording; release keeps listening; flutter < 0.25s ignored; second tap stops
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: t0)
        #expect(starts == 1 && recording)

        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [], now: t0.addingTimeInterval(0.08))
        #expect(recording && stops == 0)

        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: t0.addingTimeInterval(0.12))
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [], now: t0.addingTimeInterval(0.16))
        #expect(recording && stops == 0)

        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: t0.addingTimeInterval(0.60))
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [], now: t0.addingTimeInterval(0.65))
        #expect(stops == 1 && !recording)

        // Esc while processing (sessionActive == true) cancels session
        sessionActive = true
        hotkey.processKeyDown(keyCode: 53, now: t0.addingTimeInterval(1.0))
        #expect(cancels == 1)

        // Option+key combo < 0.8s cancels when recording, ignored when idle
        hotkey.selectedHotkey = .leftOption
        let t1 = t0.addingTimeInterval(2.0)
        hotkey.processFlagsChangedForTesting(keyCode: 58, modifierFlags: [.option], now: t1)
        #expect(starts == 2)
        hotkey.processKeyDown(keyCode: 12, now: t1.addingTimeInterval(0.2))
        #expect(cancels == 2)
        hotkey.processFlagsChangedForTesting(keyCode: 58, modifierFlags: [], now: t1.addingTimeInterval(0.25))

        recording = false
        sessionActive = false
        hotkey.processKeyDown(keyCode: 51, now: t1.addingTimeInterval(1.1))
        #expect(cancels == 2)

        // Fn/Globe isolation (keyCode 63)
        hotkey.selectedHotkey = .fnGlobe
        let t2 = t1.addingTimeInterval(2.0)
        let startsBeforeFn = starts
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: t2)
        #expect(starts == startsBeforeFn)
        hotkey.processFlagsChangedForTesting(keyCode: 63, modifierFlags: [.function], now: t2.addingTimeInterval(0.5))
        #expect(starts == startsBeforeFn + 1)
        hotkey.processFlagsChangedForTesting(keyCode: 63, modifierFlags: [], now: t2.addingTimeInterval(0.6))
        hotkey.processFlagsChangedForTesting(keyCode: 63, modifierFlags: [.function], now: t2.addingTimeInterval(1.0))
        hotkey.processFlagsChangedForTesting(keyCode: 63, modifierFlags: [], now: t2.addingTimeInterval(1.05))
        #expect(stops == 2)
    }

    @Test("Option+Cmd and Option+Ctrl chord cancellation respects hands-free shortcuts")
    @MainActor
    func optionChordCancellationAndHandsFreeShortcuts() {
        let hotkey = GlobalHotkeyService(installMonitors: false)
        var recActive = false
        var hkCancels = 0
        hotkey.isCurrentlyRecording = { recActive }
        hotkey.isSessionActive = { recActive }
        hotkey.onStartPushToTalk = { recActive = true }
        hotkey.onStopRecording = { recActive = false }
        hotkey.onCancelRecording = {
            recActive = false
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

        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [.option], now: base.addingTimeInterval(0.5))
        hotkey.processFlagsChangedForTesting(keyCode: 61, modifierFlags: [], now: base.addingTimeInterval(0.55))
        #expect(recActive)
        hotkey.processFlagsChangedForTesting(keyCode: 55, modifierFlags: [.command], now: base.addingTimeInterval(0.70))
        #expect(hkCancels == 1 && recActive)

        hotkey.onStopRecording?()
        hotkey.selectedHotkey = .leftOption
        hotkey.processFlagsChangedForTesting(keyCode: 58, modifierFlags: [.option], now: base.addingTimeInterval(1.5))
        #expect(recActive)
        hotkey.processFlagsChangedForTesting(keyCode: 62, modifierFlags: [.option, .control], now: base.addingTimeInterval(1.55))
        #expect(hkCancels == 2 && !recActive)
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
}
