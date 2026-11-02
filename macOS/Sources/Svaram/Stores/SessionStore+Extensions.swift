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
}
