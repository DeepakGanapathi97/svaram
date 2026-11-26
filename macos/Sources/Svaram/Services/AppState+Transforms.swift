import Foundation
import AppKit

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

        cancelTransformTask(for: recordId)
        let runToken = UUID()
        activeTransformTokens[recordId] = runToken

        let source = history[idx].originalTranscript
        let recordContext = history[idx].targetAppContext
        let customInstruction = instruction(for: mode)
        let terms = dictionaryTerms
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
                let rawTransformed: String
                var updatedActionTag: String? = nil
                if mode == .smartContextual {
                    let smartResult = try await self.geminiService.smartTransformText(
                        sourceText: source,
                        apiKey: trimmedKey,
                        modelId: GeminiService.rewritingModelId,
                        appContext: recordContext,
                        dictionaryTerms: terms
                    )
                    rawTransformed = smartResult.transformedText
                    if !smartResult.actionTag.isEmpty {
                        updatedActionTag = smartResult.actionTag
                    }
                } else {
                    rawTransformed = try await self.geminiService.transformText(
                        sourceText: source,
                        apiKey: trimmedKey,
                        modelId: GeminiService.rewritingModelId,
                        targetMode: mode,
                        customSystemInstruction: customInstruction,
                        appContext: recordContext,
                        dictionaryTerms: terms
                    )
                }
                guard !Task.isCancelled, self.activeTransformTokens[recordId] == runToken else { return }
                let allowStars = SmartPromptBuilder.shouldAllowMarkdownStars(
                    appContext: recordContext,
                    customInstruction: customInstruction,
                    spokenOrSourceText: source,
                    isCustomInstructionExplicit: !ModeStylePreset.isBuiltInSystemInstruction(customInstruction, for: mode)
                )
                let transformed = SmartPromptBuilder.stripJSONArtifactsIfNeeded(
                    SmartPromptBuilder.sanitizeOutput(rawTransformed, allowMarkdownStars: allowStars),
                    allowMarkdownStars: allowStars
                ).trimmingCharacters(in: .whitespacesAndNewlines)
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
                        modelSTT: GeminiService.transcriptionModelId,
                        modelRewriter: GeminiService.rewritingModelId,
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
        NSPasteboard.general.clearContents()
        NSPasteboard.general.setString(text, forType: .string)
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

    // MARK: - Quick Text Transform in Record Tab
    public func createCardFromQuickText() {
        guard !isQuickTransforming else { return }
        let raw = quickComposeText.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !raw.isEmpty else { return }
        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)

        isQuickTransforming = true
        let mode: OutputMode = selectedMode
        let customInst = instruction(for: mode)
        let terms = dictionaryTerms
        let baseContext = (activeContext.appName == "Svaram" || activeContext.appName.isEmpty) ? .empty : activeContext
        let currentContext = baseContext
        let startClock = Date()

        Task { @MainActor [weak self] in
            guard let self = self else { return }
            defer { self.isQuickTransforming = false }
            do {
                let rawOut: String
                var smartUsage: GeminiUsageMetadata? = nil
                var quickActionTag: String? = mode.title
                if mode == .direct {
                    rawOut = raw
                } else if mode == .smartContextual {
                    let smartResult = try await self.geminiService.smartTransformText(
                        sourceText: raw,
                        apiKey: trimmedKey,
                        modelId: GeminiService.rewritingModelId,
                        appContext: currentContext,
                        dictionaryTerms: terms
                    )
                    rawOut = smartResult.transformedText
                    smartUsage = smartResult.usage
                    if !smartResult.actionTag.isEmpty {
                        quickActionTag = smartResult.actionTag
                    }
                } else {
                    rawOut = try await self.geminiService.transformText(
                        sourceText: raw,
                        apiKey: trimmedKey,
                        modelId: GeminiService.rewritingModelId,
                        targetMode: mode,
                        customSystemInstruction: customInst,
                        appContext: currentContext,
                        dictionaryTerms: terms
                    )
                }
                let allowStars = mode == .direct || SmartPromptBuilder.shouldAllowMarkdownStars(
                    appContext: currentContext,
                    customInstruction: customInst,
                    spokenOrSourceText: raw,
                    isCustomInstructionExplicit: !ModeStylePreset.isBuiltInSystemInstruction(customInst, for: mode)
                )
                let cleanedOut = SmartPromptBuilder.stripJSONArtifactsIfNeeded(
                    mode == .direct ? rawOut : SmartPromptBuilder.sanitizeOutput(rawOut, allowMarkdownStars: allowStars),
                    allowMarkdownStars: allowStars
                ).trimmingCharacters(in: .whitespacesAndNewlines)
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
                        ? (smartUsage?.candidatesTokenCount ?? 1)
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

                let rec = DictationRecord(
                    durationSeconds: Double(max(3, raw.split(separator: " ").count / 3)),
                    activeMode: mode,
                    modelId: GeminiService.transcriptionModelId,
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
                self.quickComposeText = ""
                self.copyText(finalOut, recordId: rec.id)

                if isPol {
                    self.recordUsageEvent(
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        wordCount: GeminiPricingEstimator.countWords(in: finalOut),
                        isPolished: true,
                        modelSTT: GeminiService.transcriptionModelId,
                        modelRewriter: GeminiService.rewritingModelId,
                        estimatedCostUSD: estCost
                    )
                }
            } catch {
                self.pillState = .error(error.localizedDescription)
                self.schedulePillReset(after: 3.5)
            }
        }
    }

    // MARK: - Business Cloud Service Connection Copy & Check (TCK-915)
    public static let cloudServiceTitle = "Svaram Cloud Service"
    public static let cloudServiceSubtitle = "Ready out of the box with secure, low-latency voice processing."
    public static let cloudServiceStatusLabel = "Cloud Service Active"
    public static let cloudConnectionButtonTitle = "Check Connection"
    public static let cloudConnectionReadyMessage = "All good. Connected and ready to dictate."

    /// Checks Svaram's managed cloud connectivity using zero-key routing.
    public func checkCloudConnection() {
        replaceApiKey()
        verifyAndSaveApiKey()
    }

    // MARK: - API Key & Edge Proxy Verification
    public func verifyAndSaveApiKey() {
        let trimmed = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        apiKey = trimmed
        guard !trimmed.isEmpty else {
            if useKeychain {
                KeychainHelper.deleteApiKey()
            }
            isApiKeySaved = false
            apiKeyVerificationState = .verifying
            Task { @MainActor [weak self] in
                guard let self = self else { return }
                do {
                    let models = try await self.geminiService.verifyBackendConnectivity()
                    guard self.apiKey.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return }
                    self.fetchedRemoteModels = models.sorted()
                    self.apiKeyVerificationState = .valid(models.count)
                    self.isApiKeySaved = false
                } catch {
                    guard self.apiKey.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return }
                    self.isApiKeySaved = false
                    self.apiKeyVerificationState = .invalid(error.localizedDescription)
                }
            }
            return
        }

        if useKeychain {
            KeychainHelper.saveApiKey(trimmed)
        }
        isApiKeySaved = true
        apiKeyVerificationState = .verifying
        Task { @MainActor [weak self] in
            guard let self = self else { return }
            do {
                let models = try await self.geminiService.verifyApiKey(trimmed)
                guard self.apiKey.trimmingCharacters(in: .whitespacesAndNewlines) == trimmed else { return }
                self.fetchedRemoteModels = models.sorted()
                self.apiKeyVerificationState = .valid(models.count)
                self.isApiKeySaved = true
            } catch {
                guard self.apiKey.trimmingCharacters(in: .whitespacesAndNewlines) == trimmed else { return }
                self.isApiKeySaved = false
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
        apiKeyVerificationState = .idle
    }
}
