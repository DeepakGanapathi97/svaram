import Foundation
import AppKit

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

        // Accidental micro-tap guard (< 0.8s) -> abort silently with Pop sound without showing error banner or API call
        if capture.duration < 0.8 {
            audioService.playAbortSound()
            clearEnhanceTransformState(for: activeEnhanceTargetId)
            activeContext = .empty
            enhancingRecordId = nil
            pillState = .resting
            return
        }

        // Dual-layer speech verification: real-time meter levels + raw PCM waveform energy
        let liveDetectedSpeech = capture.hasDetectedSpeech
        let pcmDetectedSpeech = AudioCaptureService.hasAudibleSpeech(in: capture.wavData)
        let speechPresent = liveDetectedSpeech || pcmDetectedSpeech

        // If no speech was detected in a deliberate >0.8s session:
        // Play abort Pop sound and show non-blocking "Didn't catch that" feedback cue.
        if !speechPresent {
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
            initialStatus = "Enhancing prompt..."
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

                // Encode 16 kHz mono WAV -> 24 kbps ADTS AAC off MainActor (~9-10x smaller upload payload)
                let wavSnapshot = capture.wavData
                let wavDuration = AudioCaptureService.pcmDurationSeconds(in: wavSnapshot) ?? capture.duration
                let preparedAudio = await Task.detached(priority: .userInitiated) { () -> (data: Data, mimeType: String) in
                    if let aacData = AudioCaptureService.compressPCMToAACADTS(wavData: wavSnapshot) {
                        return (aacData, "audio/aac")
                    }
                    return (wavSnapshot, "audio/wav")
                }.value
                if let pendingContextTask {
                    await pendingContextTask.value
                }
                guard !Task.isCancelled else { return }
                let currentContext = (self.activeContext != .empty) ? self.activeContext : initialCapturedContext

                // MARK: - Branch A: Append / Enhance Context for Existing Prompt Card
                if let targetId = targetEnhanceId {
                    guard let recordIndex = self.history.firstIndex(where: { $0.id == targetId }) else {
                        self.activeContext = .empty
                        self.pillState = .resting
                        return
                    }
                    self.pillState = .processing("Enhancing prompt...")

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
                    let allowStars = mode == .direct || SmartPromptBuilder.shouldAllowMarkdownStars(
                        appContext: recordContext,
                        customInstruction: activeInstruction,
                        spokenOrSourceText: combinedTranscript,
                        isCustomInstructionExplicit: !ModeStylePreset.isBuiltInSystemInstruction(activeInstruction, for: mode)
                    )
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

                    let cleanOutput = SmartPromptBuilder.stripJSONArtifactsIfNeeded(
                        mode == .direct ? updatedOutput : SmartPromptBuilder.sanitizeOutput(updatedOutput, allowMarkdownStars: allowStars),
                        allowMarkdownStars: allowStars
                    ).trimmingCharacters(in: .whitespacesAndNewlines)
                    let audioToks = GeminiPricingEstimator.estimateAudioTokens(durationSeconds: capture.duration)
                    let sttPromptTokens = (result.usage?.promptTokenCount ?? 0) > 0 ? (result.usage?.promptTokenCount ?? 0) : (audioToks + 120)
                    let sttOutputTokens = (result.usage?.candidatesTokenCount ?? 0) > 0 ? (result.usage?.candidatesTokenCount ?? 1) : max(1, GeminiPricingEstimator.estimateTextTokens(text: newSpeech))
                    let totalPromptTokens = sttPromptTokens + rewritePromptTokens
                    let totalOutputTokens = sttOutputTokens + rewriteOutputTokens
                    let additionalInputTokens = max(0, totalPromptTokens - audioToks)
                    let enhanceCost = GeminiPricingEstimator.calculateCost(
                        actualPromptTokens: totalPromptTokens,
                        actualCandidateTokens: totalOutputTokens,
                        audioDurationSeconds: capture.duration,
                        inputTokens: additionalInputTokens,
                        outputTokens: totalOutputTokens,
                        isPolished: mode != .direct
                    )

                    if let currentIdx = self.history.firstIndex(where: { $0.id == targetId }) {
                        self.history[currentIdx].originalTranscript = combinedTranscript
                        self.history[currentIdx].variants[mode.rawValue] = cleanOutput
                        self.history[currentIdx].actionTag = updatedActionTag
                        self.history[currentIdx].durationSeconds += capture.duration
                        self.history[currentIdx].isShowingOriginal = false
                        self.history[currentIdx].promptTokens = (self.history[currentIdx].promptTokens ?? 0) + totalPromptTokens
                        self.history[currentIdx].candidateTokens = (self.history[currentIdx].candidateTokens ?? 0) + totalOutputTokens
                        self.history[currentIdx].estimatedCostUSD = (self.history[currentIdx].estimatedCostUSD ?? 0) + enhanceCost
                        self.saveHistory()
                        self.copyRecord(self.history[currentIdx])
                    }
                    self.recordUsageEvent(
                        audioDurationSeconds: capture.duration,
                        inputTokens: additionalInputTokens,
                        outputTokens: totalOutputTokens,
                        wordCount: GeminiPricingEstimator.countWords(in: newSpeech),
                        isPolished: mode != .direct,
                        modelSTT: GeminiService.transcriptionModelId,
                        modelRewriter: mode == .direct ? nil : GeminiService.rewritingModelId,
                        estimatedCostUSD: enhanceCost
                    )
                    self.activeContext = .empty
                    self.pillState = .completed("Prompt enhanced & copied!")
                    self.schedulePillReset(after: 1.8)
                    return
                }

                // MARK: - Branch B: Regular New Dictation Session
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
                let allowBranchBStars = shouldSkip || SmartPromptBuilder.shouldAllowMarkdownStars(
                    appContext: currentContext,
                    customInstruction: customInstruction,
                    spokenOrSourceText: result.originalTranscript,
                    isCustomInstructionExplicit: !ModeStylePreset.isBuiltInSystemInstruction(customInstruction, for: currentMode)
                )
                let cleanOutput = SmartPromptBuilder.stripJSONArtifactsIfNeeded(
                    result.structuredOutput,
                    allowMarkdownStars: allowBranchBStars
                ).trimmingCharacters(in: .whitespacesAndNewlines)
                guard !cleanOutput.isEmpty else {
                    self.audioService.playAbortSound()
                    self.pillState = .resting
                    self.activeContext = .empty
                    return
                }

                let output = cleanOutput
                self.lastOutputText = output

                let audioToks = GeminiPricingEstimator.estimateAudioTokens(durationSeconds: capture.duration)
                let spokenWords = max(
                    GeminiPricingEstimator.countWords(in: result.originalTranscript),
                    GeminiPricingEstimator.countWords(in: output)
                )

                let promptTokens: Int
                let candidateTokens: Int

                if let usage = result.usage, usage.promptTokenCount > 0 {
                    promptTokens = usage.promptTokenCount
                    candidateTokens = max(1, usage.candidatesTokenCount)
                } else {
                    let promptInstructionTokens = customInstruction.isEmpty ? 120 : (GeminiPricingEstimator.estimateTextTokens(text: customInstruction) + 120)
                    promptTokens = audioToks + promptInstructionTokens
                    candidateTokens = max(1, GeminiPricingEstimator.estimateTextTokens(text: output))
                }

                let additionalInputTokens = max(0, promptTokens - audioToks)

                let estCost = GeminiPricingEstimator.calculateCost(
                    actualPromptTokens: promptTokens,
                    actualCandidateTokens: candidateTokens,
                    audioDurationSeconds: capture.duration,
                    inputTokens: additionalInputTokens,
                    outputTokens: candidateTokens,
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
                    promptTokens: promptTokens,
                    candidateTokens: candidateTokens,
                    estimatedCostUSD: estCost
                )
                self.prependHistory(record)
                self.recordUsageEvent(
                    audioDurationSeconds: capture.duration,
                    inputTokens: additionalInputTokens,
                    outputTokens: candidateTokens,
                    wordCount: spokenWords,
                    isPolished: !shouldSkip,
                    modelSTT: GeminiService.transcriptionModelId,
                    modelRewriter: shouldSkip ? nil : GeminiService.rewritingModelId,
                    estimatedCostUSD: estCost
                )

                let statusMessage = result.displayStatus.isEmpty ? currentMode.completedStatusText : result.displayStatus
                let isTargetSvaram = currentContext.bundleId == (Bundle.main.bundleIdentifier ?? "com.deepakganapathi.svaram")
                    || currentContext.appName == "Svaram"
                let canSelfPasteIntoSvaramEditor = isTargetSvaram
                    && self.accessibilityBridge.isTextFieldFocusedInSvaram
                    && self.selectedTab != .history

                if isTargetSvaram && !canSelfPasteIntoSvaramEditor {
                    self.accessibilityBridge.writeTextToClipboard(output)
                    self.pillState = .completed(statusMessage)
                } else if self.autoPasteIntoActiveApp {
                    let pasteStatus = "Pasting into \(currentContext.appName.isEmpty ? "active app" : currentContext.appName)"
                    self.pillState = .processing(pasteStatus)

                    _ = await self.accessibilityBridge.pasteText(
                        output,
                        into: currentContext,
                        restoreClipboard: self.restoreClipboardAfterPaste
                    )
                    guard !Task.isCancelled else { return }
                    self.pillState = .completed(statusMessage)
                } else {
                    self.accessibilityBridge.writeTextToClipboard(output)
                    self.pillState = .completed(statusMessage)
                }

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
}
