import Foundation
import Testing
import SvaramCore

@Suite("UI Contracts, Floating Pill & Resource Bundle")
struct UIContractTests {
    @Test("Floating pill listening element order, dimensions & close icon prominence (TCK-912/913)")
    @MainActor
    func floatingPillLayoutContracts() {
        #expect(StatusPillView.listeningSlotOrder == [.cancelLeft, .audioIndicatorCenter, .doneRight])
        #expect(StatusPillWindowController.panelSize == CGSize(width: 360, height: 58))
        #expect(StatusPillWindowController.bottomOffset == CGFloat(34))
        #expect(StatusPillView.closeIconSize == CGFloat(10))
    }

    @Test("HubTab semantic naming & Mode+Preset header deduplication (TCK-913)")
    @MainActor
    func hubTabAndModePresetDeduplication() async throws {
        #expect(HubTab.allCases == [.studio, .transcripts, .vocabulary, .preferences, .guide])
        for tab in HubTab.allCases {
            #expect(tab.topBarTitle == tab.rawValue)
            #expect(!tab.svaramIconName.isEmpty)
        }

        #expect(
            ModeStylePreset.combinedDisplayTitle(
                modeLabel: OutputMode.smartContextual.title,
                modeFullTitle: OutputMode.smartContextual.title,
                presetTitle: ModeStylePreset.presets(for: .smartContextual).first?.title
            ) == "Smart Contextual"
        )
        #expect(
            ModeStylePreset.combinedDisplayTitle(
                modeLabel: OutputMode.smartContextual.shortLabel,
                modeFullTitle: OutputMode.smartContextual.title,
                presetTitle: ModeStylePreset.presets(for: .smartContextual).first?.title
            ) == "Smart Contextual"
        )
        #expect(
            ModeStylePreset.combinedDisplayTitle(
                modeLabel: OutputMode.structuredPrompt.shortLabel,
                modeFullTitle: OutputMode.structuredPrompt.title,
                presetTitle: PromptStructurePreset.standardSpec.title
            ) == "Prompt · Adaptive Spec"
        )
        #expect(
            ModeStylePreset.combinedDisplayTitle(
                modeLabel: OutputMode.direct.title,
                modeFullTitle: OutputMode.direct.title,
                presetTitle: ModeStylePreset.presets(for: .direct).first?.title
            ) == "Direct Transcript"
        )

        try await withIsolatedAppState { state, _, _ in
            #expect(state.combinedModePresetTitle(for: .smartContextual) == "Smart Contextual")
            #expect(state.combinedModePresetTitle(for: .smartContextual, concise: true) == "Smart Contextual")
            #expect(state.combinedModePresetTitle(for: .structuredPrompt) == "Structured Prompt · Adaptive Spec")
        }
    }

    @Test("Pill status labels render without emoji, exclamation marks, or trailing ellipses (Design Phase 1)")
    @MainActor
    func pillStatusLabelSanitizer() {
        #expect(StatusPillView.displayLabel("Slack • Chat Message") == "Slack • Chat Message")
        #expect(StatusPillView.displayLabel("⚡ Direct • Pasted!") == "Direct • Pasted")
        #expect(StatusPillView.displayLabel("✉️ Mail • Executive Email") == "Mail • Executive Email")
        #expect(StatusPillView.displayLabel("🚀 Shipping...") == "Shipping")
        #expect(StatusPillView.displayLabel("  Polishing text… ") == "Polishing text")
        #expect(StatusPillView.displayLabel("₹10 top-up") == "₹10 top-up")
        #expect(StatusPillView.displayLabel("3 terms saved") == "3 terms saved")
    }

    @Test("Mode status copy is plain sentence case with no ampersands, exclamations, or emoji (Design Phase 1)")
    func modeStatusCopyHygiene() {
        for mode in OutputMode.allCases {
            for text in [mode.processingStatusText, mode.completedStatusText, mode.copiedStatusText] {
                #expect(!text.contains("&"), "\(mode): \(text)")
                #expect(!text.contains("!"), "\(mode): \(text)")
                #expect(!text.hasSuffix("..."), "\(mode): \(text)")
                #expect(!text.unicodeScalars.contains { $0.properties.isEmojiPresentation }, "\(mode): \(text)")
            }
        }
    }

    @Test("Shared button style exposes hover, press and focus states (Design Phase 1)")
    func sharedButtonStyleContract() {
        #expect(SvaramButtonStyle.pressedScale == 0.98)
        #expect(SvaramButtonStyle.focusRingWidth == 2)
        #expect(SvaramButtonStyle(.text).hoverTint == nil)
        #expect(SvaramButtonStyle().hoverTint != nil)
        #expect(SvaramButtonStyle(.circle, tone: .hud).hoverTint != nil)
        #expect(SvaramButtonStyle().shape == .rounded(SvaramTokens.compactRadius))
    }

    @Test("Consumer UI copy avoids implementation jargon, emoji, and exclamation marks (Design Phase 1)")
    func consumerCopyLint() throws {
        let sourcesRoot = URL(fileURLWithPath: #filePath)
            .deletingLastPathComponent()
            .deletingLastPathComponent()
            .deletingLastPathComponent()
            .appendingPathComponent("Sources/Svaram", isDirectory: true)
        let scanned = ["Frontend", "Backend/State", "Backend/AI/ResponseParser.swift"]
            .map { sourcesRoot.appendingPathComponent($0) }

        let banned = [
            "TCC", "Trust Status", "Verbatim Audio Pipeline", "Verbatim Pipeline", "Acoustic capture",
            "non-activating", "obsidian", "Click chevron", "Auto-sweep", "Single-pass", "Single-Pass",
            "Flash-Lite", "Pasted!", "& copied", "Finish & Paste", "Usage & Cost", "Shortcut & Integration",
            "Output Modes & Prompt", "Dictionaries & Vocabulary", "Words & Pace", "Show Today's Usage"
        ]
        let literal = try NSRegularExpression(pattern: #""((?:[^"\\\n]|\\.)*)""#)

        var files: [URL] = []
        for url in scanned {
            var isDir: ObjCBool = false
            guard FileManager.default.fileExists(atPath: url.path, isDirectory: &isDir) else { continue }
            if isDir.boolValue {
                let enumerator = FileManager.default.enumerator(at: url, includingPropertiesForKeys: nil)
                while let next = enumerator?.nextObject() as? URL {
                    if next.pathExtension == "swift" { files.append(next) }
                }
            } else {
                files.append(url)
            }
        }
        #expect(files.count > 20)

        var violations: [String] = []
        for file in files where !file.lastPathComponent.hasPrefix("SvaramIcons") && !file.lastPathComponent.hasPrefix("SvaramTokens") {
            let source = try String(contentsOf: file, encoding: .utf8)
            for (index, line) in source.components(separatedBy: "\n").enumerated() {
                let trimmed = line.trimmingCharacters(in: .whitespaces)
                if trimmed.hasPrefix("//") || trimmed.hasPrefix("///") || trimmed.contains("NSLog(") { continue }
                let range = NSRange(line.startIndex..., in: line)
                for match in literal.matches(in: line, range: range) {
                    guard let r = Range(match.range(at: 1), in: line) else { continue }
                    let text = String(line[r])
                    let location = "\(file.lastPathComponent):\(index + 1) \"\(text)\""
                    if let hit = banned.first(where: { text.contains($0) }) {
                        violations.append("\(location) contains \(hit)")
                    }
                    if text.count > 1 && text.hasSuffix("!") {
                        violations.append("\(location) ends with !")
                    }
                    if text.unicodeScalars.contains(where: { $0.properties.isEmojiPresentation }) {
                        violations.append("\(location) contains emoji")
                    }
                }
            }
        }
        #expect(violations.isEmpty, "\(violations.joined(separator: "\n"))")
    }

    @Test("Bundled design tokens and font resource bundle resolve cleanly")
    func resourceBundleResolution() throws {
        let fontURL = SvaramResources.bundle.url(forResource: "Inter-Variable", withExtension: "ttf", subdirectory: "Resources/Fonts")
            ?? SvaramResources.bundle.url(forResource: "Inter-Variable", withExtension: "ttf", subdirectory: "Fonts")
            ?? SvaramResources.bundle.url(forResource: "Inter-Variable", withExtension: "ttf")
        #expect(fontURL != nil)
        #expect(!SvaramIconName.allCases.isEmpty)

        // Regression check: standalone `.app` without Svaram_SvaramResources.bundle inside Resources/ must never crash on launch
        let tmpBundleRoot = FileManager.default.temporaryDirectory
            .appendingPathComponent("SvaramMockApp_\(UUID().uuidString).app", isDirectory: true)
        defer { try? FileManager.default.removeItem(at: tmpBundleRoot) }

        let mockContents = tmpBundleRoot.appendingPathComponent("Contents", isDirectory: true)
        let mockFonts = mockContents.appendingPathComponent("Resources/Fonts", isDirectory: true)
        try FileManager.default.createDirectory(at: mockFonts, withIntermediateDirectories: true)
        try FileManager.default.copyItem(at: try #require(fontURL), to: mockFonts.appendingPathComponent("Inter-Variable.ttf"))
        let plist = """
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0"><dict>
          <key>CFBundleIdentifier</key><string>com.deepakganapathi.svaram.mock</string>
          <key>CFBundleName</key><string>SvaramMock</string>
        </dict></plist>
        """
        try Data(plist.utf8).write(to: mockContents.appendingPathComponent("Info.plist"))

        let mockAppBundle = try #require(Bundle(url: tmpBundleRoot))
        let resolvedFallback = SvaramResources.resolveBundle(
            mainBundle: mockAppBundle,
            anchorBundle: mockAppBundle,
            environment: [:]
        )
        #expect(resolvedFallback == mockAppBundle)
        #expect(resolvedFallback.url(forResource: "Inter-Variable", withExtension: "ttf", subdirectory: "Fonts") != nil)
    }

    @Test("Frontend omits usage section, top-bar cost meter, and per-transcript cost labels")
    func usageSectionRemovedFromUI() throws {
        let frontendRoot = URL(fileURLWithPath: #filePath)
            .deletingLastPathComponent()
            .deletingLastPathComponent()
            .deletingLastPathComponent()
            .appendingPathComponent("Sources/Svaram/Frontend", isDirectory: true)
        let usageCard = frontendRoot.appendingPathComponent("Features/Preferences/UsageEstimatorCardView.swift")
        #expect(!FileManager.default.fileExists(atPath: usageCard.path))

        let forbiddenTokens = [
            "UsageEstimatorCardView",
            "Show today's usage",
            "Reset usage",
            "Today (",
            "All-Time (",
            "formattedCost(",
            "navigateToUsageSettings"
        ]
        let enumerator = FileManager.default.enumerator(at: frontendRoot, includingPropertiesForKeys: nil)
        while let file = enumerator?.nextObject() as? URL {
            guard file.pathExtension == "swift" else { continue }
            let source = try String(contentsOf: file, encoding: .utf8)
            for token in forbiddenTokens {
                #expect(!source.contains(token), "\(file.lastPathComponent) unexpectedly contains \(token)")
            }
        }
    }

    @Test("Preferences gates Gemini key to Gemini engine, keeps engine selection unified, and allows collapsing catalog")
    func preferencesUnifiedEngineAndCatalogContracts() throws {
        let prefsRoot = URL(fileURLWithPath: #filePath)
            .deletingLastPathComponent()
            .deletingLastPathComponent()
            .deletingLastPathComponent()
            .appendingPathComponent("Sources/Svaram/Frontend/Features/Preferences", isDirectory: true)

        let prefsTabSource = try String(contentsOf: prefsRoot.appendingPathComponent("PreferencesTabView.swift"), encoding: .utf8)
        #expect(prefsTabSource.contains("if appState.transcriptionSource == .geminiCloud"))
        #expect(prefsTabSource.contains("GeminiKeyCardView(appState: appState)"))
        if let historyIdx = prefsTabSource.range(of: "HistoryRetentionCardView(appState: appState)"),
           let appearanceIdx = prefsTabSource.range(of: "AppearanceCardView(appState: appState)") {
            #expect(historyIdx.lowerBound < appearanceIdx.lowerBound)
        } else {
            Issue.record("Expected HistoryRetentionCardView and AppearanceCardView in PreferencesTabView")
        }

        let engineCardSource = try String(contentsOf: prefsRoot.appendingPathComponent("LocalEnginesCardView.swift"), encoding: .utf8)
        #expect(!engineCardSource.contains("Text Formatting"))
        #expect(!engineCardSource.contains("Speech: \\(appState.appleSpeechStatus"))
        #expect(!engineCardSource.contains("Formatting: \\(appState.appleIntelligenceStatus"))
        #expect(engineCardSource.contains("if appState.transcriptionSource == .localOpenSource {"))
        #expect(engineCardSource.contains("if uiModel.isCatalogExpanded {"))
        #expect(!engineCardSource.contains("uiModel.isCatalogExpanded = true"))
        #expect(!engineCardSource.contains("uiModel.isCatalogExpanded = (newSource"))
        #expect(!engineCardSource.contains("if uiModel.isCatalogExpanded || appState.transcriptionSource == .localOpenSource"))
    }
}
