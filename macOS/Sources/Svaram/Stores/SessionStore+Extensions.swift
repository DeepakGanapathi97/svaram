// macOS/Sources/Svaram/Stores/SessionStore+Extensions.swift
// Quick text transformations and studio text entry helpers (< 100 lines).

import Foundation
import SwiftUI
import AppKit

extension SessionStore {
    public func createCardFromQuickText() {
        let raw = quickComposeText.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !raw.isEmpty else { return }

        guard AuthService.shared.isAuthenticated || CommandLine.arguments.contains("--validate-ui") else {
            settings?.selectedTab = .settings
            return
        }

        isQuickTransforming = true
        let isSmart = settings?.isSmartContextualPolishingEnabled ?? true
        let mode = isSmart ? OutputMode.smartContextual : (settings?.selectedMode ?? .smartContextual)
        let customInst = settings?.instruction(for: mode) ?? mode.defaultSystemInstruction
        let terms = dictionary?.dictionaryTerms ?? []
        let currentContext = activeContext
        let startClock = Date()

        Task {
            do {
                let out: String
                if mode == .direct {
                    out = raw
                } else {
                    out = try await SvaramAPIClient.shared.transformText(
                        sourceText: raw,
                        targetMode: mode,
                        appContext: currentContext,
                        customSystemInstruction: customInst,
                        dictionaryTerms: terms
                    )
                }
                let latencyMs = Int(Date().timeIntervalSince(startClock) * 1000)
                let rec = DictationRecord(
                    durationSeconds: Double(max(3, raw.split(separator: " ").count / 3)),
                    activeMode: mode,
                    modelId: "",
                    targetAppName: "Svaram Studio",
                    originalTranscript: raw,
                    structuredOutput: out,
                    latencyMs: latencyMs
                )
                self.history?.prependHistory(rec, retention: self.settings?.historyRetention ?? .sevenDays)
                self.quickComposeText = ""
                self.history?.copyText(out, recordId: rec.id)

                if mode != .direct {
                    self.wallet?.recordUsageEvent(
                        audioDurationSeconds: 0,
                        inputTokens: 0,
                        outputTokens: 0,
                        wordCount: 0,
                        isPolished: true,
                        modelSTT: "",
                        modelRewriter: nil,
                        estimatedCostUSD: 0
                    )
                }
            } catch {
                self.pillState = .error(error.localizedDescription)
                self.schedulePillReset(after: 3.5)
            }
            self.isQuickTransforming = false
        }
    }

    // Deprecated BYOK no-ops maintained for transitional compatibility
    public func verifyAndSaveApiKey() {}
    public func replaceApiKey() {}

    // MARK: - Retry Last Failed Session (MAC-05)

    public func retryLastFailedVoiceSession() {
        guard let capture = lastFailedCapture,
              let context = lastFailedContext,
              let idempotencyKey = lastFailedIdempotencyKey else {
            startVoiceSession(locked: true)
            return
        }

        statusResetTask?.cancel()
        activeProcessingTask?.cancel()

        activeProcessingTask = Task { [weak self] in
            guard let self = self else { return }
            let isSmart = self.settings?.isSmartContextualPolishingEnabled ?? true
            let currentMode = isSmart ? OutputMode.smartContextual : (self.settings?.selectedMode ?? .smartContextual)
            let terms = self.dictionary?.dictionaryTerms ?? []
            let shouldSkip = (currentMode == .direct)

            self.pillState = .processing("Retrying...")
            let startClock = Date()

            do {
                let result = try await SvaramAPIClient.shared.processAudio(
                    audioData: capture.audioData,
                    durationSeconds: capture.duration,
                    mode: currentMode,
                    skipPolishing: shouldSkip,
                    appContext: context,
                    dictionaryTerms: terms,
                    mimeType: capture.mimeType,
                    filename: capture.filename,
                    idempotencyKey: idempotencyKey,
                    onStatusUpdate: { [weak self] status in
                        Task { @MainActor [weak self] in
                            self?.pillState = .processing(status)
                        }
                    }
                )

                let output = result.structuredOutput
                self.lastOutputText = output
                self.lastFailedCapture = nil
                self.lastFailedIdempotencyKey = nil

                var pasteSuccess = false
                if self.settings?.autoPasteIntoActiveApp ?? true {
                    let outcome = await TextInsertionService.shared.pasteText(
                        output,
                        into: context,
                        isAccessibilityTrusted: self.accessibilityBridge.isAccessibilityTrusted,
                        isTextFieldFocusedInSvaram: self.accessibilityBridge.isTextFieldFocusedInSvaram,
                        savedFocusedElement: ContextCaptureService.shared.savedFocusedElement,
                        savedTargetPID: ContextCaptureService.shared.savedTargetPID,
                        lastTargetApp: (bundleId: context.bundleId, appName: context.appName, processIdentifier: context.processIdentifier),
                        restoreClipboard: self.settings?.restoreClipboardAfterPaste ?? true
                    )
                    pasteSuccess = outcome.success
                } else {
                    NSPasteboard.general.clearContents()
                    NSPasteboard.general.setString(output, forType: .string)
                    pasteSuccess = true
                }

                self.pillState = .completed(result.displayStatus)
                self.schedulePillReset(after: 1.2)

                Task.detached(priority: .utility) { [weak self] in
                    guard let self = self else { return }
                    let latencyMs = Int(Date().timeIntervalSince(startClock) * 1000)
                    let record = DictationRecord(
                        durationSeconds: capture.duration,
                        activeMode: currentMode,
                        modelId: "",
                        targetAppName: context.appName,
                        originalTranscript: result.originalTranscript,
                        structuredOutput: output,
                        latencyMs: latencyMs
                    )
                    await MainActor.run {
                        self.history?.prependHistory(record, retention: self.settings?.historyRetention ?? .sevenDays)
                        self.wallet?.updateBalance(
                            trialMinutes: self.wallet?.trialMinutesRemaining ?? 0,
                            paidMinutes: result.newBalanceSeconds / 60,
                            trialExpiresAt: self.wallet?.trialExpiresAt
                        )
                    }

                    var timings = result.timings
                    timings["inserted_ms"] = Date().timeIntervalSince1970 * 1000
                    timings["total_latency_ms"] = Double(latencyMs)
                    SvaramAPIClient.shared.sendMetricsBeacon(
                        dictationId: result.dictationId,
                        timings: timings,
                        insertionOutcome: pasteSuccess ? "pasted" : "copied"
                    )
                }
            } catch {
                if let apiErr = error as? SvaramAPIError, apiErr.code == .insufficientBalance {
                    self.pillState = .error("Out of minutes · Top up")
                } else {
                    self.pillState = .error(error.localizedDescription)
                }
                self.schedulePillReset(after: 4.0)
            }
        }
    }

    // MARK: - Transform Record

    public func transformRecord(recordId: UUID, mode: OutputMode) {
        guard let hist = history,
              let idx = hist.history.firstIndex(where: { $0.id == recordId }) else {
            return
        }

        guard AuthService.shared.isAuthenticated || CommandLine.arguments.contains("--validate-ui") else {
            settings?.selectedTab = .settings
            return
        }

        let source = hist.history[idx].originalTranscript
        let customInstruction = settings?.instruction(for: mode) ?? mode.defaultSystemInstruction
        let terms = dictionary?.dictionaryTerms ?? []
        hist.transformingRecordId = recordId

        Task {
            do {
                let transformed = try await SvaramAPIClient.shared.transformText(
                    sourceText: source,
                    targetMode: mode,
                    appContext: activeContext,
                    customSystemInstruction: customInstruction,
                    dictionaryTerms: terms
                )
                if let currentIdx = hist.history.firstIndex(where: { $0.id == recordId }), !transformed.isEmpty {
                    hist.history[currentIdx].variants[mode.rawValue] = transformed
                    hist.history[currentIdx].activeMode = mode
                    hist.history[currentIdx].isShowingOriginal = false
                    hist.saveHistory()
                    hist.copyText(transformed, recordId: recordId)

                    self.wallet?.recordUsageEvent(
                        audioDurationSeconds: 0,
                        inputTokens: 0,
                        outputTokens: 0,
                        wordCount: 0,
                        isPolished: true,
                        modelSTT: "",
                        modelRewriter: nil,
                        estimatedCostUSD: 0
                    )
                }
            } catch {
                self.pillState = .error(error.localizedDescription)
                self.schedulePillReset(after: 3.5)
            }
            hist.transformingRecordId = nil
        }
    }
}
