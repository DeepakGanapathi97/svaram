import Foundation
import SvaramModels
import SvaramStores
import SvaramAudio
import SvaramAI
import SvaramSystem

/// A captured recording plus everything needed to format it, kept in memory so a failed
/// dictation can be retried without speaking again.
struct PendingDictation {
    let capture: AudioCaptureResult
    let mode: OutputMode
    let transcriptionSource: TranscriptionSource
    let formatterSource: FormatterSource
    let appleSpeechLocale: String
    let localAsrModelId: String
    let activeModelLabel: String
    let modelId: String
    let apiKey: String
    let customInstruction: String
    let dictionaryTerms: [String]
    var context: ActiveAppContext
    let target: DictationTarget
}

extension AppState {
    static func elapsedMs(since start: Date) -> Int {
        max(0, Int(Date().timeIntervalSince(start) * 1000))
    }

    public func finishVoiceSession() {
        guard !isFinishingSession else { return }
        hotkeyService.resetInteractionState()
        statusResetTask?.cancel()
        statusResetTask = nil
        prewarmKeepaliveTask?.cancel()
        prewarmKeepaliveTask = nil
        micPermissionTask?.cancel()
        micPermissionTask = nil
        currentVoiceSessionId = nil

        let padding = stopTailPaddingSeconds
        guard padding > 0, audioService.isRecording else {
            completeVoiceSessionStop()
            return
        }
        // Keep the microphone open briefly so the last syllables reach the recording.
        isFinishingSession = true
        pillState = .processing(initialProcessingStatus(targetEnhanceId: enhancingRecordId, mode: selectedMode, context: activeContext))
        Task { @MainActor [weak self] in
            try? await Task.sleep(nanoseconds: UInt64(padding * 1_000_000_000))
            guard let self = self else { return }
            self.isFinishingSession = false
            self.completeVoiceSessionStop()
        }
    }

    private func completeVoiceSessionStop() {
        guard let capture = audioService.stopRecording() else {
            clearEnhanceTransformState(for: activeEnhanceTargetId)
            activeContext = .empty
            enhancingRecordId = nil
            pillState = .resting
            return
        }

        if capture.duration < 0.8 {
            audioService.playAbortSound()
            clearEnhanceTransformState(for: activeEnhanceTargetId)
            activeContext = .empty
            enhancingRecordId = nil
            pillState = .resting
            return
        }

        let liveDetectedSpeech = capture.hasDetectedSpeech
        let pcmDetectedSpeech = AudioCodec.hasAudibleSpeech(in: capture.wavData)
        guard liveDetectedSpeech || pcmDetectedSpeech else {
            audioService.playAbortSound()
            clearEnhanceTransformState(for: activeEnhanceTargetId)
            contextCaptureTask?.cancel()
            contextCaptureTask = nil
            activeContext = .empty
            enhancingRecordId = nil
            pillState = .error("Didn't catch that")
            schedulePillReset(after: 1.8)
            return
        }

        audioService.playCompletionSound()

        let targetEnhanceId = self.enhancingRecordId
        self.enhancingRecordId = nil
        if let targetId = targetEnhanceId {
            self.activeEnhanceTargetId = targetId
            self.transformingRecordIds.insert(targetId)
            self.transformingRecordId = targetId
        }

        let pendingContextTask = contextCaptureTask
        contextCaptureTask = nil
        let job = makePendingDictation(capture: capture)
        pillState = .processing(initialProcessingStatus(targetEnhanceId: targetEnhanceId, mode: job.mode, context: job.context))
        startProcessing(job, targetEnhanceId: targetEnhanceId, pendingContextTask: pendingContextTask)
    }

    /// Formats an already captured recording with the current mode and context.
    /// Used by the stop path's tests and by integrations that supply their own audio.
    public func processCapturedAudio(_ capture: AudioCaptureResult, target: DictationTarget = .external) {
        activeDictationTarget = target
        if target == .studio { activeContext = .studio }
        let job = makePendingDictation(capture: capture)
        pillState = .processing(initialProcessingStatus(targetEnhanceId: nil, mode: job.mode, context: job.context))
        startProcessing(job, targetEnhanceId: nil, pendingContextTask: nil)
    }

    /// Sends the last failed recording again. The audio lives only in memory and is cleared on success.
    public func retryLastFailedDictation() {
        guard let job = lastFailedDictation, !audioService.isRecording, micPermissionTask == nil else { return }
        lastFailedDictation = nil
        statusResetTask?.cancel()
        statusResetTask = nil
        pillState = .processing(initialProcessingStatus(targetEnhanceId: nil, mode: job.mode, context: job.context))
        startProcessing(job, targetEnhanceId: nil, pendingContextTask: nil)
    }

    /// Waits until every in-flight dictation has pasted, or the timeout passes. Returns true when all finished.
    public func waitForPendingDictations(timeout: TimeInterval) async -> Bool {
        let deadline = Date().addingTimeInterval(timeout)
        while isProcessingDictation {
            if Date() >= deadline { return false }
            try? await Task.sleep(nanoseconds: 50_000_000)
        }
        return true
    }

    private func makePendingDictation(capture: AudioCaptureResult) -> PendingDictation {
        PendingDictation(
            capture: capture,
            mode: selectedMode,
            transcriptionSource: transcriptionSource,
            formatterSource: effectiveFormatterSource,
            appleSpeechLocale: appleSpeechLocale,
            localAsrModelId: selectedLocalAsrModelId,
            activeModelLabel: activeRecordModelLabel,
            modelId: effectiveModelId,
            apiKey: apiKey,
            customInstruction: instruction(for: selectedMode),
            dictionaryTerms: dictionaryTerms,
            context: activeContext,
            target: activeDictationTarget
        )
    }

    private func initialProcessingStatus(targetEnhanceId: UUID?, mode: OutputMode, context: ActiveAppContext) -> String {
        if targetEnhanceId != nil { return "Enhancing prompt" }
        if mode == .direct { return "Transcribing speech" }
        if mode == .smartContextual {
            let appName = context.appName.isEmpty ? "Active App" : context.appName
            return "Formatting for \(appName)"
        }
        return mode.processingStatusText
    }

    /// The newest dictation owns the pill. Older queued ones paste silently, and nothing
    /// overrides a recording that is live or finishing.
    private func ownsPill(_ runId: UUID) -> Bool {
        activeProcessingRunId == runId && !audioService.isRecording && micPermissionTask == nil && !isFinishingSession
    }

    private func startProcessing(
        _ job: PendingDictation,
        targetEnhanceId: UUID?,
        pendingContextTask: Task<Void, Never>?
    ) {
        let startClock = Date()
        let previousTask = activeProcessingTask
        let processingRunId = UUID()
        activeProcessingRunId = processingRunId
        inFlightProcessingRunIds.insert(processingRunId)
        let capture = job.capture
        let currentMode = job.mode
        let shouldSkip = (currentMode == .direct)

        activeProcessingTask = Task { @MainActor [weak self] in
            guard let self = self else { return }
            var resolvedJob = job
            defer {
                self.inFlightProcessingRunIds.remove(processingRunId)
                if let targetId = targetEnhanceId {
                    self.clearEnhanceTransformState(for: targetId)
                }
                if self.activeProcessingRunId == processingRunId {
                    self.activeProcessingRunId = nil
                    self.activeProcessingTask = nil
                }
            }
            do {
                let needsGeminiForJob = (resolvedJob.transcriptionSource == .geminiCloud)
                    || (!shouldSkip && resolvedJob.formatterSource == .gemini)
                let trimmedJobKey = resolvedJob.apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
                if needsGeminiForJob && trimmedJobKey.isEmpty {
                    throw GeminiServiceError.missingApiKey
                }

                if let targetId = targetEnhanceId, !self.history.contains(where: { $0.id == targetId }) {
                    if self.ownsPill(processingRunId) {
                        self.activeContext = .empty
                        self.pillState = .resting
                    }
                    return
                }

                let wavSnapshot = capture.wavData
                let wavDuration = AudioCodec.pcmDurationSeconds(in: wavSnapshot) ?? capture.duration
                let encodeStart = Date()
                let needsAAC = (resolvedJob.transcriptionSource == .geminiCloud)
                let preparedAudio = await Task.detached(priority: .userInitiated) { () -> (data: Data, mimeType: String) in
                    if needsAAC, let aacData = AudioCodec.compressPCMToAACADTS(wavData: wavSnapshot) {
                        return (aacData, "audio/aac")
                    }
                    return (wavSnapshot, "audio/wav")
                }.value
                let encodeMs = Self.elapsedMs(since: encodeStart)
                let contextStart = Date()
                if let pendingContextTask {
                    await pendingContextTask.value
                    // Take the enriched context only if no newer recording has replaced it.
                    if self.activeContext != .empty && self.currentVoiceSessionId == nil && !self.audioService.isRecording {
                        resolvedJob.context = self.activeContext
                    }
                }
                guard !Task.isCancelled else { return }
                let currentContext = resolvedJob.context

                if let targetId = targetEnhanceId {
                    try await self.runEnhanceSessionBranch(
                        targetId: targetId,
                        wavSnapshot: wavSnapshot,
                        preparedAudio: preparedAudio,
                        wavDuration: wavDuration,
                        captureDuration: capture.duration,
                        job: resolvedJob,
                        terms: job.dictionaryTerms,
                        currentContext: currentContext,
                        processingRunId: processingRunId
                    )
                    return
                }

                let contextMs = Self.elapsedMs(since: contextStart)
                let modelStart = Date()
                let pipelineOut = try await self.processDictationPipeline(
                    wavData: wavSnapshot,
                    preparedAudio: preparedAudio,
                    wavDuration: wavDuration,
                    transcriptionSource: resolvedJob.transcriptionSource,
                    formatterSource: resolvedJob.formatterSource,
                    appleLocale: resolvedJob.appleSpeechLocale,
                    localAsrModelId: resolvedJob.localAsrModelId,
                    apiKey: resolvedJob.apiKey,
                    geminiModelId: resolvedJob.modelId,
                    mode: currentMode,
                    customInstruction: resolvedJob.customInstruction,
                    appContext: currentContext,
                    dictionaryTerms: resolvedJob.dictionaryTerms,
                    onStatusUpdate: { [weak self] status in
                        Task { @MainActor [weak self] in
                            guard let self = self,
                                  self.ownsPill(processingRunId),
                                  case .processing = self.pillState else { return }
                            self.pillState = .processing(status)
                        }
                    }
                )
                let result = pipelineOut.result

                guard !Task.isCancelled else { return }

                let modelMs = Self.elapsedMs(since: modelStart)
                let latencyMs = Int(Date().timeIntervalSince(startClock) * 1000)
                let output = self.sanitizeFinalOutput(
                    result.structuredOutput,
                    mode: currentMode,
                    appContext: currentContext,
                    customInstruction: job.customInstruction,
                    spokenOrSourceText: result.originalTranscript,
                    dictionaryTerms: resolvedJob.dictionaryTerms
                )
                guard !output.isEmpty else {
                    self.audioService.playAbortSound()
                    self.lastFailedDictation = resolvedJob
                    if self.ownsPill(processingRunId) {
                        self.pillState = .error("Nothing came back. Try again")
                        self.schedulePillReset(after: 6.0)
                    }
                    return
                }

                self.lastOutputText = output
                let spokenWords = max(
                    GeminiPricingEstimator.countWords(in: result.originalTranscript),
                    GeminiPricingEstimator.countWords(in: output)
                )
                let metrics = self.computeAudioMetrics(
                    usage: pipelineOut.usage,
                    durationSeconds: capture.duration,
                    customInstruction: job.customInstruction,
                    outputText: output,
                    isPolished: !shouldSkip
                )

                let record = DictationRecord(
                    durationSeconds: capture.duration,
                    activeMode: currentMode,
                    modelId: resolvedJob.transcriptionSource == .geminiCloud ? resolvedJob.modelId : resolvedJob.activeModelLabel,
                    targetAppName: currentContext.appName,
                    actionTag: result.actionTag,
                    targetBundleId: currentContext.bundleId,
                    targetAppCategory: currentContext.effectiveCategory,
                    windowTitle: currentContext.windowTitle,
                    documentName: currentContext.documentName,
                    originalTranscript: result.originalTranscript,
                    structuredOutput: output,
                    latencyMs: latencyMs,
                    promptTokens: metrics.promptTokens,
                    candidateTokens: metrics.candidateTokens,
                    estimatedCostUSD: metrics.costUSD,
                    stageTimings: ["encode": encodeMs, "context": contextMs, "model": modelMs]
                )
                self.prependHistory(record)
                self.recordUsageEvent(
                    audioDurationSeconds: capture.duration,
                    inputTokens: metrics.additionalInputTokens,
                    outputTokens: metrics.candidateTokens,
                    wordCount: spokenWords,
                    isPolished: !shouldSkip,
                    modelSTT: GeminiModelInfo.transcriptionModelId,
                    modelRewriter: shouldSkip ? nil : GeminiModelInfo.rewritingModelId,
                    estimatedCostUSD: metrics.costUSD
                )
                self.lastFailedDictation = nil
                if !self.hasDictatedOnce { self.hasDictatedOnce = true }

                // Paste in the order dictations were spoken.
                if let previousTask {
                    await previousTask.value
                }
                guard !Task.isCancelled else { return }

                let deliverStart = Date()
                if job.target == .studio {
                    self.insertIntoStudioDraft(output)
                    self.mergeStageTimings(for: record.id, ["paste": Self.elapsedMs(since: deliverStart), "total": Self.elapsedMs(since: startClock)])
                    if self.ownsPill(processingRunId) {
                        let tag = result.actionTag.trimmingCharacters(in: .whitespacesAndNewlines)
                        self.pillState = .completed(currentMode == .smartContextual && !tag.isEmpty ? "Added as \(tag)" : "Added to Studio")
                        self.schedulePillReset(after: 1.6)
                    }
                    return
                }

                let statusMessage = result.displayStatus.isEmpty ? currentMode.completedStatusText : result.displayStatus
                let updatesPill = self.ownsPill(processingRunId)
                try await self.deliverOutput(output, statusMessage: statusMessage, context: currentContext, updatesPill: updatesPill)
                self.mergeStageTimings(for: record.id, ["paste": Self.elapsedMs(since: deliverStart), "total": Self.elapsedMs(since: startClock)])
                if updatesPill {
                    self.schedulePillReset(after: 2.2)
                }
            } catch is CancellationError {
                // Cancelled explicitly through the pill's close button
            } catch {
                guard !Task.isCancelled else { return }
                if (error as? GeminiServiceError) == .missingApiKey {
                    self.lastFailedDictation = nil
                } else if targetEnhanceId == nil {
                    self.lastFailedDictation = resolvedJob
                }
                if self.ownsPill(processingRunId) {
                    self.pillState = .error(error.localizedDescription)
                    self.schedulePillReset(after: self.canRetryLastDictation ? 6.0 : 3.0)
                }
            }
        }
    }

    /// A follow-up instruction needs at least one word; background noise often comes back as "3" or ".".
    nonisolated public static func isMeaningfulFollowUp(_ speech: String) -> Bool {
        speech.unicodeScalars.contains { CharacterSet.letters.contains($0) }
    }

    private func runEnhanceSessionBranch(
        targetId: UUID,
        wavSnapshot: Data,
        preparedAudio: (data: Data, mimeType: String),
        wavDuration: Double,
        captureDuration: Double,
        job: PendingDictation,
        terms: [String],
        currentContext: ActiveAppContext,
        processingRunId: UUID
    ) async throws {
        guard let recordIndex = self.history.firstIndex(where: { $0.id == targetId }) else {
            self.activeContext = .empty
            self.pillState = .resting
            return
        }
        self.pillState = .processing("Enhancing prompt")

        let rawSpeech = try await self.transcribeAudioOnly(
            wavData: wavSnapshot,
            preparedAudio: preparedAudio,
            wavDuration: wavDuration,
            source: job.transcriptionSource,
            appleLocale: job.appleSpeechLocale,
            localModelId: job.localAsrModelId,
            apiKey: job.apiKey,
            geminiModelId: job.modelId,
            dictionaryTerms: terms,
            onStatusUpdate: { [weak self] status in
                Task { @MainActor [weak self] in
                    guard let self = self,
                          self.activeProcessingRunId == processingRunId,
                          case .processing = self.pillState else { return }
                    self.pillState = .processing(status)
                }
            }
        )

        guard !Task.isCancelled else { return }

        let newSpeech = DeterministicTextCleaner.clean(rawSpeech, dictionaryTerms: terms)
            .trimmingCharacters(in: .whitespacesAndNewlines)
        guard Self.isMeaningfulFollowUp(newSpeech) else {
            self.audioService.playAbortSound()
            self.pillState = .resting
            self.activeContext = .empty
            return
        }

        let targetRecord = self.history[recordIndex]
        let combinedTranscript = "\(targetRecord.originalTranscript)\n\n[Additional Context]: \(newSpeech)"
        let mode = targetRecord.activeMode
        let preservedContext = targetRecord.targetAppContext
        let recordContext = (preservedContext == .empty) ? currentContext : preservedContext

        let updatedOutput: String
        var updatedActionTag: String? = targetRecord.actionTag
        var rewritePromptTokens = 0
        var rewriteOutputTokens = 0
        let activeInstruction = self.instruction(for: mode)

        if mode == .direct {
            updatedOutput = combinedTranscript
        } else {
            let formatted = try await self.formatTextUsingSource(
                sourceText: combinedTranscript,
                formatter: job.formatterSource,
                mode: mode,
                customSystemInstruction: activeInstruction,
                appContext: recordContext,
                dictionaryTerms: terms,
                apiKeyOverride: job.apiKey,
                geminiModelIdOverride: job.modelId
            )
            updatedOutput = formatted.formattedText
            if !formatted.actionTag.isEmpty {
                updatedActionTag = formatted.actionTag
            }
            if let u = formatted.usage {
                rewritePromptTokens = u.promptTokenCount
                rewriteOutputTokens = u.billableOutputTokenCount
            } else {
                rewritePromptTokens = GeminiPricingEstimator.estimateTextTokens(text: combinedTranscript) + 120
                rewriteOutputTokens = max(1, GeminiPricingEstimator.estimateTextTokens(text: updatedOutput))
            }
        }

        guard !Task.isCancelled else { return }

        let cleanOutput = sanitizeFinalOutput(
            updatedOutput,
            mode: mode,
            appContext: recordContext,
            customInstruction: activeInstruction,
            spokenOrSourceText: combinedTranscript,
            dictionaryTerms: terms
        )

        let audioToks = GeminiPricingEstimator.estimateAudioTokens(durationSeconds: captureDuration)
        let sttPromptTokens = audioToks + 120
        let sttOutputTokens = max(1, GeminiPricingEstimator.estimateTextTokens(text: newSpeech))
        let totalPromptTokens = sttPromptTokens + rewritePromptTokens
        let totalOutputTokens = sttOutputTokens + rewriteOutputTokens
        let additionalInputTokens = max(0, totalPromptTokens - audioToks)
        let enhanceCost = GeminiPricingEstimator.calculateCost(
            actualPromptTokens: totalPromptTokens,
            actualCandidateTokens: totalOutputTokens,
            audioDurationSeconds: captureDuration,
            inputTokens: additionalInputTokens,
            outputTokens: totalOutputTokens,
            isPolished: mode != .direct
        )

        if let currentIdx = self.history.firstIndex(where: { $0.id == targetId }) {
            self.history[currentIdx].originalTranscript = combinedTranscript
            self.history[currentIdx].variants[mode.rawValue] = cleanOutput
            self.history[currentIdx].actionTag = updatedActionTag
            self.history[currentIdx].durationSeconds += captureDuration
            self.history[currentIdx].isShowingOriginal = false
            self.history[currentIdx].promptTokens = (self.history[currentIdx].promptTokens ?? 0) + totalPromptTokens
            self.history[currentIdx].candidateTokens = (self.history[currentIdx].candidateTokens ?? 0) + totalOutputTokens
            self.history[currentIdx].estimatedCostUSD = (self.history[currentIdx].estimatedCostUSD ?? 0) + enhanceCost
            self.saveHistory()
            self.copyRecord(self.history[currentIdx])
        }
        self.recordUsageEvent(
            audioDurationSeconds: captureDuration,
            inputTokens: additionalInputTokens,
            outputTokens: totalOutputTokens,
            wordCount: GeminiPricingEstimator.countWords(in: newSpeech),
            isPolished: mode != .direct,
            modelSTT: GeminiModelInfo.transcriptionModelId,
            modelRewriter: mode == .direct ? nil : GeminiModelInfo.rewritingModelId,
            estimatedCostUSD: enhanceCost
        )
        self.activeContext = .empty
        self.pillState = .completed("Prompt enhanced and copied")
        self.schedulePillReset(after: 1.8)
    }

    internal func sanitizeFinalOutput(
        _ raw: String,
        mode: OutputMode,
        appContext: ActiveAppContext,
        customInstruction: String,
        spokenOrSourceText: String,
        dictionaryTerms: [String] = []
    ) -> String {
        let allowStars = mode == .direct || SmartPromptBuilder.shouldAllowMarkdownStars(
            appContext: appContext,
            customInstruction: customInstruction,
            spokenOrSourceText: spokenOrSourceText,
            isCustomInstructionExplicit: !ModeStylePreset.isBuiltInSystemInstruction(customInstruction, for: mode)
        )
        let sanitized = mode == .direct
            ? raw
            : SmartPromptBuilder.stripAIDashes(
                SmartPromptBuilder.sanitizeOutput(raw, allowMarkdownStars: allowStars)
            )
        let artifactFree = SmartPromptBuilder.stripJSONArtifactsIfNeeded(sanitized, allowMarkdownStars: allowStars)
            .trimmingCharacters(in: .whitespacesAndNewlines)
        return mode == .direct
            ? artifactFree
            : DeterministicTextCleaner.stripUnmentionedDictionaryDump(
                from: artifactFree,
                sourceText: spokenOrSourceText,
                dictionaryTerms: dictionaryTerms
            )
    }

    private func computeAudioMetrics(
        usage: GeminiUsageMetadata?,
        durationSeconds: Double,
        customInstruction: String,
        outputText: String,
        isPolished: Bool
    ) -> (promptTokens: Int, candidateTokens: Int, additionalInputTokens: Int, costUSD: Double) {
        let audioToks = GeminiPricingEstimator.estimateAudioTokens(durationSeconds: durationSeconds)
        let promptTokens: Int
        let candidateTokens: Int
        if let usage, usage.promptTokenCount > 0 {
            promptTokens = usage.promptTokenCount
            candidateTokens = max(1, usage.billableOutputTokenCount)
        } else {
            let promptInstructionTokens = customInstruction.isEmpty ? 120 : (GeminiPricingEstimator.estimateTextTokens(text: customInstruction) + 120)
            promptTokens = audioToks + promptInstructionTokens
            candidateTokens = max(1, GeminiPricingEstimator.estimateTextTokens(text: outputText))
        }
        let additionalInputTokens = max(0, promptTokens - audioToks)
        let estCost = GeminiPricingEstimator.calculateCost(
            actualPromptTokens: promptTokens,
            actualCandidateTokens: candidateTokens,
            audioDurationSeconds: durationSeconds,
            inputTokens: additionalInputTokens,
            outputTokens: candidateTokens,
            isPolished: isPolished
        )
        return (promptTokens, candidateTokens, additionalInputTokens, estCost)
    }

    private func deliverOutput(_ output: String, statusMessage: String, context: ActiveAppContext, updatesPill: Bool = true) async throws {
        let isTargetSvaram = context.bundleId == (Bundle.main.bundleIdentifier ?? "com.deepakganapathi.svaram")
            || context.appName == "Svaram"
        let canSelfPasteIntoSvaramEditor = isTargetSvaram
            && self.accessibilityBridge.isTextFieldFocusedInSvaram
            && self.selectedTab != .transcripts

        if isTargetSvaram && !canSelfPasteIntoSvaramEditor {
            self.accessibilityBridge.writeTextToClipboard(output)
            if updatesPill { self.pillState = .completed(statusMessage) }
        } else if self.autoPasteIntoActiveApp {
            let pasteStatus = "Pasting into \(context.appName.isEmpty ? "active app" : context.appName)"
            if updatesPill { self.pillState = .processing(pasteStatus) }

            _ = await self.accessibilityBridge.pasteText(
                output,
                into: context,
                restoreClipboard: self.restoreClipboardAfterPaste
            )
            guard !Task.isCancelled else { return }
            if updatesPill { self.pillState = .completed(statusMessage) }
        } else {
            self.accessibilityBridge.writeTextToClipboard(output)
            if updatesPill { self.pillState = .completed(statusMessage) }
        }
    }
}
