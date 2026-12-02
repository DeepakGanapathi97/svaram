import Foundation
import Testing
import SvaramCore

final class StudioMockURLProtocol: BaseMockURLProtocol, @unchecked Sendable {
    private static let sharedStore = MockProtocolStore()
    override class var store: MockProtocolStore { sharedStore }

    static func reset(contentType: String = "application/json", handler: @escaping @Sendable (URLRequest) throws -> (Int, Data)) {
        sharedStore.reset(contentType: contentType) { _, req in
            let (status, data) = try handler(req)
            return (delay: 0.0, status: status, data: data)
        }
    }

    static func recordedRequests() -> [RecordedHTTPRequest] { sharedStore.recordedRequests() }
}

func makeStudioMockGeminiService() -> GeminiService {
    let config = URLSessionConfiguration.ephemeral
    config.protocolClasses = [StudioMockURLProtocol.self]
    return GeminiService(session: URLSession(configuration: config))
}

/// Phase C: Studio is an in-app writing surface (R3, F1, F2, Q5) and modes use one shared picker (R5).
@Suite("Studio Writing Surface & Mode Picker (Phase C)", .serialized)
struct StudioWritingSurfaceTests {
    private func speechCapture() -> AudioCaptureResult {
        let sine = (0..<32_000).map { i in Int16(9000.0 * sin(2.0 * .pi * 220.0 * Double(i) / 16_000.0)) }
        return AudioCaptureResult(wavData: makeSyntheticWAV(samples: sine), duration: 2, hasDetectedSpeech: true, peakPower: -6, averagePower: -18)
    }

    private func envelope(_ formatted: String) -> Data {
        let json = String(data: try! JSONSerialization.data(withJSONObject: [
            "original_transcript": "raw words", "decision": "Polished Speech", "formatted_text": formatted
        ]), encoding: .utf8)!
        return makeGeminiSSEData(chunks: [(text: json, includeThought: false)])
    }

    @Test("F1: Dictation inserts at the cursor, replaces a selection, or appends a new paragraph")
    func insertionRules() {
        let empty = StudioDraftEditor.insert("Hello there.", into: "", selection: nil)
        #expect(empty.draft == "Hello there.")
        #expect(empty.cursor == 12)

        let appended = StudioDraftEditor.insert("Second note.", into: "First note.", selection: nil)
        #expect(appended.draft == "First note.\n\nSecond note.")
        #expect(appended.cursor == appended.draft.utf16.count)

        let atCursor = StudioDraftEditor.insert("big", into: "a cat", selection: NSRange(location: 2, length: 0))
        #expect(atCursor.draft == "a big cat")

        let replaced = StudioDraftEditor.insert("dog", into: "a cat sat", selection: NSRange(location: 2, length: 3))
        #expect(replaced.draft == "a dog sat")
        #expect(replaced.cursor == 5)

        let invalid = StudioDraftEditor.insert("x", into: "abc", selection: NSRange(location: 40, length: 2))
        #expect(invalid.draft == "abc\n\nx")
    }

    @Test("Q5/F2: Studio dictation lands in the draft, never pastes, hides the pill, and is saved to Transcripts")
    @MainActor
    func studioDictationRouting() async throws {
        try await withIsolatedAppState(geminiService: makeStudioMockGeminiService()) { state, _, _ in
            state.apiKey = "test-key"
            state.showFloatingPill = true
            StudioMockURLProtocol.reset(contentType: "text/event-stream") { _ in (200, self.envelope("Ship the deck today.")) }
            let seeded = state.history.count
            state.studioDraft = "Plan:"
            state.studioSelection = nil

            state.activeDictationTarget = .studio
            state.pillState = .listeningLocked
            #expect(!state.shouldShowFloatingPill)

            state.processCapturedAudio(speechCapture(), target: .studio)
            await waitUntil(timeout: 5) { state.history.count == seeded + 1 }
            #expect(state.studioDraft == "Plan:\n\nShip the deck today.")
            #expect(state.history.first?.displayedText == "Ship the deck today.")

            state.activeDictationTarget = .external
            state.pillState = .listeningLocked
            #expect(state.shouldShowFloatingPill)
            state.showFloatingPill = false
            #expect(!state.shouldShowFloatingPill)
        }
    }

    @Test("F2: The Studio draft persists across launches until cleared")
    @MainActor
    func draftPersists() async throws {
        let suite = "com.deepakganapathi.svaram.test.studio.\(UUID().uuidString)"
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent("svaram_studio_\(UUID().uuidString)")
        try await withIsolatedAppState(reuseSuite: suite, reuseStorageDir: dir, cleanup: false) { state, _, _ in
            #expect(state.studioDraft.isEmpty)
            state.studioDraft = "Draft that survives a relaunch"
            state.flushStudioDraft()
        }
        try await withIsolatedAppState(reuseSuite: suite, reuseStorageDir: dir, cleanup: false) { state, _, _ in
            #expect(state.studioDraft == "Draft that survives a relaunch")
            state.clearStudioDraft()
            state.flushStudioDraft()
        }
        try await withIsolatedAppState(reuseSuite: suite, reuseStorageDir: dir) { state, _, _ in
            #expect(state.studioDraft.isEmpty)
        }
    }

    @Test("R3: Format replaces the selection, or the whole draft, with the formatted text")
    @MainActor
    func formatDraft() async throws {
        try await withIsolatedAppState(geminiService: makeStudioMockGeminiService()) { state, _, _ in
            state.apiKey = "test-key"
            state.selectedMode = .polish
            StudioMockURLProtocol.reset(contentType: "application/json") { _ in
                (200, makeGeminiCandidateJSON(text: "Polished sentence."))
            }
            state.studioDraft = "keep this. um polish me"
            state.studioSelection = NSRange(location: 11, length: 12)
            state.formatStudioDraft()
            await waitUntil(timeout: 5) { state.studioDraft.contains("Polished sentence.") }
            #expect(state.studioDraft == "keep this. Polished sentence.")
        }
    }

    @Test("Smart in Studio infers the format from spoken cues, never from the last-used app")
    func studioSurfacePrompt() {
        #expect(PromptSurfaceRoute.from(appContext: .studio) == .studio)
        let prompt = SmartPromptBuilder.buildSystemInstruction(
            mode: .smartContextual,
            skipPolishing: false,
            appContext: .studio,
            dictionaryTerms: [],
            customInstruction: "",
            sourceText: nil,
            audioDurationSeconds: 20
        )
        #expect(prompt.contains("Studio Surface"))
        #expect(prompt.contains("no target app"))
        #expect(prompt.contains("Executive Email"))
        #expect(prompt.contains("Apply the cue instead of transcribing it"))
        #expect(OutputMode.smartContextual == OutputMode.primaryPickerModes.first)
    }

    @Test("Studio dictations use the Studio context and report the format Smart chose")
    @MainActor
    func studioDictationUsesStudioContext() async throws {
        try await withIsolatedAppState(geminiService: makeStudioMockGeminiService()) { state, _, _ in
            state.apiKey = "test-key"
            #expect(state.selectedMode == .smartContextual)
            state.activeContext = ActiveAppContext(appName: "Slack", bundleId: "com.tinyspeck.slackmacgap", category: "Messaging / Chat")
            let json = String(data: try! JSONSerialization.data(withJSONObject: [
                "original_transcript": "write an email to priya saying the deck is ready",
                "decision": "Executive Email",
                "formatted_text": "Hi Priya, the deck is ready."
            ]), encoding: .utf8)!
            StudioMockURLProtocol.reset(contentType: "text/event-stream") { _ in
                (200, makeGeminiSSEData(chunks: [(text: json, includeThought: false)]))
            }
            let seeded = state.history.count
            state.processCapturedAudio(self.speechCapture(), target: .studio)
            await waitUntil(timeout: 5) { state.history.count == seeded + 1 }
            #expect(state.history.first?.targetAppName == "Svaram Studio")
            #expect(state.pillState == .completed("Added as Executive Email"))
            let body = StudioMockURLProtocol.recordedRequests().last?.bodyJSON
            let system = ((body?["systemInstruction"] as? [String: Any])?["parts"] as? [[String: Any]])?.first?["text"] as? String ?? ""
            #expect(system.contains("Studio Surface"))
            #expect(!system.contains("Slack (Messaging"))
        }
    }

    @Test("R5: Four primary modes up front, the other four under More")
    func modeGroups() {
        #expect(OutputMode.primaryPickerModes == [.smartContextual, .direct, .polish, .structuredPrompt])
        #expect(OutputMode.morePickerModes == [.keyPoints, .formal, .short, .long])
        #expect(Set(OutputMode.primaryPickerModes + OutputMode.morePickerModes) == Set(OutputMode.allCases))
    }

    @Test("AppState hotkey wiring uses Push-to-Talk by default and promotes to Locked on double-tap")
    @MainActor
    func hotkeyPttAndDoubleTapPromoteInAppState() async throws {
        try await withIsolatedAppState(geminiService: makeStudioMockGeminiService()) { state, _, _ in
            state.apiKey = "test-key"
            state.selectedTab = .studio

            // External target shows floating pill in PTT mode and promotes to Locked when hotkey double-taps.
            state.startVoiceSession(locked: false, target: .external)
            #expect(state.pillState == .listeningPTT)
            #expect(state.shouldShowFloatingPill)
            state.hotkeyService.onPromoteToLockedMode?()
            #expect(state.pillState == .listeningLocked)
            #expect(state.shouldShowFloatingPill)

            // Silent cancel clears back to resting cleanly.
            state.hotkeyService.onCancelSilently?()
            #expect(state.pillState == .resting)
            #expect(!state.shouldShowFloatingPill)

            // Studio target never shows floating pill across PTT -> Locked transitions.
            state.startVoiceSession(locked: false, target: .studio)
            #expect(state.pillState == .listeningPTT)
            #expect(!state.shouldShowFloatingPill)
            state.hotkeyService.onPromoteToLockedMode?()
            #expect(state.pillState == .listeningLocked)
            #expect(!state.shouldShowFloatingPill)
            state.cancelVoiceSession(playAbortSound: false)
            #expect(state.pillState == .resting)
        }
    }
}
