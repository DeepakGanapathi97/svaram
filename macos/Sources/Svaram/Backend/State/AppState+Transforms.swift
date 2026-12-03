import Foundation
import SvaramModels
import SvaramStores
import SvaramAI
import SvaramSystem

extension AppState {
    // MARK: - Per-Card Style Transformations & Original Toggle
    public func isTransformingRecord(_ id: UUID) -> Bool {
        transformingRecordIds.contains(id) || transformingRecordId == id
    }

    public func toggleShowOriginal(for recordId: UUID) {
        guard let idx = history.firstIndex(where: { $0.id == recordId }) else { return }
        history[idx].isShowingOriginal.toggle()
        saveHistory()
    }

    internal func cancelTransformTask(for recordId: UUID) {
        activeTransformTasks[recordId]?.cancel()
        activeTransformTasks[recordId] = nil
        activeTransformTokens[recordId] = nil
        transformingRecordIds.remove(recordId)
        if transformingRecordId == recordId {
            transformingRecordId = transformingRecordIds.first
        }
    }

    public func selectOrGenerateVariant(for recordId: UUID, mode: OutputMode) {
        guard let idx = history.firstIndex(where: { $0.id == recordId }) else { return }

        if mode == .direct {
            cancelTransformTask(for: recordId)
            history[idx].isShowingOriginal = false
            history[idx].activeMode = mode
            history[idx].variants[mode.rawValue] = history[idx].originalTranscript
            saveHistory()
            copyText(history[idx].originalTranscript, recordId: recordId)
            return
        }

        if let existing = history[idx].variants[mode.rawValue], !existing.isEmpty {
            cancelTransformTask(for: recordId)
            history[idx].isShowingOriginal = false
            history[idx].activeMode = mode
            copyText(existing, recordId: recordId)
            saveHistory()
            return
        }

        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        do {
            try validateFormatterReadiness()
        } catch {
            cancelTransformTask(for: recordId)
            self.lastFailedDictation = nil
            self.pillState = .error(error.localizedDescription)
            self.schedulePillReset(after: 3.5)
            return
        }

        cancelTransformTask(for: recordId)
        let runToken = UUID()
        activeTransformTokens[recordId] = runToken

        let source = history[idx].originalTranscript
        let recordContext = history[idx].targetAppContext
        let customInstruction = instruction(for: mode)
        let terms = dictionaryTerms
        let activeFormatter = effectiveFormatterSource
        transformingRecordIds.insert(recordId)
        transformingRecordId = recordId

        let task = Task { @MainActor [weak self] in
            guard let self = self else { return }
            defer {
                if self.activeTransformTokens[recordId] == runToken {
                    self.activeTransformTasks[recordId] = nil
                    self.activeTransformTokens[recordId] = nil
                    self.transformingRecordIds.remove(recordId)
                    if self.transformingRecordId == recordId {
                        self.transformingRecordId = self.transformingRecordIds.first
                    }
                }
            }
            do {
                let formatted = try await self.formatTextUsingSource(
                    sourceText: source,
                    formatter: activeFormatter,
                    mode: mode,
                    customSystemInstruction: customInstruction,
                    appContext: recordContext,
                    dictionaryTerms: terms,
                    apiKeyOverride: trimmedKey,
                    geminiModelIdOverride: self.effectiveModelId
                )
                let rawTransformed = formatted.formattedText
                let updatedActionTag = formatted.actionTag.isEmpty ? nil : formatted.actionTag
                guard !Task.isCancelled, self.activeTransformTokens[recordId] == runToken else { return }
                let transformed = self.sanitizeFinalOutput(
                    rawTransformed,
                    mode: mode,
                    appContext: recordContext,
                    customInstruction: customInstruction,
                    spokenOrSourceText: source,
                    dictionaryTerms: terms
                )
                if let currentIdx = self.history.firstIndex(where: { $0.id == recordId }), !transformed.isEmpty {
                    self.history[currentIdx].variants[mode.rawValue] = transformed
                    self.history[currentIdx].activeMode = mode
                    if let updatedActionTag {
                        self.history[currentIdx].actionTag = updatedActionTag
                    }
                    self.history[currentIdx].isShowingOriginal = false
                    self.saveHistory()
                    self.copyText(transformed, recordId: recordId)

                    let inToks = GeminiPricingEstimator.estimateTextTokens(text: source) + 120
                    let outToks = GeminiPricingEstimator.estimateTextTokens(text: transformed) + 64
                    let estCost = GeminiPricingEstimator.calculateCost(
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        isPolished: true
                    )
                    self.recordUsageEvent(
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        wordCount: GeminiPricingEstimator.countWords(in: transformed),
                        isPolished: true,
                        modelSTT: self.effectiveModelId,
                        modelRewriter: self.effectiveModelId,
                        estimatedCostUSD: estCost
                    )
                }
            } catch is CancellationError {
                // Superseded by a newer variant selection on the same card
            } catch {
                guard !Task.isCancelled, self.activeTransformTokens[recordId] == runToken else { return }
                self.pillState = .error(error.localizedDescription)
                self.schedulePillReset(after: 3.5)
            }
        }
        activeTransformTasks[recordId] = task
    }

    public func copyRecord(_ record: DictationRecord) {
        copyText(record.displayedText, recordId: record.id)
    }

    internal func copyText(_ text: String, recordId: UUID) {
        accessibilityBridge.writeTextToClipboard(text)
        copiedRecordId = recordId
        copiedResetTask?.cancel()
        copiedResetTask = Task {
            try? await Task.sleep(nanoseconds: 1_500_000_000)
            if !Task.isCancelled && self.copiedRecordId == recordId {
                self.copiedRecordId = nil
            }
        }
    }

    public func deleteHistoryRecord(_ recordId: UUID) {
        cancelTransformTask(for: recordId)
        history.removeAll { $0.id == recordId }
        defaults.set(true, forKey: HistoryStore.hasSeededStarterHistoryKey)
        saveHistory()
    }

    // MARK: - Quick Text Transform in Studio Tab
    public func createCardFromQuickText() {
        let raw = quickComposeText.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !raw.isEmpty else { return }
        let quickContext: ActiveAppContext = (activeContext.appName == "Svaram" || activeContext.appName.isEmpty) ? .empty : activeContext
        performQuickFormat(raw: raw, context: quickContext) { [weak self] formatted, recordId in
            guard let self = self else { return }
            self.quickComposeText = ""
            self.copyText(formatted, recordId: recordId)
        }
    }

    /// Formats typed or pasted text with the current mode without speaking, saves it to Transcripts,
    /// and hands the result to `onFormatted`.
    internal func performQuickFormat(raw: String, context: ActiveAppContext, onFormatted: @escaping @MainActor (String, UUID) -> Void) {
        guard !isQuickTransforming else { return }
        let mode: OutputMode = selectedMode
        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        if mode != .direct {
            do {
                try validateFormatterReadiness()
            } catch {
                self.lastFailedDictation = nil
                if context == .studio {
                    self.activeDictationTarget = .studio
                }
                self.pillState = .error(error.localizedDescription)
                self.schedulePillReset(after: 3.5)
                return
            }
        }

        isQuickTransforming = true
        let customInst = instruction(for: mode)
        let terms = dictionaryTerms
        let currentContext = context
        let activeFormatter = effectiveFormatterSource
        let startClock = Date()

        Task { @MainActor [weak self] in
            guard let self = self else { return }
            defer { self.isQuickTransforming = false }
            do {
                let rawOut: String
                var smartUsage: GeminiUsageMetadata? = nil
                var quickActionTag: String? = mode.title
                if mode == .direct {
                    rawOut = DeterministicTextCleaner.clean(raw, dictionaryTerms: terms)
                } else {
                    let formatted = try await self.formatTextUsingSource(
                        sourceText: raw,
                        formatter: activeFormatter,
                        mode: mode,
                        customSystemInstruction: customInst,
                        appContext: currentContext,
                        dictionaryTerms: terms,
                        apiKeyOverride: trimmedKey,
                        geminiModelIdOverride: self.effectiveModelId
                    )
                    rawOut = formatted.formattedText
                    smartUsage = formatted.usage
                    if !formatted.actionTag.isEmpty {
                        quickActionTag = formatted.actionTag
                    }
                }
                let cleanedOut = self.sanitizeFinalOutput(
                    rawOut,
                    mode: mode,
                    appContext: currentContext,
                    customInstruction: customInst,
                    spokenOrSourceText: raw,
                    dictionaryTerms: terms
                )
                let finalOut = cleanedOut.isEmpty ? raw : cleanedOut

                let latencyMs = Int(Date().timeIntervalSince(startClock) * 1000)
                let isPol = (mode != .direct)
                let inToks: Int
                let outToks: Int
                let estCost: Double
                if isPol {
                    inToks = (smartUsage?.promptTokenCount ?? 0) > 0
                        ? (smartUsage?.promptTokenCount ?? 0)
                        : (GeminiPricingEstimator.estimateTextTokens(text: raw) + 120)
                    outToks = (smartUsage?.candidatesTokenCount ?? 0) > 0
                        ? (smartUsage?.billableOutputTokenCount ?? 1)
                        : (GeminiPricingEstimator.estimateTextTokens(text: finalOut) + 64)
                    estCost = GeminiPricingEstimator.calculateCost(
                        actualPromptTokens: inToks,
                        actualCandidateTokens: outToks,
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        isPolished: true
                    )
                } else {
                    inToks = 0
                    outToks = 0
                    estCost = 0
                }

                let recModelId = !isPol ? "direct-cleanup" : (activeFormatter == .gemini ? self.effectiveModelId : activeFormatter.title)
                let rec = DictationRecord(
                    durationSeconds: 0,
                    activeMode: mode,
                    modelId: recModelId,
                    targetAppName: currentContext.appName.isEmpty ? "Svaram Studio" : currentContext.appName,
                    actionTag: quickActionTag,
                    targetBundleId: currentContext.bundleId,
                    targetAppCategory: currentContext.effectiveCategory,
                    windowTitle: currentContext.windowTitle,
                    documentName: currentContext.documentName,
                    originalTranscript: raw,
                    structuredOutput: finalOut,
                    latencyMs: latencyMs,
                    promptTokens: isPol ? inToks : nil,
                    candidateTokens: isPol ? outToks : nil,
                    estimatedCostUSD: isPol ? estCost : nil
                )
                self.prependHistory(rec)
                onFormatted(finalOut, rec.id)

                if isPol {
                    self.recordUsageEvent(
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        wordCount: GeminiPricingEstimator.countWords(in: finalOut),
                        isPolished: true,
                        modelSTT: self.effectiveModelId,
                        modelRewriter: self.effectiveModelId,
                        estimatedCostUSD: estCost
                    )
                }
            } catch {
                if context == .studio {
                    self.activeDictationTarget = .studio
                }
                self.pillState = .error(error.localizedDescription)
                self.schedulePillReset(after: 3.5)
            }
        }
    }

    // MARK: - API Key Verification & Storage
    public func pasteApiKeyFromClipboard() {
        guard let raw = accessibilityBridge.readTextFromClipboard() else { return }
        let trimmed = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return }
        apiKey = trimmed
        if case .invalid = apiKeyVerificationState {
            apiKeyVerificationState = .idle
        }
    }

    public func verifyAndSaveApiKey() {
        let trimmed = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        apiKey = trimmed
        guard !trimmed.isEmpty else {
            if useKeychain {
                KeychainHelper.deleteApiKey()
            }
            isApiKeySaved = false
            fetchedRemoteModels = []
            apiKeyVerificationState = .invalid(GeminiServiceError.missingApiKey.localizedDescription)
            return
        }

        isApiKeySaved = false
        apiKeyVerificationState = .verifying
        Task { @MainActor [weak self] in
            guard let self = self else { return }
            do {
                let models = try await self.geminiService.verifyApiKey(trimmed)
                guard self.apiKey.trimmingCharacters(in: .whitespacesAndNewlines) == trimmed else { return }
                if self.useKeychain {
                    KeychainHelper.saveApiKey(trimmed)
                }
                self.fetchedRemoteModels = models.sorted()
                self.apiKeyVerificationState = .valid(models.count)
                self.isApiKeySaved = true
            } catch {
                guard self.apiKey.trimmingCharacters(in: .whitespacesAndNewlines) == trimmed else { return }
                if self.useKeychain {
                    KeychainHelper.deleteApiKey()
                }
                self.isApiKeySaved = false
                self.fetchedRemoteModels = []
                self.apiKeyVerificationState = .invalid(error.localizedDescription)
            }
        }
    }

    public func replaceApiKey() {
        apiKey = ""
        if useKeychain {
            KeychainHelper.deleteApiKey()
        }
        isApiKeySaved = false
        fetchedRemoteModels = []
        apiKeyVerificationState = .idle
    }
}
