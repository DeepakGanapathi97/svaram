import Foundation
import Testing
import os
import SvaramCore

/// Mock transport owned by this suite so parallel suites never see each other's responses.
final class PipelineMockURLProtocol: BaseMockURLProtocol, @unchecked Sendable {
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

func makePipelineMockGeminiService() -> GeminiService {
    let config = URLSessionConfiguration.ephemeral
    config.protocolClasses = [PipelineMockURLProtocol.self]
    return GeminiService(session: URLSession(configuration: config))
}

/// Phase A: dictation fidelity, reliability and honest cost (design audit P1 to P7).
@Suite("Pipeline Fidelity, Reliability & Cost (Phase A)", .serialized)
struct PipelineReliabilityTests {
    private let claudeContext = ActiveAppContext(appName: "Claude", bundleId: "com.anthropic.claudefordesktop", category: "AI Assistant")

    private func words(_ count: Int, prefix: String = "point") -> String {
        (1...count).map { "\(prefix)\($0)" }.joined(separator: " ")
    }

    private func speechCapture(seconds: Double = 2.0) -> AudioCaptureResult {
        let sampleCount = Int(16_000 * seconds)
        let sine = (0..<sampleCount).map { i in Int16(9000.0 * sin(2.0 * .pi * 220.0 * Double(i) / 16_000.0)) }
        return AudioCaptureResult(
            wavData: makeSyntheticWAV(samples: sine),
            duration: seconds,
            hasDetectedSpeech: true,
            peakPower: -6,
            averagePower: -18
        )
    }

    private func envelopeSSE(transcript: String, decision: String, formatted: String, thoughts: Int = 0) -> Data {
        let payload: [String: String] = [
            "original_transcript": transcript,
            "decision": decision,
            "formatted_text": formatted
        ]
        let json = String(data: try! JSONSerialization.data(withJSONObject: payload), encoding: .utf8)!
        return makeGeminiSSEData(chunks: [(text: json, includeThought: false)], promptTokens: 900, candidateTokens: 120, thoughtsTokens: thoughts)
    }

    // MARK: P1 - Smart Contextual restructures, never summarizes

    @Test("P1: Smart Contextual prompt forbids summarizing on every surface")
    func smartPromptNeverSummarizes() {
        for duration in [2.0, 30.0, 75.0] {
            let prompt = SmartPromptBuilder.buildSystemInstruction(
                mode: .smartContextual,
                skipPolishing: false,
                appContext: claudeContext,
                dictionaryTerms: [],
                customInstruction: "",
                sourceText: nil,
                audioDurationSeconds: duration
            )
            let lower = prompt.lowercased()
            #expect(lower.contains("never summarize"), "duration \(duration)")
            #expect(!lower.contains("lightest fit"), "duration \(duration)")
            #expect(!lower.contains("1-2 sentence"), "duration \(duration)")
            #expect(!lower.contains("concise and direct"), "duration \(duration)")
        }
    }

    // MARK: P2 - transcript is written before the format decision

    @Test("P2: Envelope schema and prompt order the transcript before the decision")
    func transcriptBeforeDecision() throws {
        let ordering = try #require(GeminiService.envelopeResponseSchema["propertyOrdering"] as? [String])
        #expect(ordering == ["original_transcript", "decision", "formatted_text"])

        for mode in [OutputMode.smartContextual, .polish, .structuredPrompt] {
            let prompt = SmartPromptBuilder.buildSystemInstruction(
                mode: mode,
                skipPolishing: false,
                appContext: claudeContext,
                dictionaryTerms: [],
                customInstruction: "",
                sourceText: nil,
                audioDurationSeconds: 20
            )
            let transcriptKey = try #require(prompt.range(of: "\"original_transcript\""))
            let decisionKey = try #require(prompt.range(of: "\"decision\""))
            #expect(transcriptKey.lowerBound < decisionKey.lowerBound, "\(mode)")
        }
    }

    // MARK: P1 guard - a collapsed smart output falls back to the transcript

    @Test("P1 guard: Smart output under half the transcript falls back to the transcript")
    func fidelityGuard() async throws {
        let service = makePipelineMockGeminiService()
        let transcript = words(80)
        PipelineMockURLProtocol.reset(contentType: "text/event-stream") { _ in
            (200, self.envelopeSSE(transcript: transcript, decision: "Clean Question", formatted: "Is point1 ready?"))
        }
        let audio = speechCapture().wavData

        let smart = try await service.processAudio(
            audioData: audio, audioDurationSeconds: 30, apiKey: "test-key", mode: .smartContextual,
            appContext: claudeContext, dictionaryTerms: []
        )
        #expect(smart.structuredOutput == transcript)

        let short = try await service.processAudio(
            audioData: audio, audioDurationSeconds: 30, apiKey: "test-key", mode: .short,
            appContext: claudeContext, dictionaryTerms: []
        )
        #expect(short.structuredOutput == "Is point1 ready?")

        #expect(ContentFidelityGuard.shouldFallBack(transcript: words(30), formatted: "Short", mode: .smartContextual) == false)
        #expect(ContentFidelityGuard.shouldFallBack(transcript: transcript, formatted: words(45), mode: .smartContextual) == false)
    }

    // MARK: P4 - transient failures retry once

    @Test("P4: Transient HTTP errors retry once; client errors do not")
    func transientRetry() async throws {
        let service = makePipelineMockGeminiService()
        let attempts = OSAllocatedUnfairLock(initialState: 0)
        PipelineMockURLProtocol.reset(contentType: "text/event-stream") { _ in
            let n = attempts.withLock { $0 += 1; return $0 }
            if n == 1 { return (503, Data(#"{"error":{"message":"overloaded"}}"#.utf8)) }
            return (200, self.envelopeSSE(transcript: "hello there", decision: "Chat Message", formatted: "Hello there."))
        }
        let ok = try await service.processAudio(
            audioData: speechCapture().wavData, audioDurationSeconds: 2, apiKey: "test-key", mode: .smartContextual,
            appContext: claudeContext, dictionaryTerms: []
        )
        #expect(ok.structuredOutput == "Hello there.")
        #expect(PipelineMockURLProtocol.recordedRequests().count == 2)

        PipelineMockURLProtocol.reset(contentType: "application/json") { _ in
            (401, Data(#"{"error":{"message":"unauthorized"}}"#.utf8))
        }
        await #expect(throws: (any Error).self) {
            _ = try await service.processAudio(
                audioData: speechCapture().wavData, audioDurationSeconds: 2, apiKey: "test-key", mode: .smartContextual,
                appContext: claudeContext, dictionaryTerms: []
            )
        }
        #expect(PipelineMockURLProtocol.recordedRequests().count == 1)
        #expect(GeminiService.isTransient(statusCode: 429))
        #expect(GeminiService.isTransient(statusCode: 502))
        #expect(!GeminiService.isTransient(statusCode: 400))
        #expect(GeminiService.isTransient(error: URLError(.timedOut)))
        #expect(GeminiService.isTransient(error: URLError(.networkConnectionLost)))
        #expect(!GeminiService.isTransient(error: URLError(.cancelled)))
    }

    // MARK: P3 - Esc cancels only while recording

    @Test("P3: Esc does not cancel a dictation that is already processing")
    @MainActor
    func escIgnoredWhileProcessing() async throws {
        try await withIsolatedAppState { state, _, _ in
            state.pillState = .processing("Formatting for Claude")
            state.hotkeyService.processKeyDown(keyCode: 53)
            #expect(state.pillState == .processing("Formatting for Claude"))

            state.pillState = .listeningLocked
            state.hotkeyService.processKeyDown(keyCode: 53)
            #expect(state.pillState == .resting)
        }
    }

    // MARK: P4 - failed dictation is kept in memory for one-tap retry

    @Test("P4: A failed dictation can be retried without speaking again, then is cleared")
    @MainActor
    func failedDictationRetry() async throws {
        try await withIsolatedAppState(geminiService: makePipelineMockGeminiService()) { state, _, _ in
            state.apiKey = "test-key"
            state.autoPasteIntoActiveApp = false
            let seeded = state.history.count
            PipelineMockURLProtocol.reset(contentType: "application/json") { _ in
                (503, Data(#"{"error":{"message":"overloaded"}}"#.utf8))
            }
            state.processCapturedAudio(speechCapture())
            await waitUntil(timeout: 5) { state.canRetryLastDictation }
            #expect(state.canRetryLastDictation)
            if case .error = state.pillState {} else { Issue.record("expected error pill, got \(state.pillState)") }
            #expect(state.history.count == seeded)

            PipelineMockURLProtocol.reset(contentType: "text/event-stream") { _ in
                (200, self.envelopeSSE(transcript: "send the deck", decision: "Chat Message", formatted: "Send the deck.", thoughts: 30))
            }
            state.retryLastFailedDictation()
            await waitUntil(timeout: 5) { state.history.count == seeded + 1 }
            #expect(state.history.first?.displayedText == "Send the deck.")
            #expect(!state.canRetryLastDictation)

            // P6: thinking tokens are billed as output tokens
            #expect(state.history.first?.candidateTokens == 150)
        }
    }

    // MARK: Speed - every dictation records where its time went

    @Test("Each dictation stores per-stage timings: encode, context, model, paste and total")
    @MainActor
    func dictationRecordsStageTimings() async throws {
        try await withIsolatedAppState(geminiService: makePipelineMockGeminiService()) { state, _, _ in
            state.apiKey = "test-key"
            state.autoPasteIntoActiveApp = false
            let seeded = state.history.count
            PipelineMockURLProtocol.reset(contentType: "text/event-stream") { _ in
                (200, self.envelopeSSE(transcript: "ship it", decision: "Chat Message", formatted: "Ship it.", thoughts: 0))
            }
            state.processCapturedAudio(speechCapture())
            await waitUntil(timeout: 5) { state.history.count == seeded + 1 && state.history.first?.stageTimings?["total"] != nil }
            let timings = try #require(state.history.first?.stageTimings)
            for stage in ["encode", "context", "model", "paste", "total"] {
                #expect(timings[stage] != nil, "missing \(stage)")
            }
            #expect((timings["total"] ?? 0) >= (timings["model"] ?? 0))
        }
    }

    // MARK: P4 - a new dictation does not cancel the one still processing

    @Test("P4: Starting a new dictation leaves the in-flight one running")
    @MainActor
    func newDictationDoesNotCancelInFlight() async throws {
        try await withIsolatedAppState(geminiService: makePipelineMockGeminiService()) { state, _, _ in
            state.apiKey = "test-key"
            state.autoPasteIntoActiveApp = false
            let seeded = state.history.count
            let calls = OSAllocatedUnfairLock(initialState: 0)
            PipelineMockURLProtocol.reset(contentType: "text/event-stream") { _ in
                let n = calls.withLock { $0 += 1; return $0 }
                return (200, self.envelopeSSE(transcript: "note \(n)", decision: "Chat Message", formatted: "Note \(n)."))
            }
            state.processCapturedAudio(speechCapture())
            state.processCapturedAudio(speechCapture())
            #expect(state.isProcessingDictation)
            await waitUntil(timeout: 5) { state.history.count == seeded + 2 }
            #expect(state.history.count == seeded + 2)
            #expect(!state.isProcessingDictation)
        }
    }

    // MARK: P5 and P7 contracts

    @Test("P5/P7: Stop keeps recording briefly; quitting waits for in-flight dictations")
    @MainActor
    func tailPaddingAndQuitDeferral() async throws {
        #expect(AppState.defaultStopTailPaddingSeconds == 0.4)
        #expect(AppState.quitDeferralTimeoutSeconds == 10)
        try await withIsolatedAppState { state, _, _ in
            #expect(!state.isProcessingDictation)
            let finished = await state.waitForPendingDictations(timeout: 0.2)
            #expect(finished)
        }
    }
}
