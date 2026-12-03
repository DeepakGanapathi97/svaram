import Foundation
import SvaramModels

public enum LocalEngineError: LocalizedError, Sendable {
    case helperBinaryMissing(String)
    case modelNotDownloaded(String)
    case workerFailed(String)
    case emptyTranscript

    public var errorDescription: String? {
        switch self {
        case .helperBinaryMissing(let name):
            return "Local engine binary '\(name)' was not found. Rebuild Svaram.app with build_app.sh."
        case .modelNotDownloaded(let name):
            return "Download open-source model '\(name)' in Preferences before using it."
        case .workerFailed(let detail):
            return detail
        case .emptyTranscript:
            return "Local speech model returned an empty transcript."
        }
    }
}

/// Abstract interface for isolated open-source GGUF speech and text inference workers.
public protocol LocalEngineProviding: Sendable {
    var isEngineBinaryAvailable: Bool { get }
    var isLocalLLMExecutableAvailable: Bool { get }

    func transcribeAudio(
        wavData: Data,
        modelPath: String,
        vadModelPath: String?,
        language: String?
    ) async throws -> LocalAudioSpeechResult

    func formatWithLocalLLM(
        sourceText: String,
        modelPath: String,
        targetMode: OutputMode,
        customSystemInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: [String]
    ) async throws -> (formattedText: String, actionTag: String)

    func updateUnloadTimeout(_ timeout: EngineUnloadTimeout) async
    func unloadImmediately() async
}

/// Supervises the isolated `svaram-engine` (`transcribe.cpp` + Silero VAD) child process
/// and isolated `llama-completion` (`llama.cpp`) runner in `Contents/Helpers/`.
/// Guarantees GPU-to-CPU automatic failover and immediate memory reclaim via `_exit(0)` on unload.
public actor LocalEngineSupervisor: LocalEngineProviding {
    public static let shared = LocalEngineSupervisor()

    private let customEngineBinaryPath: String?
    private let customLlamaBinaryPath: String?
    private var unloadTimeout: EngineUnloadTimeout = .minutes5
    private var idleUnloadTask: Task<Void, Never>?

    private var workerProcess: Process?
    private var stdinHandle: FileHandle?
    private var stdoutIterator: AsyncLineReader?
    private var forceCpuBackendForSession = false
    private var activeAsrModelPath: String?
    private var activeVadModelPath: String?

    public init(
        engineBinaryPath: String? = nil,
        llamaBinaryPath: String? = nil
    ) {
        self.customEngineBinaryPath = engineBinaryPath
        self.customLlamaBinaryPath = llamaBinaryPath
    }

    nonisolated public var isEngineBinaryAvailable: Bool {
        resolveEngineExecutableURL() != nil
    }

    nonisolated public var isLocalLLMExecutableAvailable: Bool {
        resolveLlamaExecutableURL() != nil
    }

    nonisolated func resolveEngineExecutableURL() -> URL? {
        if let customEngineBinaryPath, FileManager.default.isExecutableFile(atPath: customEngineBinaryPath) {
            return URL(fileURLWithPath: customEngineBinaryPath)
        }
        return Self.locateHelperExecutable(relativePath: "svaram-engine")
    }

    nonisolated func resolveLlamaExecutableURL() -> URL? {
        if let customLlamaBinaryPath, FileManager.default.isExecutableFile(atPath: customLlamaBinaryPath) {
            return URL(fileURLWithPath: customLlamaBinaryPath)
        }
        return Self.locateHelperExecutable(relativePath: "llama/llama-completion")
    }

    nonisolated private static func locateHelperExecutable(relativePath: String) -> URL? {
        let fm = FileManager.default
        var candidates: [URL] = [
            Bundle.main.bundleURL
                .appendingPathComponent("Contents/Helpers", isDirectory: true)
                .appendingPathComponent(relativePath),
            URL(fileURLWithPath: "/Applications/Svaram.app/Contents/Helpers", isDirectory: true)
                .appendingPathComponent(relativePath)
        ]

        // Development checkout fallback (`swift run` / `swift test`)
        let repoRoot = URL(fileURLWithPath: #filePath)
            .deletingLastPathComponent() // AI
            .deletingLastPathComponent() // Backend
            .deletingLastPathComponent() // Svaram
            .deletingLastPathComponent() // Sources
            .deletingLastPathComponent() // macos
            .deletingLastPathComponent() // repo root
        candidates.append(
            repoRoot
                .appendingPathComponent("engine/.build/runtime", isDirectory: true)
                .appendingPathComponent(relativePath)
        )

        for candidate in candidates where fm.isExecutableFile(atPath: candidate.path) {
            return candidate
        }
        return nil
    }

    public func updateUnloadTimeout(_ timeout: EngineUnloadTimeout) async {
        unloadTimeout = timeout
        scheduleIdleUnloadIfNeeded()
    }

    public func unloadImmediately() async {
        idleUnloadTask?.cancel()
        idleUnloadTask = nil
        await terminateWorkerGracefully()
    }

    public func transcribeAudio(
        wavData: Data,
        modelPath: String,
        vadModelPath: String?,
        language: String?
    ) async throws -> LocalAudioSpeechResult {
        idleUnloadTask?.cancel()
        idleUnloadTask = nil

        guard let engineURL = resolveEngineExecutableURL() else {
            throw LocalEngineError.helperBinaryMissing("svaram-engine")
        }
        guard FileManager.default.fileExists(atPath: modelPath) else {
            throw LocalEngineError.modelNotDownloaded(URL(fileURLWithPath: modelPath).deletingPathExtension().lastPathComponent)
        }

        let tempWavURL = FileManager.default.temporaryDirectory
            .appendingPathComponent("svaram_local_asr_\(UUID().uuidString).wav")
        try wavData.write(to: tempWavURL, options: .atomic)
        defer { try? FileManager.default.removeItem(at: tempWavURL) }

        do {
            return try await executeTranscriptionAttempt(
                engineURL: engineURL,
                wavURL: tempWavURL,
                modelPath: modelPath,
                vadModelPath: vadModelPath,
                language: language,
                backend: forceCpuBackendForSession ? "cpu" : "auto"
            )
        } catch let err as WorkerBackendRetryError {
            // Metal GPU watchdog / backend failure -> restart cleanly on CPU worker once.
            _ = err
            forceCpuBackendForSession = true
            killWorkerImmediately()
            return try await executeTranscriptionAttempt(
                engineURL: engineURL,
                wavURL: tempWavURL,
                modelPath: modelPath,
                vadModelPath: vadModelPath,
                language: language,
                backend: "cpu"
            )
        }
    }

    private func executeTranscriptionAttempt(
        engineURL: URL,
        wavURL: URL,
        modelPath: String,
        vadModelPath: String?,
        language: String?,
        backend: String
    ) async throws -> LocalAudioSpeechResult {
        try await ensureWorkerRunning(engineURL: engineURL)

        if let vadModelPath, FileManager.default.fileExists(atPath: vadModelPath), activeVadModelPath != vadModelPath {
            let vadResp = try await sendCommand(["cmd": "load_vad", "path": vadModelPath], timeoutSeconds: 30)
            if vadResp.ok {
                activeVadModelPath = vadModelPath
            }
        }

        if activeAsrModelPath != modelPath {
            let loadResp = try await sendCommand(
                ["cmd": "load_asr", "path": modelPath, "backend": backend],
                timeoutSeconds: 180
            )
            guard loadResp.ok else {
                let code = loadResp.code ?? -1
                let msg = loadResp.error ?? "Failed loading GGUF model"
                if backend == "auto" && code == 8 {
                    throw WorkerBackendRetryError(message: msg)
                }
                throw LocalEngineError.workerFailed(msg)
            }
            activeAsrModelPath = modelPath
        }

        var runPayload: [String: String] = [
            "cmd": "transcribe_wav",
            "wav_path": wavURL.path
        ]
        if let language, !language.isEmpty {
            runPayload["language"] = language
        }

        let runResp = try await sendCommand(runPayload, timeoutSeconds: 180)
        guard runResp.ok else {
            let code = runResp.code ?? -1
            let msg = runResp.error ?? "Local speech decoding failed"
            if backend == "auto" && code == 8 {
                throw WorkerBackendRetryError(message: msg)
            }
            throw LocalEngineError.workerFailed(msg)
        }

        let rawText = (runResp.text ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
        let detectedLang = runResp.language.flatMap { $0.isEmpty ? nil : $0 }
        let activeBackend = runResp.backend ?? backend
        guard !rawText.isEmpty else {
            throw LocalEngineError.emptyTranscript
        }

        scheduleIdleUnloadIfNeeded()
        return LocalAudioSpeechResult(
            transcript: rawText,
            detectedLanguage: detectedLang,
            providerLabel: "Open Source (\(activeBackend.uppercased()))"
        )
    }

    public func formatWithLocalLLM(
        sourceText: String,
        modelPath: String,
        targetMode: OutputMode,
        customSystemInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: [String]
    ) async throws -> (formattedText: String, actionTag: String) {
        let trimmed = sourceText.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return ("", targetMode.title) }
        if targetMode == .direct { return (trimmed, OutputMode.direct.title) }

        guard let llamaURL = resolveLlamaExecutableURL() else {
            throw LocalEngineError.helperBinaryMissing("llama-completion")
        }
        guard FileManager.default.fileExists(atPath: modelPath) else {
            throw LocalEngineError.modelNotDownloaded(URL(fileURLWithPath: modelPath).deletingPathExtension().lastPathComponent)
        }

        let prompts = LocalTextPromptHelper.buildSystemAndUserPrompts(
            sourceText: trimmed,
            targetMode: targetMode,
            customSystemInstruction: customSystemInstruction,
            appContext: appContext,
            dictionaryTerms: dictionaryTerms
        )
        let tmpDir = FileManager.default.temporaryDirectory
            .appendingPathComponent("svaram_llm_\(UUID().uuidString)", isDirectory: true)
        try FileManager.default.createDirectory(at: tmpDir, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: tmpDir) }

        let sysFile = tmpDir.appendingPathComponent("system.txt")
        let usrFile = tmpDir.appendingPathComponent("user.txt")
        try prompts.systemPrompt.write(to: sysFile, atomically: true, encoding: .utf8)
        try prompts.userPrompt.write(to: usrFile, atomically: true, encoding: .utf8)

        let rawOutput = try await Self.runLlamaCompletion(
            executableURL: llamaURL,
            modelPath: modelPath,
            systemPromptFile: sysFile,
            userPromptFile: usrFile
        )

        let parsed = LocalTextPromptHelper.parseFormattedOutput(
            rawResponse: rawOutput,
            sourceText: trimmed,
            targetMode: targetMode,
            appContext: appContext,
            customInstruction: customSystemInstruction,
            dictionaryTerms: dictionaryTerms
        )
        guard !parsed.formattedText.isEmpty else {
            throw LocalEngineError.workerFailed("Local language model returned empty output.")
        }
        return parsed
    }

    private static func runLlamaCompletion(
        executableURL: URL,
        modelPath: String,
        systemPromptFile: URL,
        userPromptFile: URL
    ) async throws -> String {
        try await Task.detached(priority: .userInitiated) {
            let process = Process()
            process.executableURL = executableURL
            process.arguments = [
                "-m", modelPath,
                "-sysf", systemPromptFile.path,
                "-f", userPromptFile.path,
                "-st",
                "--no-display-prompt",
                "--no-warmup",
                "--reasoning", "off",
                "--reasoning-budget", "0",
                "-n", "1024",
                "--temp", "0.2",
                "--log-disable"
            ]
            var env = ProcessInfo.processInfo.environment
            env["GGML_METAL_NO_RESIDENCY"] = "1"
            process.environment = env

            let stdoutPipe = Pipe()
            let stderrPipe = Pipe()
            process.standardInput = FileHandle.nullDevice
            process.standardOutput = stdoutPipe
            process.standardError = stderrPipe

            try process.run()
            let outputData = stdoutPipe.fileHandleForReading.readDataToEndOfFile()
            let errorData = stderrPipe.fileHandleForReading.readDataToEndOfFile()
            process.waitUntilExit()

            let output = String(data: outputData, encoding: .utf8)?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
            if process.terminationStatus != 0 && output.isEmpty {
                let errText = String(data: errorData, encoding: .utf8)?.trimmingCharacters(in: .whitespacesAndNewlines) ?? "exit code \(process.terminationStatus)"
                throw LocalEngineError.workerFailed("Local LLM failed: \(errText)")
            }
            return output
        }.value
    }

    // MARK: - Child Worker Management

    private func ensureWorkerRunning(engineURL: URL) async throws {
        if let proc = workerProcess, proc.isRunning, stdinHandle != nil, stdoutIterator != nil {
            return
        }
        killWorkerImmediately()

        let proc = Process()
        proc.executableURL = engineURL
        var env = ProcessInfo.processInfo.environment
        env["GGML_METAL_NO_RESIDENCY"] = "1"
        proc.environment = env

        let inPipe = Pipe()
        let outPipe = Pipe()
        let errPipe = Pipe()
        proc.standardInput = inPipe
        proc.standardOutput = outPipe
        proc.standardError = errPipe
        // Drain stderr continuously so C++ logs never block pipe buffers.
        errPipe.fileHandleForReading.readabilityHandler = { handle in
            _ = handle.availableData
        }

        try proc.run()
        self.workerProcess = proc
        self.stdinHandle = inPipe.fileHandleForWriting
        self.stdoutIterator = AsyncLineReader(fileHandle: outPipe.fileHandleForReading)
        self.activeAsrModelPath = nil
        self.activeVadModelPath = nil

        let ping = try await sendCommand(["cmd": "ping"], timeoutSeconds: 15)
        guard ping.ok else {
            killWorkerImmediately()
            throw LocalEngineError.workerFailed("svaram-engine failed handshake.")
        }
    }

    private func sendCommand(_ payload: [String: String], timeoutSeconds: TimeInterval) async throws -> WorkerResponse {
        guard let stdinHandle, let stdoutIterator, let proc = workerProcess, proc.isRunning else {
            throw LocalEngineError.workerFailed("Local inference worker is not running.")
        }
        let jsonData = try JSONEncoder().encode(payload)
        var lineData = jsonData
        lineData.append(0x0A)
        try stdinHandle.write(contentsOf: lineData)

        let reader = stdoutIterator
        return try await withThrowingTaskGroup(of: WorkerResponse.self) { group in
            group.addTask {
                guard let line = try await reader.readNextLine() else {
                    throw LocalEngineError.workerFailed("Local inference worker exited unexpectedly.")
                }
                guard let data = line.data(using: .utf8),
                      let parsed = try? JSONDecoder().decode(WorkerResponse.self, from: data) else {
                    throw LocalEngineError.workerFailed("Malformed response from local inference worker.")
                }
                return parsed
            }
            group.addTask {
                try await Task.sleep(nanoseconds: UInt64(timeoutSeconds * 1_000_000_000))
                throw WorkerBackendRetryError(message: "Local inference worker timed out after \(Int(timeoutSeconds))s.")
            }
            let first = try await group.next()!
            group.cancelAll()
            return first
        }
    }

    private func scheduleIdleUnloadIfNeeded() {
        idleUnloadTask?.cancel()
        idleUnloadTask = nil
        guard let delay = unloadTimeout.idleSeconds else { return }
        if delay <= 0 {
            Task { await self.unloadImmediately() }
            return
        }
        idleUnloadTask = Task { [weak self] in
            try? await Task.sleep(nanoseconds: UInt64(delay * 1_000_000_000))
            guard !Task.isCancelled else { return }
            await self?.unloadImmediately()
        }
    }

    private func terminateWorkerGracefully() async {
        guard let proc = workerProcess else { return }
        if proc.isRunning, let stdinHandle {
            if let data = "{\"cmd\":\"unload\"}\n".data(using: .utf8) {
                try? stdinHandle.write(contentsOf: data)
            }
            try? stdinHandle.close()
        }
        killWorkerImmediately()
    }

    private func killWorkerImmediately() {
        if let proc = workerProcess, proc.isRunning {
            proc.terminate()
        }
        try? stdinHandle?.close()
        workerProcess = nil
        stdinHandle = nil
        stdoutIterator = nil
        activeAsrModelPath = nil
        activeVadModelPath = nil
    }
}

private struct WorkerBackendRetryError: Error {
    let message: String
}

private struct WorkerResponse: Decodable, Sendable {
    let ok: Bool
    let code: Int?
    let error: String?
    let text: String?
    let language: String?
    let backend: String?
}

/// Safe line reader over a child process stdout FileHandle using non-blocking dispatch chunks.
private final class AsyncLineReader: @unchecked Sendable {
    private let handle: FileHandle
    private var buffer = Data()

    init(fileHandle: FileHandle) {
        self.handle = fileHandle
    }

    func readNextLine() async throws -> String? {
        try await Task.detached(priority: .userInitiated) {
            while true {
                try Task.checkCancellation()
                if let range = self.buffer.range(of: Data([0x0A])) {
                    let lineData = self.buffer.subdata(in: self.buffer.startIndex..<range.lowerBound)
                    self.buffer.removeSubrange(self.buffer.startIndex...range.lowerBound)
                    return String(data: lineData, encoding: .utf8)
                }
                let chunk = self.handle.availableData
                if chunk.isEmpty {
                    if self.buffer.isEmpty { return nil }
                    let tail = String(data: self.buffer, encoding: .utf8)
                    self.buffer.removeAll()
                    return tail
                }
                self.buffer.append(chunk)
            }
        }.value
    }
}
