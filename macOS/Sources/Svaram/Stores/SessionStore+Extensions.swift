import Foundation
import SwiftUI
import AppKit

extension SessionStore {
    public func createCardFromQuickText() {
        let raw = quickComposeText.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !raw.isEmpty else { return }
        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedKey.isEmpty else {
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
                } else if mode == .smartContextual {
                    let smartResult = try await GeminiService.shared.smartTransformText(
                        sourceText: raw,
                        apiKey: trimmedKey,
                        modelId: GeminiService.rewritingModelId,
                        appContext: currentContext,
                        dictionaryTerms: terms
                    )
                    out = smartResult.transformedText
                } else {
                    out = try await GeminiService.shared.transformText(
                        sourceText: raw,
                        apiKey: trimmedKey,
                        modelId: GeminiService.rewritingModelId,
                        targetMode: mode,
                        customSystemInstruction: customInst,
                        dictionaryTerms: terms
                    )
                }
                let latencyMs = Int(Date().timeIntervalSince(startClock) * 1000)
                let rec = DictationRecord(
                    durationSeconds: Double(max(3, raw.split(separator: " ").count / 3)),
                    activeMode: mode,
                    modelId: GeminiService.transcriptionModelId,
                    targetAppName: "Svaram Studio",
                    originalTranscript: raw,
                    structuredOutput: out,
                    latencyMs: latencyMs
                )
                self.history?.prependHistory(rec, retention: self.settings?.historyRetention ?? .sevenDays)
                self.quickComposeText = ""
                self.history?.copyText(out, recordId: rec.id)

                if mode != .direct {
                    let inToks = GeminiPricingEstimator.estimateTextTokens(text: raw) + 120
                    let outToks = GeminiPricingEstimator.estimateTextTokens(text: out) + 64
                    let estCost = GeminiPricingEstimator.calculateCost(
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        isPolished: true
                    )
                    self.wallet?.recordUsageEvent(
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        wordCount: 0,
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
            self.isQuickTransforming = false
        }
    }

    public func verifyAndSaveApiKey() {
        let trimmed = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        apiKey = trimmed
        guard !trimmed.isEmpty else {
            apiKeyVerificationState = .invalid("API key cannot be empty")
            return
        }

        isApiKeySaved = true
        apiKeyVerificationState = .verifying
        Task {
            do {
                let models = try await GeminiService.shared.verifyApiKey(trimmed)
                self.fetchedRemoteModels = models.sorted()
                self.apiKeyVerificationState = .valid(models.count)
                self.isApiKeySaved = true
            } catch {
                self.isApiKeySaved = false
                self.apiKeyVerificationState = .invalid(error.localizedDescription)
            }
        }
    }

    public func replaceApiKey() {
        apiKey = ""
        KeychainHelper.deleteApiKey()
        isApiKeySaved = false
        apiKeyVerificationState = .idle
    }
}
