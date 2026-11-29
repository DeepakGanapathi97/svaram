import Foundation
import Testing
import SvaramCore

@Suite("High-Volume Stress & Performance Invariants")
struct StressAndPerformanceTests {
    @Test("Latency config invariants, 1,500 records retention sweeps, 1,200 usage events & 500 JSON recoveries")
    @MainActor
    func highVolumeStressBenchmark() async throws {
        #expect(GeminiService.defaultMaxOutputTokens == 8192)
        #expect(GeminiService.defaultRequestTimeout >= 90)
        #expect(GeminiService.defaultResourceTimeout >= 120)

        let zeroSamples = [Int16](repeating: 0, count: 16000)
        let silentWavWithFakeDataTag = makeSyntheticWAV(
            samples: zeroSamples,
            extraChunksBeforeData: [
                ("FLLR", Data([0x7F, 0x7F, 0x7F])),
                ("LIST", Data(repeating: 0x7F, count: 64) + Data("artist data track 1!".utf8))
            ]
        )

        try await withIsolatedAppState { state, _, _ in
            state.clearHistory()
            state.resetUsage()
            #expect(state.historyRetention == .sevenDays)

            let now = Date()
            for i in 0..<40 {
                let ageSeconds: TimeInterval
                switch i % 4 {
                case 0: ageSeconds = 600
                case 1: ageSeconds = 10_000
                case 2: ageSeconds = 3 * 86_400
                default: ageSeconds = 15 * 86_400
                }
                state.prependHistory(DictationRecord(
                    timestamp: now.addingTimeInterval(-ageSeconds),
                    durationSeconds: 10.0,
                    activeMode: .smartContextual,
                    modelId: GeminiService.transcriptionModelId,
                    targetAppName: i % 2 == 0 ? "Antigravity" : "Slack",
                    originalTranscript: "prune check \(i)",
                    structuredOutput: "Prune Check #\(i)",
                    latencyMs: 250
                ))
            }
            #expect(state.history.count == 30)

            state.clearHistory()
            state.historyRetention = .thirtyDays
            for i in 0..<1500 {
                let ageSeconds: TimeInterval
                switch i % 4 {
                case 0: ageSeconds = 600
                case 1: ageSeconds = 10_000
                case 2: ageSeconds = 3 * 86_400
                default: ageSeconds = 15 * 86_400
                }
                state.prependHistory(DictationRecord(
                    timestamp: now.addingTimeInterval(-ageSeconds),
                    durationSeconds: 10.0,
                    activeMode: .smartContextual,
                    modelId: GeminiService.transcriptionModelId,
                    targetAppName: i % 2 == 0 ? "Antigravity" : "Slack",
                    originalTranscript: "stress record \(i)",
                    structuredOutput: "Stress Record #\(i)",
                    latencyMs: 250
                ))
            }
            #expect(state.history.count == 200)

            state.historySearchQuery = "Slack"
            #expect(state.filteredHistory.count == 100)
            state.historySearchQuery = ""

            state.historyRetention = .sevenDays
            #expect(state.history.count == 150)
            state.historyRetention = .twentyFourHours
            #expect(state.history.count == 100)
            state.historyRetention = .oneHour
            #expect(state.history.count == 50)

            for i in 0..<1200 {
                state.recordUsageEvent(
                    audioDurationSeconds: 15.0,
                    inputTokens: 120,
                    outputTokens: 60,
                    wordCount: 35,
                    isPolished: i % 2 == 0,
                    estimatedCostUSD: 0.0003
                )
            }
            #expect(state.usageHistory.count == 1000)
            #expect(state.totalUsage.sessionCount == 1000)
            #expect(state.totalUsage.totalWords == 35_000)
            #expect(state.todayUsage.sessionCount == 1000)
            state.resetUsage()
            #expect(state.usageHistory.isEmpty)

            for i in 0..<500 {
                let truncated = #"{"original_transcript": "raw \#(i)", "decision": "Structured Prompt", "formatted_text": "Clean \#(i)\nLine 2"#
                let out = SmartPromptBuilder.parseResponse(rawText: truncated, appName: "Cursor", fallbackMode: .smartContextual)
                #expect(out.structuredOutput == "Clean \(i)\nLine 2")
                #expect(!SmartPromptBuilder.stripJSONArtifactsIfNeeded(truncated).contains("\"formatted_text\""))
            }

            for _ in 0..<100 {
                let padded = AudioCaptureService.appendTrailingSilence(to: silentWavWithFakeDataTag, seconds: 0.25)
                #expect(!AudioCaptureService.hasAudibleSpeech(in: padded))
            }

            state.flushStorageForTesting()
        }
    }
}
