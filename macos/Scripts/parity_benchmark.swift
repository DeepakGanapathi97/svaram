// macos/Scripts/parity_benchmark.swift
// Source-compatible baseline vs. current benchmark harness across all Svaram features.
// Compiles identically against Release SvaramCore from both previous git commits and HEAD.

import Foundation
import SvaramCore

final class BenchMockURLProtocol: URLProtocol {
    private static let lock = NSLock()
    private static var responseText: String = #"{"original_transcript":"hello world","decision":"Polished Speech","formatted_text":"Hello world."}"#

    static func setResponseText(_ text: String) {
        lock.lock()
        responseText = text
        lock.unlock()
    }

    override class func canInit(with request: URLRequest) -> Bool { true }
    override class func canonicalRequest(for request: URLRequest) -> URLRequest { request }

    override func startLoading() {
        BenchMockURLProtocol.lock.lock()
        let text = BenchMockURLProtocol.responseText
        BenchMockURLProtocol.lock.unlock()

        let payload: [String: Any] = [
            "candidates": [
                [
                    "content": [
                        "parts": [["text": text]]
                    ]
                ]
            ],
            "usageMetadata": [
                "promptTokenCount": 140,
                "candidatesTokenCount": 24,
                "totalTokenCount": 164
            ]
        ]
        let data = try! JSONSerialization.data(withJSONObject: payload)
        let response = HTTPURLResponse(
            url: request.url ?? URL(string: "https://generativelanguage.googleapis.com")!,
            statusCode: 200,
            httpVersion: "HTTP/1.1",
            headerFields: ["Content-Type": "application/json"]
        )!
        client?.urlProtocol(self, didReceive: response, cacheStoragePolicy: .notAllowed)
        client?.urlProtocol(self, didLoad: data)
        client?.urlProtocolDidFinishLoading(self)
    }

    override func stopLoading() {}
}

func makeSyntheticWAV(durationSeconds: Double) -> Data {
    let sampleRate = 16000
    let sampleCount = max(1600, Int(Double(sampleRate) * durationSeconds))
    var pcmData = Data(capacity: sampleCount * 2)
    for i in 0..<sampleCount {
        var sample = Int16(8000.0 * sin(2.0 * .pi * 440.0 * Double(i) / Double(sampleRate))).littleEndian
        withUnsafeBytes(of: &sample) { pcmData.append(contentsOf: $0) }
    }

    var wave = Data("RIFF".utf8)
    var riffSize = UInt32(36 + pcmData.count).littleEndian
    withUnsafeBytes(of: &riffSize) { wave.append(contentsOf: $0) }
    wave.append(Data("WAVEfmt ".utf8))
    var fmtSize = UInt32(16).littleEndian
    var audioFormat = UInt16(1).littleEndian
    var numChannels = UInt16(1).littleEndian
    var sr = UInt32(sampleRate).littleEndian
    var byteRate = UInt32(sampleRate * 2).littleEndian
    var blockAlign = UInt16(2).littleEndian
    var bitsPerSample = UInt16(16).littleEndian
    withUnsafeBytes(of: &fmtSize) { wave.append(contentsOf: $0) }
    withUnsafeBytes(of: &audioFormat) { wave.append(contentsOf: $0) }
    withUnsafeBytes(of: &numChannels) { wave.append(contentsOf: $0) }
    withUnsafeBytes(of: &sr) { wave.append(contentsOf: $0) }
    withUnsafeBytes(of: &byteRate) { wave.append(contentsOf: $0) }
    withUnsafeBytes(of: &blockAlign) { wave.append(contentsOf: $0) }
    withUnsafeBytes(of: &bitsPerSample) { wave.append(contentsOf: $0) }
    wave.append(Data("data".utf8))
    var dataSize = UInt32(pcmData.count).littleEndian
    withUnsafeBytes(of: &dataSize) { wave.append(contentsOf: $0) }
    wave.append(pcmData)
    return wave
}

func measureUs(warmup: Int = 2, iterations: Int, _ block: () -> Void) -> Double {
    for _ in 0..<warmup { block() }
    let t0 = CFAbsoluteTimeGetCurrent()
    for _ in 0..<iterations { block() }
    let elapsedUs = (CFAbsoluteTimeGetCurrent() - t0) * 1_000_000.0
    return elapsedUs / Double(iterations)
}

func measureAsyncUs(warmup: Int = 2, iterations: Int, _ block: @escaping @MainActor () async throws -> Void) -> Double {
    var resultUs = 0.0
    var capturedError: Error?
    var done = false
    Task { @MainActor in
        do {
            for _ in 0..<warmup { try await block() }
            let t0 = CFAbsoluteTimeGetCurrent()
            for _ in 0..<iterations { try await block() }
            let elapsedUs = (CFAbsoluteTimeGetCurrent() - t0) * 1_000_000.0
            resultUs = elapsedUs / Double(iterations)
        } catch {
            capturedError = error
        }
        done = true
    }
    let deadline = Date().addingTimeInterval(60.0)
    while !done && Date() < deadline {
        RunLoop.main.run(mode: .default, before: Date(timeIntervalSinceNow: 0.002))
    }
    if !done {
        fputs("ERROR: async benchmark timed out\n", stderr)
        exit(1)
    }
    if let err = capturedError {
        fputs("ERROR: async benchmark failed: \(err)\n", stderr)
        exit(1)
    }
    return resultUs
}

// MARK: - Test Contexts & Fixtures
let ctxAntigravity = ActiveAppContext(
    appName: "Antigravity",
    bundleId: "com.google.antigravity",
    category: "AI Assistant",
    windowTitle: "Svaram — SmartPromptBuilder.swift",
    documentName: "Services/SmartPromptBuilder.swift",
    selectedText: "public static func buildSystemInstruction",
    surroundingText: "func parseResponse(rawText: String)"
)
let ctxCursor = ActiveAppContext(
    appName: "Cursor",
    bundleId: "com.todesktop.230313mzl4w4u92",
    category: "Code / IDE",
    windowTitle: "GeminiService.swift — svaram"
)
let ctxSlack = ActiveAppContext(
    appName: "Slack",
    bundleId: "com.tinyspeck.slackmacgap",
    category: "Messaging / Chat",
    windowTitle: "#engineering | Acme"
)
let ctxMail = ActiveAppContext(
    appName: "Mail",
    bundleId: "com.apple.mail",
    category: "Email",
    windowTitle: "Re: Q4 API Rollout"
)
let ctxChromeGmail = ActiveAppContext(
    appName: "Google Chrome",
    bundleId: "com.google.Chrome",
    category: "General",
    windowTitle: "Inbox (3) - Gmail",
    documentName: "mail/compose"
)
let ctxNotion = ActiveAppContext(
    appName: "Notion",
    bundleId: "notion.id",
    category: "Notes / Docs",
    windowTitle: "Sprint Retrospective"
)
let ctxChromeGeneral = ActiveAppContext(
    appName: "Google Chrome",
    bundleId: "com.google.Chrome",
    category: "General",
    windowTitle: "New Tab"
)

let dictTerms = ["Svaram", "Gemini 3.5 Flash-Lite", "SmartPromptBuilder"]

// MARK: - 1. Prompt Size / Prefill Token Footprint Across All Modes & Surfaces
let promptConfigs: [(key: String, mode: OutputMode, ctx: ActiveAppContext)] = [
    ("direct_verbatim", .direct, ctxAntigravity),
    ("smart_antigravity", .smartContextual, ctxAntigravity),
    ("smart_cursor", .smartContextual, ctxCursor),
    ("smart_slack", .smartContextual, ctxSlack),
    ("smart_mail", .smartContextual, ctxMail),
    ("smart_chrome_gmail", .smartContextual, ctxChromeGmail),
    ("smart_notion", .smartContextual, ctxNotion),
    ("smart_chrome_general", .smartContextual, ctxChromeGeneral),
    ("structured_prompt", .structuredPrompt, ctxAntigravity),
    ("polish", .polish, ctxAntigravity),
    ("key_points", .keyPoints, ctxNotion),
    ("formal", .formal, ctxMail),
    ("short", .short, ctxSlack),
    ("long", .long, ctxNotion)
]

var promptChars: [String: Int] = [:]
var promptEstTokens: [String: Int] = [:]
for cfg in promptConfigs {
    let sys = SmartPromptBuilder.buildSystemInstruction(
        mode: cfg.mode,
        skipPolishing: (cfg.mode == .direct),
        appContext: cfg.ctx,
        dictionaryTerms: dictTerms,
        customInstruction: "",
        includeCursorContext: true,
        enableDynamicPersona: true
    )
    precondition(!sys.isEmpty, "System instruction must never be empty for \(cfg.key)")
    promptChars[cfg.key] = sys.count
    promptEstTokens[cfg.key] = (sys.count + 3) / 4
}

// MARK: - 2. CPU & Pipeline Latency Measurements (µs/op)
var latenciesUs: [String: Double] = [:]

latenciesUs["prompt_build_smart_all_surfaces"] = measureUs(warmup: 5, iterations: 200) {
    for ctx in [ctxAntigravity, ctxCursor, ctxSlack, ctxMail, ctxNotion, ctxChromeGeneral] {
        _ = SmartPromptBuilder.buildSystemInstruction(
            mode: .smartContextual,
            skipPolishing: false,
            appContext: ctx,
            dictionaryTerms: dictTerms,
            includeCursorContext: true,
            enableDynamicPersona: true
        )
    }
}

latenciesUs["prompt_build_named_modes"] = measureUs(warmup: 5, iterations: 200) {
    for mode in OutputMode.allCases where mode != .smartContextual {
        _ = SmartPromptBuilder.buildSystemInstruction(
            mode: mode,
            skipPolishing: (mode == .direct),
            appContext: ctxAntigravity,
            dictionaryTerms: dictTerms,
            includeCursorContext: true,
            enableDynamicPersona: true
        )
    }
}

let validJSONSample = #"{"original_transcript":"audit auth handler","decision":"Debug Brief","formatted_text":"Symptom: Token check skipped.\n\nConstraints: Keep tests green."}"#
let starredJSONSample = #"{"original_transcript":"plan release","decision":"Structured Prompt","formatted_text":"Role: Work as Reviewer.\n\nObjective: Ship release."}"#
let truncatedJSONSample = #"{"original_transcript":"fix race condition","decision":"Debug Brief","formatted_text":"Symptom: State race in AppState\nLine 2"#
let bracketFallbackSample = "[DECISION: Agent Directive]\nRename buildResult to resolveActionIcon."

latenciesUs["parser_and_sanitizer"] = measureUs(warmup: 10, iterations: 250) {
    let a = SmartPromptBuilder.parseResponse(rawText: validJSONSample, appName: "Antigravity", fallbackMode: .smartContextual)
    let b = SmartPromptBuilder.parseResponse(rawText: starredJSONSample, appName: "Cursor", fallbackMode: .smartContextual)
    let c = SmartPromptBuilder.parseResponse(rawText: truncatedJSONSample, appName: "Antigravity", fallbackMode: .smartContextual)
    let d = SmartPromptBuilder.parseResponse(rawText: bracketFallbackSample, appName: "Antigravity", fallbackMode: .smartContextual)
    _ = SmartPromptBuilder.stripJSONArtifactsIfNeeded(a.structuredOutput)
    _ = SmartPromptBuilder.sanitizeOutput(b.structuredOutput)
    precondition(c.structuredOutput == "Symptom: State race in AppState\nLine 2")
    precondition(!d.displayStatus.contains("Pasted!"))
}

let wav3s = makeSyntheticWAV(durationSeconds: 3.0)
let wav30s = makeSyntheticWAV(durationSeconds: 30.0)

latenciesUs["audio_vad_and_padding_30s"] = measureUs(warmup: 2, iterations: 25) {
    let padded = AudioCaptureService.appendTrailingSilence(to: wav30s, seconds: 0.25)
    let audible = AudioCaptureService.hasAudibleSpeech(in: padded)
    precondition(audible, "Synthetic 440Hz WAV must pass VAD check")
}

// MARK: - 3. Mocked End-to-End GeminiService Pipelines
let urlConfig = URLSessionConfiguration.ephemeral
urlConfig.protocolClasses = [BenchMockURLProtocol.self]
let mockSession = URLSession(configuration: urlConfig)
let mockGemini = GeminiService(session: mockSession)

latenciesUs["pipeline_process_audio_direct"] = measureAsyncUs(warmup: 3, iterations: 30) {
    BenchMockURLProtocol.setResponseText("Checking how fast transcription runs.")
    let res = try await mockGemini.processAudio(
        wavData: wav3s,
        apiKey: "AIzaBenchKey",
        mode: .direct,
        skipPolishing: true,
        appContext: ctxCursor,
        dictionaryTerms: dictTerms,
        includeCursorContext: true,
        enableDynamicPersona: true
    )
    precondition(res.structuredOutput == "Checking how fast transcription runs.")
}

latenciesUs["pipeline_process_audio_smart_ide"] = measureAsyncUs(warmup: 3, iterations: 30) {
    BenchMockURLProtocol.setResponseText(validJSONSample)
    let res = try await mockGemini.processAudio(
        wavData: wav3s,
        apiKey: "AIzaBenchKey",
        mode: .smartContextual,
        skipPolishing: false,
        appContext: ctxAntigravity,
        dictionaryTerms: dictTerms,
        includeCursorContext: true,
        enableDynamicPersona: true
    )
    precondition(res.actionTag == "Debug Brief")
}

latenciesUs["pipeline_process_audio_smart_slack"] = measureAsyncUs(warmup: 3, iterations: 30) {
    BenchMockURLProtocol.setResponseText(#"{"original_transcript":"hey team shipping at four","decision":"Chat Message","formatted_text":"Hey team, shipping at 4pm."}"#)
    let res = try await mockGemini.processAudio(
        wavData: wav3s,
        apiKey: "AIzaBenchKey",
        mode: .smartContextual,
        skipPolishing: false,
        appContext: ctxSlack,
        dictionaryTerms: dictTerms,
        includeCursorContext: true,
        enableDynamicPersona: true
    )
    precondition(res.displayStatus == "💬 Slack • Chat Message")
}

latenciesUs["pipeline_smart_transform_text"] = measureAsyncUs(warmup: 3, iterations: 40) {
    BenchMockURLProtocol.setResponseText(#"{"original_transcript":"where is calculateCost","decision":"Clean Question","formatted_text":"Where is calculateCost defined?"}"#)
    let res = try await mockGemini.smartTransformText(
        sourceText: "where is calculateCost",
        apiKey: "AIzaBenchKey",
        appContext: ctxAntigravity,
        dictionaryTerms: dictTerms,
        includeCursorContext: true,
        enableDynamicPersona: true
    )
    precondition(res.transformedText == "Where is calculateCost defined?")
}

latenciesUs["pipeline_transform_all_6_rewrite_modes"] = measureAsyncUs(warmup: 2, iterations: 10) {
    BenchMockURLProtocol.setResponseText("Clean formatted text.")
    let rewriteModes: [OutputMode] = [.structuredPrompt, .polish, .keyPoints, .formal, .short, .long]
    for mode in rewriteModes {
        let out = try await mockGemini.transformText(
            sourceText: "refactor the retry guard before deploy",
            apiKey: "AIzaBenchKey",
            targetMode: mode,
            appContext: ctxAntigravity,
            dictionaryTerms: dictTerms,
            includeCursorContext: true,
            enableDynamicPersona: true
        )
        precondition(!out.isEmpty)
    }
}

// MARK: - 4. Isolated AppState History & Search Operations
latenciesUs["appstate_history_200_and_search"] = measureAsyncUs(warmup: 1, iterations: 10) {
    let suite = "com.deepakganapathi.svaram.bench.\(UUID().uuidString)"
    let dir = FileManager.default.temporaryDirectory.appendingPathComponent("svaram_bench_\(UUID().uuidString)", isDirectory: true)
    let defaults = UserDefaults(suiteName: suite)!
    defer {
        defaults.removePersistentDomain(forName: suite)
        try? FileManager.default.removeItem(at: dir)
    }

    let state = AppState(
        defaults: defaults,
        storageDirectory: dir,
        enableSystemMonitors: false,
        useKeychain: false,
        geminiService: mockGemini
    )
    state.clearHistory()
    for i in 0..<200 {
        let rec = DictationRecord(
            durationSeconds: 8.0,
            activeMode: .smartContextual,
            modelId: GeminiService.transcriptionModelId,
            targetAppName: (i % 2 == 0) ? "Antigravity" : "Slack",
            originalTranscript: "benchmark speech \(i)",
            structuredOutput: "Benchmark output \(i)",
            latencyMs: 180
        )
        state.prependHistory(rec)
    }
    state.historySearchQuery = "Slack"
    precondition(state.filteredHistory.count == 100)
    state.historySearchQuery = ""
    state.flushStorageForTesting()
}

// MARK: - Emit Result JSON
let report: [String: Any] = [
    "prompt_chars": promptChars,
    "prompt_est_tokens": promptEstTokens,
    "latency_us": latenciesUs
]

if CommandLine.arguments.contains("--json") {
    let data = try! JSONSerialization.data(withJSONObject: report, options: [.sortedKeys])
    print(String(data: data, encoding: .utf8)!)
} else {
    print("=== Svaram Parity & Latency Benchmark ===")
    print("Prompt Chars (Est Tokens):")
    for k in promptChars.keys.sorted() {
        print("  - \(k): \(promptChars[k]!) chars (~\(promptEstTokens[k]!) tokens)")
    }
    print("Latency (us/op):")
    for k in latenciesUs.keys.sorted() {
        print(String(format: "  - %@: %.2f us (%.3f ms)", k, latenciesUs[k]!, latenciesUs[k]! / 1000.0))
    }
}
