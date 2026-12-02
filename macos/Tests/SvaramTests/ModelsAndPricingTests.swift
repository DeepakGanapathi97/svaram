import Foundation
import Testing
import SvaramCore

@Suite("Models, Pricing & Usage Telemetry")
struct ModelsAndPricingTests {
    @Test("Exhaustive SvaramCore models, modes, presets, hotkeys, retention & currencies")
    func coreModelsExhaustive() {
        #expect(GeminiModelInfo.builtInModels.count == 1)
        #expect(GeminiModelInfo.sortedModels.first?.modelId == "gemini-3.5-flash-lite")
        #expect(GeminiService.defaultModelId == "gemini-3.5-flash-lite")

        let formattedExpectations: [(String, String)] = [
            ("gemini-3.5-flash-lite", "Gemini 3.5 Flash Lite"),
            ("gemini-2.5-pro", "Gemini 2.5 Pro"),
            ("gemini-3.1-flash-lite-preview", "Gemini 3.1 Flash Lite Preview"),
            ("gemini-3.5-transcribe", "Gemini 3.5 Transcribe"),
            ("gemini-4-argon", "Gemini 4 Argon"),
            ("gemini-flash-lite-latest", "Gemini Flash Lite Latest")
        ]
        for (rawId, expectedLabel) in formattedExpectations {
            let formatted = GeminiModelInfo.displayName(for: rawId)
            #expect(formatted == expectedLabel)
            #expect(!formatted.contains("-"))
            for token in formatted.split(separator: " ") where token.first?.isLetter == true {
                #expect(token.first?.isUppercase == true, "Expected leading capital on \(token) in \(formatted)")
            }
        }

        #expect(GeminiModelInfo.supportsAudioTranscription("gemini-3.5-flash-lite", supportedGenerationMethods: ["generateContent"]))
        #expect(GeminiModelInfo.supportsAudioTranscription("gemini-4-carbon", supportedGenerationMethods: ["generateContent"]))
        #expect(GeminiModelInfo.supportsAudioTranscription("gemini-3.5-transcribe", supportedGenerationMethods: ["generateContent"]))
        #expect(!GeminiModelInfo.supportsAudioTranscription("antigravity-preview-09-2026", supportedGenerationMethods: ["generateContent"]))
        #expect(!GeminiModelInfo.supportsAudioTranscription("deep-research-max-preview-04-2026", supportedGenerationMethods: ["generateContent"]))
        #expect(!GeminiModelInfo.supportsAudioTranscription("gemini-2.5-computer-use-preview-10-2025", supportedGenerationMethods: ["generateContent"]))
        #expect(!GeminiModelInfo.supportsAudioTranscription("gemini-3-pro-image-preview", supportedGenerationMethods: ["generateContent"]))
        #expect(!GeminiModelInfo.supportsAudioTranscription("gemini-3.8-flash-lite-tts", supportedGenerationMethods: ["generateContent"]))
        #expect(!GeminiModelInfo.supportsAudioTranscription("gemini-3.1-pro-preview-customtools", supportedGenerationMethods: ["generateContent"]))
        #expect(!GeminiModelInfo.supportsAudioTranscription("gemini-3.8-live", supportedGenerationMethods: ["generateContent"]))
        #expect(!GeminiModelInfo.supportsAudioTranscription("text-embedding-004", supportedGenerationMethods: ["embedContent"]))
        #expect(!GeminiModelInfo.supportsAudioTranscription("gemma-3-12b-it", supportedGenerationMethods: ["generateContent"]))

        let expectedModeOrder: [OutputMode] = [
            .direct, .smartContextual, .structuredPrompt, .polish, .keyPoints, .formal, .short, .long
        ]
        #expect(OutputMode.allCases == expectedModeOrder)

        for mode in OutputMode.allCases {
            #expect(!mode.title.isEmpty)
            #expect(!mode.shortLabel.isEmpty)
            #expect(!mode.iconName.isEmpty)
            #expect(!mode.svaramIconName.isEmpty)
            #expect(!mode.summary.isEmpty)
            #expect(!mode.processingStatusText.isEmpty)
            #expect(!mode.completedStatusText.isEmpty)
            #expect(!mode.defaultSystemInstruction.isEmpty)

            let presets = ModeStylePreset.presets(for: mode)
            #expect(!presets.isEmpty)
            let ids = Set(presets.map(\.id))
            #expect(ids.count == presets.count)
            for preset in presets {
                #expect(!preset.title.isEmpty)
                #expect(!preset.badge.isEmpty)
                #expect(!preset.subtitle.isEmpty)
                #expect(!preset.systemInstruction.isEmpty)
            }
        }

        #expect(ModeStylePreset.presets(for: .direct).first?.badge == "No Rewriting")
        #expect(!OutputMode.direct.hasSubPresets)
        #expect(!OutputMode.smartContextual.hasSubPresets)
        #expect(OutputMode.polish.hasSubPresets)
        #expect(OutputMode.structuredPrompt.hasSubPresets)
        #expect(PromptStructurePreset.allCases.count == 5)
        #expect(HotkeyOption.allCases == [.rightOption, .leftOption, .fnGlobe])

        #expect(HistoryRetentionOption.oneHour.maxAgeSeconds == 3600)
        #expect(HistoryRetentionOption.twentyFourHours.maxAgeSeconds == 86400)
        #expect(HistoryRetentionOption.sevenDays.maxAgeSeconds == 7 * 86400)
        #expect(HistoryRetentionOption.thirtyDays.maxAgeSeconds == 30 * 86400)

        #expect(UsageCurrency.inr.symbol == "₹")
        #expect(UsageCurrency.usd.symbol == "$")
        #expect(HubTab.allCases.count == 5)
        #expect(PillIndicatorState.resting != .listeningLocked)
    }

    @Test("App categorization & legacy ActiveAppContext Codable backward compatibility")
    func activeAppContextAndCodable() throws {
        #expect(ActiveAppContext.categorize(bundleId: "com.anysphere.cursor", appName: "Cursor") == "Code / IDE")
        #expect(ActiveAppContext.categorize(bundleId: "com.microsoft.VSCode", appName: "Code") == "Code / IDE")
        #expect(ActiveAppContext.categorize(bundleId: "com.apple.dt.Xcode", appName: "Xcode") == "Code / IDE")
        #expect(ActiveAppContext.categorize(bundleId: "com.google.antigravity", appName: "Antigravity") == "AI Assistant")
        #expect(ActiveAppContext.categorize(bundleId: "com.openai.chat", appName: "ChatGPT") == "AI Assistant")
        #expect(ActiveAppContext.categorize(bundleId: "com.apple.mail", appName: "Mail") == "Email")
        #expect(ActiveAppContext.categorize(bundleId: "com.superhuman.electron", appName: "Superhuman") == "Email")
        #expect(ActiveAppContext.categorize(bundleId: "com.tinyspeck.slackmacgap", appName: "Slack") == "Messaging / Chat")
        #expect(ActiveAppContext.categorize(bundleId: "com.apple.Notes", appName: "Notes") == "Notes / Docs")
        #expect(ActiveAppContext.categorize(bundleId: "com.google.Chrome", appName: "Google Chrome") == "General")

        let legacyContextJSON = #"{"appName":"Cursor","bundleId":"com.anysphere.cursor","category":"Code / IDE","selectedText":"let x = 1","surroundingText":"func run()","processIdentifier":42}"#
        let decodedLegacyCtx = try JSONDecoder().decode(ActiveAppContext.self, from: Data(legacyContextJSON.utf8))
        #expect(decodedLegacyCtx.appName == "Cursor")
        #expect(decodedLegacyCtx.windowTitle == "")
        #expect(decodedLegacyCtx.documentName == "")
        #expect(!decodedLegacyCtx.isSecureField)
        #expect(decodedLegacyCtx.selectedText == "let x = 1")
    }

    @Test("Gemini 3.5 Flash-Lite pricing formula, audio tokens, speech dynamics & benchmarks")
    func geminiPricingAndDynamics() {
        #expect(abs(GeminiPricingEstimator.costPerInputToken - (0.30 / 1_000_000.0)) < 1e-12)
        #expect(abs(GeminiPricingEstimator.costPerOutputToken - (2.50 / 1_000_000.0)) < 1e-12)
        #expect(GeminiPricingEstimator.estimateAudioTokens(durationSeconds: 60) == 1920)
        #expect(GeminiPricingEstimator.estimateAudioTokens(durationSeconds: 90) == 2880)

        let cost60s = GeminiPricingEstimator.calculateCost(audioDurationSeconds: 60.0, inputTokens: 100, outputTokens: 150, isPolished: false)
        #expect(abs(cost60s - 0.000981) < 0.000001)

        let cost90s = GeminiPricingEstimator.calculateCost(audioDurationSeconds: 90.0, inputTokens: 120, outputTokens: 270, isPolished: true)
        #expect(abs(cost90s - 0.001575) < 0.000001)

        let actualCost = GeminiPricingEstimator.calculateCost(
            actualPromptTokens: 3012,
            actualCandidateTokens: 265,
            audioDurationSeconds: 90.0,
            inputTokens: 0,
            outputTokens: 0,
            isPolished: true
        )
        let expectedActual = (3012.0 * 0.0000003) + (265.0 * 0.0000025)
        #expect(abs(actualCost - expectedActual) < 1e-9)

        let profiles: [(duration: Double, words: Int)] = [
            (60.0, 220),
            (60.0, 140),
            (60.0, 50),
            (60.0, 15)
        ]
        let costs = profiles.map {
            GeminiPricingEstimator.calculateCost(
                audioDurationSeconds: $0.duration,
                inputTokens: 100,
                outputTokens: max(1, Int(round(Double($0.words) * 1.3))),
                isPolished: true
            )
        }
        #expect(costs[0] > costs[1])
        #expect(costs[1] > costs[2])
        #expect(costs[2] > costs[3])

        let rapidINR = costs[0] * 86.50
        let slowINR = costs[2] * 86.50
        #expect(rapidINR > 0.10 && rapidINR < 0.13)
        #expect(slowINR > 0.05 && slowINR < 0.08)

        let paise10s = GeminiPricingEstimator.calculateCost(audioDurationSeconds: 10, inputTokens: 120, outputTokens: 33, isPolished: true) * 94.14 * 100.0
        let paise30s = GeminiPricingEstimator.calculateCost(audioDurationSeconds: 30, inputTokens: 120, outputTokens: 98, isPolished: true) * 94.14 * 100.0
        let paise60s = GeminiPricingEstimator.calculateCost(audioDurationSeconds: 60, inputTokens: 120, outputTokens: 195, isPolished: true) * 94.14 * 100.0
        #expect(paise10s >= 1.5 && paise10s <= 3.0)
        #expect(paise30s >= 4.5 && paise30s <= 6.5)
        #expect(paise60s >= 9.0 && paise60s <= 12.0)
    }

    @Test("Usage metrics, WPM from originalTranscript, INR formatting & Codable compatibility")
    func usageMetricsWpmAndRecordFormatting() throws {
        let now = Date()
        let startOfToday = Calendar.current.startOfDay(for: now)
        let events = [
            UsageEvent(timestamp: startOfToday.addingTimeInterval(600), audioDurationSeconds: 30, inputTokens: 100, outputTokens: 50, wordCount: 75, isPolished: true, modelSTT: GeminiService.transcriptionModelId, estimatedCostUSD: 0.0025),
            UsageEvent(timestamp: startOfToday.addingTimeInterval(-3600), audioDurationSeconds: 60, inputTokens: 200, outputTokens: 100, wordCount: 150, isPolished: true, modelSTT: GeminiService.transcriptionModelId, estimatedCostUSD: 0.005),
            UsageEvent(timestamp: startOfToday.addingTimeInterval(-48 * 3600), audioDurationSeconds: 120, inputTokens: 500, outputTokens: 250, wordCount: 300, isPolished: true, modelSTT: GeminiService.transcriptionModelId, estimatedCostUSD: 0.010)
        ]

        let todayEvents = events.filter { $0.timestamp >= startOfToday }
        #expect(todayEvents.count == 1)
        #expect(todayEvents.reduce(0.0) { $0 + $1.audioDurationSeconds } == 30.0)

        let summary = UsageStore.summarize(events: events)
        #expect(summary.totalWords == 525)
        #expect(summary.formattedWPM == "150 WPM")

        let zeroSummary = UsageStore.summarize(events: [])
        #expect(zeroSummary.formattedCost(currency: .inr, usdToInrRate: 95.0) == "₹0.00")
        #expect(zeroSummary.formattedCost(currency: .usd, usdToInrRate: 95.0) == "$0.00")

        let rec90 = DictationRecord(
            durationSeconds: 90.0,
            activeMode: .structuredPrompt,
            modelId: GeminiService.transcriptionModelId,
            targetAppName: "Cursor",
            originalTranscript: Array(repeating: "word", count: 210).joined(separator: " "),
            structuredOutput: "Structured output",
            latencyMs: 220,
            promptTokens: 3000,
            candidateTokens: 273,
            estimatedCostUSD: 0.0015825
        )
        #expect(rec90.totalTokens == 3273)
        #expect(rec90.formattedTokens == "3.3k tok")
        #expect(rec90.formattedCost(currency: .inr, usdToInrRate: 86.50) == "₹0.14")
        #expect(rec90.formattedCost(currency: .usd, usdToInrRate: 86.50) == "$0.002")

        let wpmRec = DictationRecord(
            durationSeconds: 30.0,
            activeMode: .short,
            modelId: GeminiService.transcriptionModelId,
            targetAppName: "Slack",
            originalTranscript: "one two three four five six seven eight nine ten",
            structuredOutput: "One two.",
            latencyMs: 250
        )
        #expect(wpmRec.wordsPerMinute == 20)

        let legacyJSON = #"{"id":"00000000-0000-0000-0000-000000000001","timestamp":0,"durationSeconds":4.0,"activeMode":"polish","modelId":"gemini-3.5-flash-lite","targetAppName":"Notes","originalTranscript":"test words","variants":{"polish":"Test words."},"isShowingOriginal":false,"latencyMs":120}"#
        let decodedLegacy = try JSONDecoder().decode(DictationRecord.self, from: Data(legacyJSON.utf8))
        #expect(decodedLegacy.targetBundleId == "")
        #expect(decodedLegacy.actionTag == nil)
    }
}
