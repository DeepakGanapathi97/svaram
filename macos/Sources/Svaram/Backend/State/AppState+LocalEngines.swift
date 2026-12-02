import Foundation
import SvaramModels
import SvaramStores
import SvaramAudio
import SvaramAI

extension AppState {
    // MARK: - Readiness & Active Engine Descriptions

    public func validateSpeechAndFormatterReadiness(for mode: OutputMode) throws {
        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)

        switch transcriptionSource {
        case .appleSpeech:
            if !appleSpeechStatus.isReady {
                if case .needsAssetDownload(let localeName) = appleSpeechStatus {
                    throw AppleSpeechError.missingLocaleAssets(localeName)
                }
                if case .downloading = appleSpeechStatus {
                    throw AppleSpeechError.unavailable("Apple Speech voice download is still in progress.")
                }
            }
        case .localOpenSource:
            guard localEngineSupervisor.isEngineBinaryAvailable else {
                throw LocalEngineError.helperBinaryMissing("svaram-engine")
            }
            guard resolvedLocalAsrEntry()?.localPath != nil else {
                throw LocalEngineError.modelNotDownloaded(activeLocalAsrDisplayName)
            }
        case .geminiCloud:
            if trimmedKey.isEmpty {
                throw GeminiServiceError.missingApiKey
            }
        }

        if mode != .direct {
            try validateFormatterReadiness()
        }
    }

    public func validateFormatterReadiness() throws {
        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        switch effectiveFormatterSource {
        case .appleIntelligence:
            if !appleIntelligenceStatus.isReady {
                throw AppleIntelligenceError.unavailable(appleIntelligenceStatus.statusText)
            }
        case .localLLM:
            // When Open Source speech is active without a separate formatting GGUF downloaded yet,
            // dictation cleanly uses deterministic text cleanup instead of blocking the user.
            return
        case .ollama:
            if ollamaModelName.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
                throw AppleIntelligenceError.unavailable("Choose an Ollama model in Preferences first.")
            }
        case .gemini:
            if trimmedKey.isEmpty {
                throw GeminiServiceError.missingApiKey
            }
        }
    }

    public var effectiveFormatterSource: FormatterSource {
        AppState.defaultFormatter(for: transcriptionSource, preferredLocalFormatter: formatterSource)
    }

    public var needsGeminiKeyForSpeech: Bool {
        transcriptionSource == .geminiCloud
    }

    public var needsGeminiKeyForFormatting: Bool {
        selectedMode != .direct && effectiveFormatterSource == .gemini
    }

    public var activeLocalAsrEntry: LocalModelEntry? {
        resolvedLocalAsrEntry()
    }

    public var activeLocalLlmEntry: LocalModelEntry? {
        resolvedLocalLlmEntry()
    }

    public var activeLocalAsrDisplayName: String {
        catalogModels.first(where: { $0.id == selectedLocalAsrModelId })?.name
            ?? OpenSourceModelCatalog.allCatalogEntries.first(where: { $0.id == selectedLocalAsrModelId })?.name
            ?? "Open Source Speech Model"
    }

    public var activeLocalLlmDisplayName: String {
        catalogModels.first(where: { $0.id == selectedLocalLlmModelId })?.name
            ?? OpenSourceModelCatalog.allCatalogEntries.first(where: { $0.id == selectedLocalLlmModelId })?.name
            ?? "Open Source LLM"
    }

    public var speechModelsInCatalog: [LocalModelEntry] {
        catalogModels.filter { $0.role == .asr || $0.role == .vad }
    }

    public var llmModelsInCatalog: [LocalModelEntry] {
        catalogModels.filter { $0.role == .llm }
    }

    public var downloadedSpeechModelsCount: Int {
        catalogModels.filter { $0.role == .asr && $0.isDownloaded }.count
    }

    public var activeRecordModelLabel: String {
        switch transcriptionSource {
        case .appleSpeech:
            return "apple-speech-\(appleSpeechLocale)"
        case .localOpenSource:
            return activeLocalAsrEntry?.name ?? selectedLocalAsrModelId
        case .geminiCloud:
            return effectiveModelId
        }
    }

    internal func resolvedLocalAsrEntry(modelIdOverride: String? = nil) -> LocalModelEntry? {
        let targetId = modelIdOverride ?? selectedLocalAsrModelId
        if let exact = catalogModels.first(where: { $0.id == targetId && $0.role == .asr && $0.isDownloaded }) {
            return exact
        }
        return catalogModels.first(where: { $0.role == .asr && $0.isDownloaded })
    }

    internal func resolvedLocalLlmEntry() -> LocalModelEntry? {
        if let exact = catalogModels.first(where: { $0.id == selectedLocalLlmModelId && $0.role == .llm && $0.isDownloaded }) {
            return exact
        }
        return catalogModels.first(where: { $0.role == .llm && $0.isDownloaded })
    }

    // MARK: - Refreshing Apple & Local Catalog Status

    public func refreshLocalEngineStatuses() {
        catalogModels = localModelStore.loadEntries(showAll: showAllCatalogModels)
        appleIntelligenceStatus = appleIntelligenceService.availabilityStatus()

        Task { @MainActor [weak self] in
            guard let self else { return }
            let locales = await self.appleSpeechService.supportedLocales()
            if !locales.isEmpty {
                self.appleSpeechLocales = locales
            }
            self.appleSpeechStatus = await self.appleSpeechService.availabilityStatus(for: self.appleSpeechLocale)
        }
    }

    public func refreshAppleSpeechStatus() {
        Task { @MainActor [weak self] in
            guard let self else { return }
            self.appleSpeechStatus = await self.appleSpeechService.availabilityStatus(for: self.appleSpeechLocale)
        }
    }

    public func downloadSelectedAppleSpeechVoice() {
        let localeId = appleSpeechLocale
        appleSpeechStatus = .downloading(0)
        Task { @MainActor [weak self] in
            guard let self else { return }
            let reportProgress: @Sendable (Double) -> Void = { [weak self] progress in
                Task { @MainActor [weak self] in
                    self?.appleSpeechStatus = .downloading(progress)
                }
            }
            do {
                try await self.appleSpeechService.downloadLocaleAssets(
                    localeIdentifier: localeId,
                    onProgress: reportProgress
                )
                self.appleSpeechStatus = await self.appleSpeechService.availabilityStatus(for: localeId)
            } catch {
                self.appleSpeechStatus = await self.appleSpeechService.availabilityStatus(for: localeId)
                self.pillState = .error(error.localizedDescription)
                self.schedulePillReset(after: 3.5)
            }
        }
    }

    public func refreshCatalogModels() {
        catalogModels = localModelStore.loadEntries(showAll: showAllCatalogModels)
    }

    public func startModelDownload(_ entry: LocalModelEntry) {
        activeModelDownloadTasks[entry.id]?.cancel()
        modelDownloadStates[entry.id] = .downloading(fraction: 0, downloadedBytes: 0, totalBytes: entry.sizeBytes)

        let task = Task { @MainActor [weak self] in
            guard let self else { return }
            defer { self.activeModelDownloadTasks[entry.id] = nil }
            let reportProgress: @Sendable (LocalModelDownloadProgress) -> Void = { [weak self] progress in
                Task { @MainActor [weak self] in
                    self?.modelDownloadStates[entry.id] = progress
                }
            }
            do {
                _ = try await self.localModelStore.downloadModel(entry, onProgress: reportProgress)
                self.modelDownloadStates[entry.id] = .idle
                self.refreshCatalogModels()
                if entry.role == .asr && !self.catalogModels.contains(where: { $0.id == self.selectedLocalAsrModelId && $0.isDownloaded }) {
                    self.selectedLocalAsrModelId = entry.id
                } else if entry.role == .llm && !self.catalogModels.contains(where: { $0.id == self.selectedLocalLlmModelId && $0.isDownloaded }) {
                    self.selectedLocalLlmModelId = entry.id
                }
            } catch is CancellationError {
                self.modelDownloadStates[entry.id] = .idle
            } catch {
                self.modelDownloadStates[entry.id] = .failed(error.localizedDescription)
            }
        }
        activeModelDownloadTasks[entry.id] = task
    }

    public func cancelModelDownload(_ modelId: String) {
        activeModelDownloadTasks[modelId]?.cancel()
        activeModelDownloadTasks[modelId] = nil
        modelDownloadStates[modelId] = .idle
    }

    public func deleteDownloadedModel(_ entry: LocalModelEntry) {
        cancelModelDownload(entry.id)
        try? localModelStore.deleteModel(entry)
        refreshCatalogModels()
    }

    public func importCustomGgufModel(from fileURL: URL, role: LocalModelRole) throws {
        let imported = try localModelStore.importCustomModel(from: fileURL, role: role)
        refreshCatalogModels()
        switch role {
        case .asr:
            selectedLocalAsrModelId = imported.id
            transcriptionSource = .localOpenSource
        case .llm:
            selectedLocalLlmModelId = imported.id
            transcriptionSource = .localOpenSource
            formatterSource = .localLLM
        case .vad:
            break
        }
    }

    public func selectLocalSpeechModel(_ modelId: String) {
        selectedLocalAsrModelId = modelId
        if catalogModels.first(where: { $0.id == modelId })?.isDownloaded == true {
            transcriptionSource = .localOpenSource
        }
    }

    public func selectLocalLlmModel(_ modelId: String) {
        selectedLocalLlmModelId = modelId
        if catalogModels.first(where: { $0.id == modelId })?.isDownloaded == true {
            transcriptionSource = .localOpenSource
            formatterSource = .localLLM
        }
    }

    public func refreshOllamaModels() {
        Task { @MainActor [weak self] in
            guard let self else { return }
            do {
                let models = try await self.ollamaService.listModels(baseURL: self.ollamaBaseURL)
                self.ollamaAvailableModels = models
                if self.ollamaModelName.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty,
                   let first = models.first {
                    self.ollamaModelName = first
                }
            } catch {
                self.ollamaAvailableModels = []
                self.pillState = .error(error.localizedDescription)
                self.schedulePillReset(after: 3.5)
            }
        }
    }

    // MARK: - Unified Audio & Text Formatting Pipeline

    internal func transcribeAudioOnly(
        wavData: Data,
        preparedAudio: (data: Data, mimeType: String),
        wavDuration: Double,
        source: TranscriptionSource,
        appleLocale: String,
        localModelId: String,
        apiKey: String,
        geminiModelId: String,
        dictionaryTerms: [String],
        onStatusUpdate: @escaping @Sendable (String) -> Void
    ) async throws -> String {
        switch source {
        case .appleSpeech:
            onStatusUpdate("Transcribing on Mac")
            return try await appleSpeechService.transcribe(wavData: wavData, localeIdentifier: appleLocale)

        case .localOpenSource:
            guard let asrEntry = resolvedLocalAsrEntry(modelIdOverride: localModelId),
                  let asrPath = asrEntry.localPath else {
                throw LocalEngineError.modelNotDownloaded(activeLocalAsrDisplayName)
            }
            let vadPath = localModelStore.downloadedPath(forModelId: OpenSourceModelCatalog.sileroVadId)
            let langHint = appleLocale.split(separator: "-").first.map(String.init)
            onStatusUpdate("Transcribing locally")
            let result = try await localEngineSupervisor.transcribeAudio(
                wavData: wavData,
                modelPath: asrPath,
                vadModelPath: vadPath,
                language: asrEntry.languages == ["en"] ? "en" : langHint
            )
            return result.transcript

        case .geminiCloud:
            let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
            guard !trimmedKey.isEmpty else {
                throw GeminiServiceError.missingApiKey
            }
            let result = try await geminiService.processAudio(
                audioData: preparedAudio.data,
                mimeType: preparedAudio.mimeType,
                audioDurationSeconds: wavDuration,
                apiKey: trimmedKey,
                modelId: geminiModelId,
                mode: .direct,
                skipPolishing: true,
                customSystemInstruction: "",
                appContext: .empty,
                dictionaryTerms: dictionaryTerms,
                onStatusUpdate: onStatusUpdate
            )
            return result.originalTranscript
        }
    }

    internal func formatTextUsingSource(
        sourceText: String,
        formatter: FormatterSource,
        mode: OutputMode,
        customSystemInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: [String],
        apiKeyOverride: String? = nil,
        geminiModelIdOverride: String? = nil
    ) async throws -> (formattedText: String, actionTag: String, usage: GeminiUsageMetadata?) {
        let trimmed = sourceText.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return ("", mode.title, nil) }
        if mode == .direct {
            return (trimmed, OutputMode.direct.title, nil)
        }

        switch formatter {
        case .appleIntelligence:
            let out = try await appleIntelligenceService.formatText(
                sourceText: trimmed,
                targetMode: mode,
                customSystemInstruction: customSystemInstruction,
                appContext: appContext,
                dictionaryTerms: dictionaryTerms
            )
            return (out.formattedText, out.actionTag, nil)

        case .localLLM:
            guard localEngineSupervisor.isLocalLLMExecutableAvailable,
                  let llmEntry = resolvedLocalLlmEntry(),
                  let llmPath = llmEntry.localPath else {
                return (trimmed, mode.title, nil)
            }
            let out = try await localEngineSupervisor.formatWithLocalLLM(
                sourceText: trimmed,
                modelPath: llmPath,
                targetMode: mode,
                customSystemInstruction: customSystemInstruction,
                appContext: appContext,
                dictionaryTerms: dictionaryTerms
            )
            return (out.formattedText, out.actionTag, nil)

        case .ollama:
            let out = try await ollamaService.formatText(
                sourceText: trimmed,
                baseURL: ollamaBaseURL,
                modelName: ollamaModelName,
                targetMode: mode,
                customSystemInstruction: customSystemInstruction,
                appContext: appContext,
                dictionaryTerms: dictionaryTerms
            )
            return (out.formattedText, out.actionTag, nil)

        case .gemini:
            let resolvedKey = (apiKeyOverride ?? apiKey).trimmingCharacters(in: .whitespacesAndNewlines)
            guard !resolvedKey.isEmpty else {
                throw GeminiServiceError.missingApiKey
            }
            let resolvedGeminiModel = geminiModelIdOverride ?? effectiveModelId
            if mode == .smartContextual {
                let smart = try await geminiService.smartTransformText(
                    sourceText: trimmed,
                    apiKey: resolvedKey,
                    modelId: resolvedGeminiModel,
                    appContext: appContext,
                    dictionaryTerms: dictionaryTerms
                )
                return (smart.transformedText, smart.actionTag.isEmpty ? mode.title : smart.actionTag, smart.usage)
            } else {
                let transformed = try await geminiService.transformText(
                    sourceText: trimmed,
                    apiKey: resolvedKey,
                    modelId: resolvedGeminiModel,
                    targetMode: mode,
                    customSystemInstruction: customSystemInstruction,
                    appContext: appContext,
                    dictionaryTerms: dictionaryTerms
                )
                return (transformed, mode.title, nil)
            }
        }
    }

    internal func processDictationPipeline(
        wavData: Data,
        preparedAudio: (data: Data, mimeType: String),
        wavDuration: Double,
        transcriptionSource: TranscriptionSource,
        formatterSource: FormatterSource,
        appleLocale: String,
        localAsrModelId: String,
        apiKey: String,
        geminiModelId: String,
        mode: OutputMode,
        customInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: [String],
        onStatusUpdate: @escaping @Sendable (String) -> Void
    ) async throws -> (result: SinglePassResult, usage: GeminiUsageMetadata?) {
        // Fastest zero-hop single-pass path when both speech and formatting run on Gemini.
        if transcriptionSource == .geminiCloud && (mode == .direct || formatterSource == .gemini) {
            let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
            guard !trimmedKey.isEmpty else {
                throw GeminiServiceError.missingApiKey
            }
            let res = try await geminiService.processAudio(
                audioData: preparedAudio.data,
                mimeType: preparedAudio.mimeType,
                audioDurationSeconds: wavDuration,
                apiKey: trimmedKey,
                modelId: geminiModelId,
                mode: mode,
                skipPolishing: (mode == .direct),
                customSystemInstruction: customInstruction,
                appContext: appContext,
                dictionaryTerms: dictionaryTerms,
                onStatusUpdate: onStatusUpdate
            )
            return (
                SinglePassResult(
                    originalTranscript: res.originalTranscript,
                    structuredOutput: res.structuredOutput,
                    actionTag: res.actionTag,
                    displayStatus: res.displayStatus
                ),
                res.usage
            )
        }

        // Fail fast if Gemini key will be needed after local transcription.
        if mode != .direct && formatterSource == .gemini && apiKey.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            throw GeminiServiceError.missingApiKey
        }

        let rawSpeech = try await transcribeAudioOnly(
            wavData: wavData,
            preparedAudio: preparedAudio,
            wavDuration: wavDuration,
            source: transcriptionSource,
            appleLocale: appleLocale,
            localModelId: localAsrModelId,
            apiKey: apiKey,
            geminiModelId: geminiModelId,
            dictionaryTerms: dictionaryTerms,
            onStatusUpdate: onStatusUpdate
        )

        let cleanedSpeech = DeterministicTextCleaner.clean(rawSpeech, dictionaryTerms: dictionaryTerms)
        guard !cleanedSpeech.isEmpty else {
            return (
                SinglePassResult(originalTranscript: "", structuredOutput: "", actionTag: mode.title, displayStatus: mode.completedStatusText),
                nil
            )
        }

        if mode == .direct {
            return (
                SinglePassResult(
                    originalTranscript: cleanedSpeech,
                    structuredOutput: cleanedSpeech,
                    actionTag: OutputMode.direct.title,
                    displayStatus: OutputMode.direct.completedStatusText
                ),
                nil
            )
        }

        onStatusUpdate(mode == .smartContextual ? "Formatting for \(appContext.appName.isEmpty ? "Active App" : appContext.appName)" : mode.processingStatusText)
        let formatted = try await formatTextUsingSource(
            sourceText: cleanedSpeech,
            formatter: formatterSource,
            mode: mode,
            customSystemInstruction: customInstruction,
            appContext: appContext,
            dictionaryTerms: dictionaryTerms,
            apiKeyOverride: apiKey,
            geminiModelIdOverride: geminiModelId
        )

        return (
            SinglePassResult(
                originalTranscript: cleanedSpeech,
                structuredOutput: formatted.formattedText,
                actionTag: formatted.actionTag,
                displayStatus: mode.completedStatusText
            ),
            formatted.usage
        )
    }
}
