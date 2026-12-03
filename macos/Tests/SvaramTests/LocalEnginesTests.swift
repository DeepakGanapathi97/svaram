import Foundation
import CryptoKit
import Testing
import SvaramCore

private final class MockAppleSpeechProvider: AppleSpeechProviding, @unchecked Sendable {
    var statusToReturn: AppleSpeechStatus = .availableInstalled
    var localesToReturn: [(id: String, name: String)] = [
        ("en-IN", "English (India)"),
        ("hi-IN", "Hindi (India)")
    ]
    var transcriptToReturn: String = "uh we need to to check kubernetes deployment today"
    var recordedLocales: [String] = []
    var downloadedLocales: [String] = []

    func availabilityStatus(for localeIdentifier: String) async -> AppleSpeechStatus {
        statusToReturn
    }

    func supportedLocales() async -> [(id: String, name: String)] {
        localesToReturn
    }

    func downloadLocaleAssets(localeIdentifier: String, onProgress: @escaping @Sendable (Double) -> Void) async throws {
        downloadedLocales.append(localeIdentifier)
        onProgress(0.5)
        onProgress(1.0)
        statusToReturn = .availableInstalled
    }

    func transcribe(wavData: Data, localeIdentifier: String) async throws -> String {
        recordedLocales.append(localeIdentifier)
        return transcriptToReturn
    }
}

private final class MockAppleIntelligenceProvider: AppleIntelligenceProviding, @unchecked Sendable {
    var statusToReturn: AppleIntelligenceStatus = .available
    var formattedOutputToReturn: (String, String) = ("Check Kubernetes deployment today.", "Agent Directive")
    var receivedInputs: [(source: String, mode: OutputMode)] = []

    func availabilityStatus() -> AppleIntelligenceStatus {
        statusToReturn
    }

    func formatText(
        sourceText: String,
        targetMode: OutputMode,
        customSystemInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: [String]
    ) async throws -> (formattedText: String, actionTag: String) {
        receivedInputs.append((sourceText, targetMode))
        return formattedOutputToReturn
    }
}

private final class MockLocalEngineSupervisor: LocalEngineProviding, @unchecked Sendable {
    var isEngineBinaryAvailable: Bool = true
    var isLocalLLMExecutableAvailable: Bool = true
    var speechResult: LocalAudioSpeechResult = LocalAudioSpeechResult(
        transcript: "erm local parakeet transcript",
        detectedLanguage: "en",
        providerLabel: "Open Source (METAL)"
    )
    var llmOutput: (String, String) = ("Polished by local GGUF model.", "Polished Speech")
    var updatedTimeouts: [EngineUnloadTimeout] = []

    func transcribeAudio(
        wavData: Data,
        modelPath: String,
        vadModelPath: String?,
        language: String?
    ) async throws -> LocalAudioSpeechResult {
        speechResult
    }

    func formatWithLocalLLM(
        sourceText: String,
        modelPath: String,
        targetMode: OutputMode,
        customSystemInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: [String]
    ) async throws -> (formattedText: String, actionTag: String) {
        llmOutput
    }

    func updateUnloadTimeout(_ timeout: EngineUnloadTimeout) async {
        updatedTimeouts.append(timeout)
    }

    func unloadImmediately() async {}
}

private final class MockOllamaProvider: OllamaFormattingProviding, @unchecked Sendable {
    func listModels(baseURL: String) async throws -> [String] {
        ["qwen2.5:1.5b", "llama3.2:3b"]
    }

    func formatText(
        sourceText: String,
        baseURL: String,
        modelName: String,
        targetMode: OutputMode,
        customSystemInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: [String]
    ) async throws -> (formattedText: String, actionTag: String) {
        ("Formatted by Ollama \(modelName): \(sourceText)", targetMode.title)
    }
}

private final class LocalDownloadMockURLProtocol: BaseMockURLProtocol, @unchecked Sendable {
    private static let sharedStore = MockProtocolStore()
    override class var store: MockProtocolStore { sharedStore }

    static func reset(handler: @escaping @Sendable (URLRequest) throws -> (Int, Data)) {
        sharedStore.reset(contentType: "application/octet-stream") { _, req in
            let (status, data) = try handler(req)
            return (delay: 0.0, status: status, data: data)
        }
    }

    static func recordedRequests() -> [RecordedHTTPRequest] {
        sharedStore.recordedRequests()
    }
}

private final class OfflineGeminiMockURLProtocol: BaseMockURLProtocol, @unchecked Sendable {
    private static let sharedStore = MockProtocolStore()
    override class var store: MockProtocolStore { sharedStore }

    static func reset(handler: @escaping @Sendable (URLRequest) throws -> (Int, Data)) {
        sharedStore.reset(contentType: "application/json") { _, req in
            let (status, data) = try handler(req)
            return (delay: 0.0, status: status, data: data)
        }
    }

    static func recordedRequests() -> [RecordedHTTPRequest] {
        sharedStore.recordedRequests()
    }
}

private func makeOfflineGeminiService() -> GeminiService {
    let config = URLSessionConfiguration.ephemeral
    config.protocolClasses = [OfflineGeminiMockURLProtocol.self]
    return GeminiService(session: URLSession(configuration: config))
}

private final class OllamaMockURLProtocol: BaseMockURLProtocol, @unchecked Sendable {
    private static let sharedStore = MockProtocolStore()
    override class var store: MockProtocolStore { sharedStore }

    static func reset(handler: @escaping @Sendable (URLRequest) throws -> (Int, Data)) {
        sharedStore.reset(contentType: "application/json") { _, req in
            let (status, data) = try handler(req)
            return (delay: 0.0, status: status, data: data)
        }
    }
}

private func makeSyntheticGGUF(architecture: String = "whisper") -> Data {
    var data = Data("GGUF".utf8)
    var version = UInt32(3).littleEndian
    withUnsafeBytes(of: &version) { data.append(contentsOf: $0) }
    var kvCount = UInt64(1).littleEndian
    var tensorCount = UInt64(0).littleEndian
    withUnsafeBytes(of: &tensorCount) { data.append(contentsOf: $0) }
    withUnsafeBytes(of: &kvCount) { data.append(contentsOf: $0) }

    data.append(Data("general.architecture".utf8))
    var strType = UInt32(8).littleEndian
    var archLen = UInt64(architecture.utf8.count).littleEndian
    withUnsafeBytes(of: &strType) { data.append(contentsOf: $0) }
    withUnsafeBytes(of: &archLen) { data.append(contentsOf: $0) }
    data.append(Data(architecture.utf8))
    return data
}

private func sha256Hex(of data: Data) -> String {
    SHA256.hash(data: data).map { String(format: "%02x", $0) }.joined()
}

@Suite("Local Engines, Apple Speech, Apple Intelligence & GGUF Store", .serialized)
struct LocalEnginesTests {
    @Test("DeterministicTextCleaner removes fillers, collapses stutters, and matches dictionary terms")
    func deterministicCleanupAndSoundexMatching() {
        let cleaned = DeterministicTextCleaner.clean(
            "uh we should we should deploy the kubernete service to production um soon",
            dictionaryTerms: ["Kubernetes", "Svaram"]
        )
        #expect(cleaned == "we should deploy the Kubernetes service to production soon")

        let shortSafe = DeterministicTextCleaner.clean("run it now", dictionaryTerms: ["Kubernetes", "Runbook"])
        #expect(shortSafe == "run it now")
    }

    @Test("OpenSourceModelCatalog integrity, HuggingFace URLs, and fallback mirrors")
    func catalogIntegrity() {
        let curated = OpenSourceModelCatalog.defaultCatalog(showAll: false)
        let extended = OpenSourceModelCatalog.defaultCatalog(showAll: true)
        #expect(extended.count > curated.count)
        #expect(curated.contains(where: { $0.id == OpenSourceModelCatalog.sileroVadId }))
        #expect(curated.contains(where: { $0.role == .asr }))
        #expect(curated.contains(where: { $0.role == .llm }))

        for entry in extended {
            #expect(entry.huggingFaceURL != nil)
            #expect(entry.sha256.count == 64)
            if entry.repository.hasPrefix("handy-computer/") {
                #expect(entry.mirrorFallbackURL?.host == "blob.handy.computer")
            }
        }
    }

    @Test("AudioCodec converts 16kHz PCM WAV into Float32 samples and AVAudioPCMBuffer")
    func audioCodecFloatConversion() {
        let wav = makeSyntheticWAV(samples: [0, 16384, -16384, 32767])
        let samples = AudioCodec.pcmFloat32Samples(from: wav)
        #expect(samples?.count == 4)
        #expect(abs((samples?[1] ?? 0) - 0.5) < 0.001)
        #expect(abs((samples?[2] ?? 0) + 0.5) < 0.001)

        let buf = AudioCodec.pcmBuffer(from: wav)
        #expect(buf?.frameLength == 4)
        #expect(buf?.format.sampleRate == 16000)
    }

    @Test("LocalModelStore downloads with HF fallback to R2 mirror, verifies SHA-256, and imports custom GGUF")
    func modelStoreDownloadVerifyAndImport() async throws {
        let dir = FileManager.default.temporaryDirectory
            .appendingPathComponent("svaram_model_store_\(UUID().uuidString)", isDirectory: true)
        defer { try? FileManager.default.removeItem(at: dir) }

        let ggufBytes = makeSyntheticGGUF(architecture: "parakeet")
        let expectedSHA = sha256Hex(of: ggufBytes)
        let entry = LocalModelEntry(
            id: "test-parakeet",
            name: "Test Parakeet",
            description: "Synthetic GGUF fixture",
            repository: "handy-computer/test-repo-gguf",
            revision: "abc123",
            filename: "test-parakeet.gguf",
            sizeBytes: Int64(ggufBytes.count),
            sha256: expectedSHA,
            role: .asr,
            family: "parakeet",
            parameters: "1M",
            quantization: "Q8_0",
            languages: ["en"],
            curated: true
        )

        let config = URLSessionConfiguration.ephemeral
        config.protocolClasses = [LocalDownloadMockURLProtocol.self]
        let store = LocalModelStore(
            storageDirectory: dir,
            discoverHuggingFaceCache: false,
            session: URLSession(configuration: config)
        )

        LocalDownloadMockURLProtocol.reset { req in
            if req.url?.host == "huggingface.co" {
                return (503, Data())
            }
            return (200, ggufBytes)
        }

        let downloadedURL = try await store.downloadModel(entry) { _ in }
        #expect(FileManager.default.fileExists(atPath: downloadedURL.path))
        let recordedHosts = LocalDownloadMockURLProtocol.recordedRequests().compactMap { URL(string: $0.url)?.host }
        #expect(recordedHosts == ["huggingface.co", "blob.handy.computer"])

        // Corrupted SHA must fail and refuse partial overwrite
        let badEntry = LocalModelEntry(
            id: "bad-model",
            name: "Bad Model",
            description: "Mismatched SHA",
            repository: "handy-computer/bad-repo-gguf",
            revision: "abc123",
            filename: "bad-model.gguf",
            sizeBytes: Int64(ggufBytes.count),
            sha256: String(repeating: "0", count: 64),
            role: .asr,
            family: "whisper",
            parameters: "1M",
            quantization: "Q8_0",
            languages: ["en"],
            curated: true
        )
        LocalDownloadMockURLProtocol.reset { _ in (200, ggufBytes) }
        await #expect(throws: LocalModelStoreError.self) {
            _ = try await store.downloadModel(badEntry) { _ in }
        }

        // Custom GGUF import + validation
        let customSource = dir.appendingPathComponent("external-custom.gguf")
        try makeSyntheticGGUF(architecture: "qwen3_asr").write(to: customSource)
        let imported = try store.importCustomModel(from: customSource, role: .asr)
        #expect(imported.isCustom)
        #expect(imported.family == "qwen3_asr")
        #expect(store.downloadedPath(forModelId: imported.id) != nil)

        try store.deleteModel(imported)
        #expect(store.downloadedPath(forModelId: imported.id) == nil)
    }

    @Test("OllamaFormatterService rejects non-localhost URLs and strips reasoning tags")
    func ollamaLoopbackGuardAndThinkStrip() async throws {
        let config = URLSessionConfiguration.ephemeral
        config.protocolClasses = [OllamaMockURLProtocol.self]
        let service = OllamaFormatterService(session: URLSession(configuration: config))

        await #expect(throws: AppleIntelligenceError.self) {
            _ = try await service.listModels(baseURL: "https://example.com:11434")
        }

        OllamaMockURLProtocol.reset { _ in
            let payload: [String: Any] = [
                "message": [
                    "content": "<think>internal chain of thought</think>\n{\"original_transcript\":\"deploy now\",\"decision\":\"Agent Directive\",\"formatted_text\":\"Deploy the release build now.\"}"
                ]
            ]
            return (200, try! JSONSerialization.data(withJSONObject: payload))
        }

        let formatted = try await service.formatText(
            sourceText: "deploy now",
            baseURL: "http://127.0.0.1:11434",
            modelName: "qwen2.5:1.5b",
            targetMode: .smartContextual,
            customSystemInstruction: "",
            appContext: .studio,
            dictionaryTerms: []
        )
        #expect(formatted.formattedText == "Deploy the release build now.")
        #expect(formatted.actionTag == "Agent Directive")
        #expect(!formatted.formattedText.contains("think"))
    }

    @Test("AppState routes Apple Speech + Apple Intelligence offline without Gemini API key")
    @MainActor
    func appleSpeechAndAppleIntelligenceOfflinePipeline() async throws {
        let suite = "com.deepakganapathi.svaram.test.apple.\(UUID().uuidString)"
        let defaults = UserDefaults(suiteName: suite)!
        defaults.removePersistentDomain(forName: suite)
        let storageDir = FileManager.default.temporaryDirectory
            .appendingPathComponent("svaram_apple_test_\(UUID().uuidString)", isDirectory: true)
        defer {
            defaults.removePersistentDomain(forName: suite)
            try? FileManager.default.removeItem(at: storageDir)
        }

        let speech = MockAppleSpeechProvider()
        let intelligence = MockAppleIntelligenceProvider()
        let localSup = MockLocalEngineSupervisor()
        let ollama = MockOllamaProvider()
        OfflineGeminiMockURLProtocol.reset { _ in (500, Data()) }

        let state = AppState(
            defaults: defaults,
            storageDirectory: storageDir,
            enableSystemMonitors: false,
            useKeychain: false,
            geminiService: makeOfflineGeminiService(),
            appleSpeechService: speech,
            appleIntelligenceService: intelligence,
            localEngineSupervisor: localSup,
            ollamaService: ollama,
            localModelStore: LocalModelStore(storageDirectory: storageDir, discoverHuggingFaceCache: false)
        )
        // Switching engines automatically synchronizes formatterSource and ignores any stored Gemini key when Apple is selected.
        state.apiKey = "AIzaTestSavedButShouldNotBeCalled1234567"
        state.transcriptionSource = .geminiCloud
        #expect(state.formatterSource == .gemini)
        state.transcriptionSource = .appleSpeech
        #expect(state.formatterSource == .appleIntelligence)
        state.appleSpeechStatus = .availableInstalled
        state.appleIntelligenceStatus = .available
        state.dictionaryTerms = ["Kubernetes"]
        state.selectedMode = .smartContextual
        state.autoPasteIntoActiveApp = false

        #expect(state.hasReadyEngine)
        #expect(!state.needsGeminiKeyForSpeech)
        #expect(!state.needsGeminiKeyForFormatting)

        let wav = makeSyntheticWAV(samples: Array(repeating: 1500, count: 16000))
        let capture = AudioCaptureResult(wavData: wav, duration: 1.0, hasDetectedSpeech: true, peakPower: -6, averagePower: -18)
        state.processCapturedAudio(capture, target: .studio)

        await waitUntil(timeout: 2.0) { !state.isProcessingDictation && state.history.count == 1 }
        #expect(state.history.first?.originalTranscript == "we need to check Kubernetes deployment today")
        #expect(state.history.first?.displayedText == "Check Kubernetes deployment today.")
        #expect(speech.recordedLocales == ["en-IN"])
        #expect(intelligence.receivedInputs.first?.source == "we need to check Kubernetes deployment today")
        #expect(OfflineGeminiMockURLProtocol.recordedRequests().isEmpty)

        // Legacy persisted formatter=gemini alongside source=apple_speech must self-heal to Apple Intelligence on launch.
        defaults.set("gemini", forKey: PreferencesKeys.formatterSource)
        let healedState = AppState(
            defaults: defaults,
            storageDirectory: storageDir,
            enableSystemMonitors: false,
            useKeychain: false,
            geminiService: makeOfflineGeminiService(),
            appleSpeechService: speech,
            appleIntelligenceService: intelligence,
            localEngineSupervisor: localSup,
            ollamaService: ollama,
            localModelStore: LocalModelStore(storageDirectory: storageDir, discoverHuggingFaceCache: false)
        )
        #expect(healedState.transcriptionSource == .appleSpeech)
        #expect(healedState.formatterSource == .appleIntelligence)

        // Rewrite existing transcript card completely offline via Apple Intelligence
        let recId = try #require(state.history.first?.id)
        state.selectOrGenerateVariant(for: recId, mode: .formal)
        await waitUntil(timeout: 2.0) { state.history.first?.variants[OutputMode.formal.rawValue] != nil }
        #expect(state.history.first?.variants[OutputMode.formal.rawValue] == "Check Kubernetes deployment today.")
        #expect(OfflineGeminiMockURLProtocol.recordedRequests().isEmpty)

        // Verify Apple Speech voice asset download transition
        speech.statusToReturn = .needsAssetDownload("Hindi (India)")
        state.appleSpeechLocale = "hi-IN"
        await waitUntil(timeout: 1.0) {
            if case .needsAssetDownload = state.appleSpeechStatus { return true }
            return false
        }
        state.downloadSelectedAppleSpeechVoice()
        await waitUntil(timeout: 1.0) { state.appleSpeechStatus.isReady }
        #expect(speech.downloadedLocales == ["hi-IN"])
    }

    @Test("AppState routes open-source GGUF speech + local LLM when downloaded, and persists selections")
    @MainActor
    func localOpenSourceModelsEndToEndAndPersistence() async throws {
        let suite = "com.deepakganapathi.svaram.test.localgguf.\(UUID().uuidString)"
        let defaults = UserDefaults(suiteName: suite)!
        defaults.removePersistentDomain(forName: suite)
        let storageDir = FileManager.default.temporaryDirectory
            .appendingPathComponent("svaram_gguf_test_\(UUID().uuidString)", isDirectory: true)
        defer {
            defaults.removePersistentDomain(forName: suite)
            try? FileManager.default.removeItem(at: storageDir)
        }

        let asrSrc = storageDir.appendingPathComponent("custom-asr.gguf")
        let llmSrc = storageDir.appendingPathComponent("custom-llm.gguf")
        try FileManager.default.createDirectory(at: storageDir, withIntermediateDirectories: true)
        try makeSyntheticGGUF(architecture: "parakeet").write(to: asrSrc)
        try makeSyntheticGGUF(architecture: "llama").write(to: llmSrc)

        let store = LocalModelStore(storageDirectory: storageDir, discoverHuggingFaceCache: false)
        let speech = MockAppleSpeechProvider()
        let intelligence = MockAppleIntelligenceProvider()
        let localSup = MockLocalEngineSupervisor()
        let state = AppState(
            defaults: defaults,
            storageDirectory: storageDir,
            enableSystemMonitors: false,
            useKeychain: false,
            geminiService: makeOfflineGeminiService(),
            appleSpeechService: speech,
            appleIntelligenceService: intelligence,
            localEngineSupervisor: localSup,
            ollamaService: MockOllamaProvider(),
            localModelStore: store
        )

        // Open Source works in Smart/Polish modes even with ONLY a downloaded speech model (fallback cleanup),
        // then upgrades seamlessly once a local formatting GGUF is imported.
        #expect(!state.hasReadyEngine)
        _ = try state.importCustomGgufModel(from: asrSrc, role: .asr)
        #expect(state.transcriptionSource == .localOpenSource)
        #expect(state.formatterSource == .localLLM)
        state.selectedMode = .smartContextual
        state.autoPasteIntoActiveApp = false
        #expect(state.hasReadyEngine)

        let firstCapture = AudioCaptureResult(
            wavData: makeSyntheticWAV(samples: Array(repeating: 1500, count: 16000)),
            duration: 1.0,
            hasDetectedSpeech: true,
            peakPower: -6,
            averagePower: -18
        )
        state.processCapturedAudio(firstCapture, target: .studio)
        await waitUntil(timeout: 2.0) { !state.isProcessingDictation && state.history.count == 1 }
        #expect(state.history.first?.displayedText == "local parakeet transcript")
        #expect(OfflineGeminiMockURLProtocol.recordedRequests().isEmpty)

        _ = try state.importCustomGgufModel(from: llmSrc, role: .llm)
        state.selectedMode = .polish

        let capture = AudioCaptureResult(
            wavData: makeSyntheticWAV(samples: Array(repeating: 1500, count: 16000)),
            duration: 1.0,
            hasDetectedSpeech: true,
            peakPower: -6,
            averagePower: -18
        )
        state.processCapturedAudio(capture, target: .studio)
        await waitUntil(timeout: 2.0) { !state.isProcessingDictation && state.history.count == 2 }

        #expect(state.history.first?.originalTranscript == "local parakeet transcript")
        #expect(state.history.first?.displayedText == "Polished by local GGUF model.")

        // Re-instantiate AppState against the same UserDefaults + storageDir to verify persistence
        let reloaded = AppState(
            defaults: defaults,
            storageDirectory: storageDir,
            enableSystemMonitors: false,
            useKeychain: false,
            geminiService: makeOfflineGeminiService(),
            appleSpeechService: speech,
            appleIntelligenceService: intelligence,
            localEngineSupervisor: localSup,
            ollamaService: MockOllamaProvider(),
            localModelStore: LocalModelStore(storageDirectory: storageDir, discoverHuggingFaceCache: false)
        )
        #expect(reloaded.transcriptionSource == .localOpenSource)
        #expect(reloaded.formatterSource == .localLLM)
        #expect(reloaded.activeLocalAsrEntry != nil)
        #expect(reloaded.activeLocalLlmEntry != nil)
    }

    @Test("LocalEngineSupervisor worker binary reports missing-model error and unloads cleanly")
    func supervisorWorkerBinarySmokeCheck() async {
        guard LocalEngineSupervisor.shared.isEngineBinaryAvailable else {
            return
        }
        let supervisor = LocalEngineSupervisor()
        let wav = makeSyntheticWAV(samples: Array(repeating: 500, count: 8000))
        await #expect(throws: LocalEngineError.self) {
            _ = try await supervisor.transcribeAudio(
                wavData: wav,
                modelPath: "/nonexistent/missing-model.gguf",
                vadModelPath: nil,
                language: "en"
            )
        }
        await supervisor.unloadImmediately()
    }

    @Test("LocalTextPromptHelper omits unrelated saved vocabulary and strips hallucinated dumps")
    func localPromptHelperBlocksVocabularyLeak() {
        let terms = DictionaryStore.defaultTerms
        let promptsWithoutMatch = LocalTextPromptHelper.buildSystemAndUserPrompts(
            sourceText: "okay let's deploy today",
            targetMode: .structuredPrompt,
            customSystemInstruction: OutputMode.structuredPrompt.defaultSystemInstruction,
            appContext: .studio,
            dictionaryTerms: terms
        )
        #expect(!promptsWithoutMatch.systemPrompt.contains("Gemini 3.5 Flash-Lite"))
        #expect(!promptsWithoutMatch.systemPrompt.contains("Quick Dictation"))

        let promptsWithMatch = LocalTextPromptHelper.buildSystemAndUserPrompts(
            sourceText: "update svaram macos build",
            targetMode: .polish,
            customSystemInstruction: OutputMode.polish.defaultSystemInstruction,
            appContext: .studio,
            dictionaryTerms: terms
        )
        #expect(promptsWithMatch.systemPrompt.contains("Svaram"))
        #expect(promptsWithMatch.systemPrompt.contains("macOS"))
        #expect(!promptsWithMatch.systemPrompt.contains("Quick Dictation"))

        let leaked = """
        Objective: Deploy today.
        Requirements: Use Svaram, Gemini 3.5 Flash-Lite, Smart Contextual, Quick Dictation on macOS with Hinglish.
        Constraints: No prepone, lakh, crore.
        """
        let parsed = LocalTextPromptHelper.parseFormattedOutput(
            rawResponse: leaked,
            sourceText: "okay let's deploy today",
            targetMode: .structuredPrompt,
            appContext: .studio,
            customInstruction: OutputMode.structuredPrompt.defaultSystemInstruction,
            dictionaryTerms: terms
        )
        #expect(parsed.formattedText == "Objective: Deploy today.")
    }
}
