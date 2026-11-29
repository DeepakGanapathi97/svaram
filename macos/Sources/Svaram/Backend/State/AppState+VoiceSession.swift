import Foundation
import SvaramModels
import SvaramStores
import SvaramAudio
import SvaramAI
import SvaramSystem

extension AppState {
    public func finishVoiceSession() {
        statusResetTask?.cancel()
        statusResetTask = nil
        prewarmKeepaliveTask?.cancel()
        prewarmKeepaliveTask = nil
        micPermissionTask?.cancel()
        micPermissionTask = nil
        currentVoiceSessionId = nil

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

        let currentMode: OutputMode = selectedMode
        let currentModel = effectiveModelId
        let currentKey = apiKey
        let pendingContextTask = contextCaptureTask
        contextCaptureTask = nil
        let initialCapturedContext = activeContext
        let customInstruction = instruction(for: currentMode)
        let terms = dictionaryTerms
        let shouldSkip = (currentMode == .direct)

        let initialStatus: String
        if targetEnhanceId != nil {
            initialStatus = "Enhancing prompt"
        } else if shouldSkip {
            initialStatus = "Transcribing speech"
        } else if currentMode == .smartContextual {
            let appName = initialCapturedContext.appName.isEmpty ? "Active App" : initialCapturedContext.appName
            initialStatus = "Formatting for \(appName)"
        } else {
            initialStatus = currentMode.processingStatusText
        }
        pillState = .processing(initialStatus)
        let startClock = Date()

        activeProcessingTask?.cancel()
        let processingRunId = UUID()
        activeProcessingRunId = processingRunId
        activeProcessingTask = Task { @MainActor [weak self] in
            guard let self = self else { return }
            defer {
                if self.activeProcessingRunId == processingRunId {
                    self.activeProcessingRunId = nil
                    self.activeProcessingTask = nil
                    if let targetId = targetEnhanceId {
                        self.clearEnhanceTransformState(for: targetId)
                    }
                }
            }
            do {
                if let targetId = targetEnhanceId, !self.history.contains(where: { $0.id == targetId }) {
                    self.activeContext = .empty
                    self.pillState = .resting
                    return
                }

                let wavSnapshot = capture.wavData
                let wavDuration = AudioCodec.pcmDurationSeconds(in: wavSnapshot) ?? capture.duration
                let preparedAudio = await Task.detached(priority: .userInitiated) { () -> (data: Data, mimeType: String) in
                    if let aacData = AudioCodec.compressPCMToAACADTS(wavData: wavSnapshot) {
                        return (aacData, "audio/aac")
                    }
                    return (wavSnapshot, "audio/wav")
                }.value
                if let pendingContextTask {
                    await pendingContextTask.value
                }
                guard !Task.isCancelled else { return }
                let currentContext = (self.activeContext != .empty) ? self.activeContext : initialCapturedContext

                if let targetId = targetEnhanceId {
                    try await self.runEnhanceSessionBranch(
                        targetId: targetId,
                        preparedAudio: preparedAudio,
                        wavDuration: wavDuration,
                        captureDuration: capture.duration,
                        currentKey: currentKey,
                        currentModel: currentModel,
                        terms: terms,
                        currentContext: currentContext,
                        processingRunId: processingRunId
                    )
                    return
                }

                let result = try await self.geminiService.processAudio(
                    audioData: preparedAudio.data,
                    mimeType: preparedAudio.mimeType,
                    audioDurationSeconds: wavDuration,
                    apiKey: currentKey,
                    modelId: currentModel,
                    mode: currentMode,
                    skipPolishing: shouldSkip,
                    customSystemInstruction: customInstruction,
                    appContext: currentContext,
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

                let latencyMs = Int(Date().timeIntervalSince(startClock) * 1000)
                let output = self.sanitizeFinalOutput(
                    result.structuredOutput,
                    mode: currentMode,
                    appContext: currentContext,
                    customInstruction: customInstruction,
                    spokenOrSourceText: result.originalTranscript
                )
                guard !output.isEmpty else {
                    self.audioService.playAbortSound()
                    self.pillState = .resting
                    self.activeContext = .empty
                    return
                }

                self.lastOutputText = output
                let spokenWords = max(
                    GeminiPricingEstimator.countWords(in: result.originalTranscript),
                    GeminiPricingEstimator.countWords(in: output)
                )
                let metrics = self.computeAudioMetrics(
                    usage: result.usage,
                    durationSeconds: capture.duration,
                    customInstruction: customInstruction,
                    outputText: output,
                    isPolished: !shouldSkip
                )

                let record = DictationRecord(
                    durationSeconds: capture.duration,
                    activeMode: currentMode,
                    modelId: currentModel,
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
                    estimatedCostUSD: metrics.costUSD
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

                let statusMessage = result.displayStatus.isEmpty ? currentMode.completedStatusText : result.displayStatus
                try await self.deliverOutput(output, statusMessage: statusMessage, context: currentContext)
                self.schedulePillReset(after: 2.2)
            } catch is CancellationError {
                // Cancelled explicitly via Esc / Close
            } catch {
                guard !Task.isCancelled else { return }
                self.pillState = .error(error.localizedDescription)
                self.schedulePillReset(after: 3.0)
            }
        }
    }

    private func runEnhanceSessionBranch(
        targetId: UUID,
        preparedAudio: (data: Data, mimeType: String),
        wavDuration: Double,
        captureDuration: Double,
        currentKey: String,
        currentModel: String,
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

        let result = try await self.geminiService.processAudio(
            audioData: preparedAudio.data,
            mimeType: preparedAudio.mimeType,
            audioDurationSeconds: wavDuration,
            apiKey: currentKey,
            modelId: currentModel,
            mode: .direct,
            skipPolishing: true,
            customSystemInstruction: "",
            appContext: .empty,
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

        let newSpeech = result.originalTranscript.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !newSpeech.isEmpty else {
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
        } else if mode == .smartContextual {
            let smartResult = try await self.geminiService.smartTransformText(
                sourceText: combinedTranscript,
                apiKey: currentKey,
                modelId: currentModel,
                appContext: recordContext,
                dictionaryTerms: terms
            )
            updatedOutput = smartResult.transformedText
            if !smartResult.actionTag.isEmpty {
                updatedActionTag = smartResult.actionTag
            }
            if let u = smartResult.usage {
                rewritePromptTokens = u.promptTokenCount
                rewriteOutputTokens = u.candidatesTokenCount
            } else {
                rewritePromptTokens = GeminiPricingEstimator.estimateTextTokens(text: combinedTranscript) + 120
                rewriteOutputTokens = max(1, GeminiPricingEstimator.estimateTextTokens(text: updatedOutput))
            }
        } else {
            updatedOutput = try await self.geminiService.transformText(
                sourceText: combinedTranscript,
                apiKey: currentKey,
                modelId: currentModel,
                targetMode: mode,
                customSystemInstruction: activeInstruction,
                appContext: recordContext,
                dictionaryTerms: terms
            )
            rewritePromptTokens = GeminiPricingEstimator.estimateTextTokens(text: combinedTranscript) + 120
            rewriteOutputTokens = max(1, GeminiPricingEstimator.estimateTextTokens(text: updatedOutput))
        }

        guard !Task.isCancelled else { return }

        let cleanOutput = sanitizeFinalOutput(
            updatedOutput,
            mode: mode,
            appContext: recordContext,
            customInstruction: activeInstruction,
            spokenOrSourceText: combinedTranscript
        )

        let audioToks = GeminiPricingEstimator.estimateAudioTokens(durationSeconds: captureDuration)
        let sttPromptTokens = (result.usage?.promptTokenCount ?? 0) > 0 ? (result.usage?.promptTokenCount ?? 0) : (audioToks + 120)
        let sttOutputTokens = (result.usage?.candidatesTokenCount ?? 0) > 0 ? (result.usage?.candidatesTokenCount ?? 1) : max(1, GeminiPricingEstimator.estimateTextTokens(text: newSpeech))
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
        spokenOrSourceText: String
    ) -> String {
        let allowStars = mode == .direct || SmartPromptBuilder.shouldAllowMarkdownStars(
            appContext: appContext,
            customInstruction: customInstruction,
            spokenOrSourceText: spokenOrSourceText,
            isCustomInstructionExplicit: !ModeStylePreset.isBuiltInSystemInstruction(customInstruction, for: mode)
        )
        let sanitized = mode == .direct ? raw : SmartPromptBuilder.sanitizeOutput(raw, allowMarkdownStars: allowStars)
        return SmartPromptBuilder.stripJSONArtifactsIfNeeded(sanitized, allowMarkdownStars: allowStars)
            .trimmingCharacters(in: .whitespacesAndNewlines)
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
            candidateTokens = max(1, usage.candidatesTokenCount)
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

    private func deliverOutput(_ output: String, statusMessage: String, context: ActiveAppContext) async throws {
        let isTargetSvaram = context.bundleId == (Bundle.main.bundleIdentifier ?? "com.deepakganapathi.svaram")
            || context.appName == "Svaram"
        let canSelfPasteIntoSvaramEditor = isTargetSvaram
            && self.accessibilityBridge.isTextFieldFocusedInSvaram
            && self.selectedTab != .transcripts

        if isTargetSvaram && !canSelfPasteIntoSvaramEditor {
            self.accessibilityBridge.writeTextToClipboard(output)
            self.pillState = .completed(statusMessage)
        } else if self.autoPasteIntoActiveApp {
            let pasteStatus = "Pasting into \(context.appName.isEmpty ? "active app" : context.appName)"
            self.pillState = .processing(pasteStatus)

            _ = await self.accessibilityBridge.pasteText(
                output,
                into: context,
                restoreClipboard: self.restoreClipboardAfterPaste
            )
            guard !Task.isCancelled else { return }
            self.pillState = .completed(statusMessage)
        } else {
            self.accessibilityBridge.writeTextToClipboard(output)
            self.pillState = .completed(statusMessage)
        }
    }
}
