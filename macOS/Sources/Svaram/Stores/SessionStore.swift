// macOS/Sources/Svaram/Stores/SessionStore.swift
// Session lifecycle, floating pill state machine, and audio capture coordination (< 400 lines).

import Foundation
import SwiftUI
import AppKit

@MainActor
public final class SessionStore: ObservableObject {
    // Pill and Dictation State
    @Published public var pillState: PillIndicatorState = .resting {
        didSet {
            if pillState != .resting {
                lastActivePillState = pillState
            }
            onPillStateChanged?(pillState)
        }
    }
    public private(set) var lastActivePillState: PillIndicatorState = .listeningLocked

    @Published public var activeContext: ActiveAppContext = .empty
    @Published public var lastOutputText: String = ""
    @Published public var isPillHovering: Bool = false
    @Published public var quickComposeText: String = ""
    @Published public var isQuickTransforming: Bool = false

    // Dependencies
    weak var settings: SettingsStore?
    weak var history: HistoryStore?
    weak var dictionary: DictionaryStore?
    weak var wallet: WalletStore?
    let audioService: AudioCaptureService
    let accessibilityBridge: AccessibilityBridge

    // Background task management
    var statusResetTask: Task<Void, Never>?
    var activeProcessingTask: Task<Void, Never>?
    var contextCaptureTask: Task<ActiveAppContext, Never>?

    // Retry state (MAC-05)
    var lastFailedCapture: AudioCaptureResult?
    var lastFailedContext: ActiveAppContext?
    var lastFailedIdempotencyKey: String?

    // Callbacks
    public var onPillStateChanged: ((PillIndicatorState) -> Void)?
    public var onOpenHubRequested: (() -> Void)?

    public init(
        audioService: AudioCaptureService,
        accessibilityBridge: AccessibilityBridge,
        settings: SettingsStore? = nil,
        history: HistoryStore? = nil,
        dictionary: DictionaryStore? = nil,
        wallet: WalletStore? = nil
    ) {
        self.audioService = audioService
        self.accessibilityBridge = accessibilityBridge
        self.settings = settings
        self.history = history
        self.dictionary = dictionary
        self.wallet = wallet
    }

    public func setDependencies(
        settings: SettingsStore,
        history: HistoryStore,
        dictionary: DictionaryStore,
        wallet: WalletStore
    ) {
        self.settings = settings
        self.history = history
        self.dictionary = dictionary
        self.wallet = wallet
    }

    public func previewFloatingPill(duration: Double = 5.0) {
        statusResetTask?.cancel()
        pillState = .listeningLocked
        schedulePillReset(after: duration)
    }

    public func toggleVoiceSessionFromUI() {
        if audioService.isRecording {
            finishVoiceSession()
        } else {
            startVoiceSession(locked: true)
        }
    }

    public func startVoiceSession(locked: Bool) {
        statusResetTask?.cancel()

        guard AuthService.shared.isAuthenticated || CommandLine.arguments.contains("--validate-ui") else {
            pillState = .error("Sign in required")
            settings?.selectedTab = .settings
            onOpenHubRequested?()
            schedulePillReset(after: 3.5)
            return
        }

        // MAC-05: Pre-warm TLS connection immediately at key-down
        SvaramAPIClient.shared.prewarm()

        self.pillState = locked ? .listeningLocked : .listeningPTT

        // MAC-05: Capture context on background task with 150ms budget; non-blocking
        self.contextCaptureTask = Task {
            await ContextCaptureService.shared.captureContext(budgetMs: 150)
        }

        if audioService.micPermissionGranted {
            do {
                try audioService.startRecording()
            } catch {
                self.pillState = .error(error.localizedDescription)
                self.schedulePillReset(after: 4.0)
            }
        } else {
            Task {
                let granted = await audioService.requestMicrophonePermission()
                guard granted else {
                    self.pillState = .error("Microphone access denied")
                    self.schedulePillReset(after: 4.0)
                    return
                }
                do {
                    try self.audioService.startRecording()
                } catch {
                    self.pillState = .error(error.localizedDescription)
                    self.schedulePillReset(after: 4.0)
                }
            }
        }
    }

    public func cancelVoiceSession() {
        statusResetTask?.cancel()
        activeProcessingTask?.cancel()
        contextCaptureTask?.cancel()
        audioService.cancelRecording()
        lastFailedCapture = nil
        lastFailedIdempotencyKey = nil
        pillState = .resting
    }

    public func finishVoiceSession() {
        statusResetTask?.cancel()
        activeProcessingTask?.cancel()

        activeProcessingTask = Task { [weak self] in
            guard let self = self else { return }
            await self.handleFinishVoiceSession()
        }
    }

    private func handleFinishVoiceSession() async {
        guard let capture = await audioService.stopRecording() else {
            pillState = .resting
            return
        }

        // BUG-07: Recordings under 0.6s show hint instead of being dropped silently
        guard capture.duration >= 0.6 else {
            pillState = .error("Hold on, keep talking")
            schedulePillReset(after: 1.5)
            return
        }

        let isSmart = settings?.isSmartContextualPolishingEnabled ?? true
        let currentMode = isSmart ? OutputMode.smartContextual : (settings?.selectedMode ?? .smartContextual)
        let terms = dictionary?.dictionaryTerms ?? []
        let shouldSkip = (currentMode == .direct)

        pillState = .processing("⚡ Transcribing speech...")
        let startClock = Date()

        let context = await contextCaptureTask?.value ?? activeContext
        self.activeContext = context

        let idempotencyKey = UUID().uuidString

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

            guard !Task.isCancelled else { return }
            let output = result.structuredOutput
            guard !output.isEmpty else {
                pillState = .resting
                return
            }

            self.lastOutputText = output
            self.lastFailedCapture = nil
            self.lastFailedIdempotencyKey = nil

            // MAC-05: Insert text FIRST (critical path)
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

            // BUG-03: Show completed state for 1.2s with label from response
            self.pillState = .completed(result.displayStatus)
            self.schedulePillReset(after: 1.2)

            // MAC-05: Off-critical-path persistence and metrics beacon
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
                    let spokenWords = result.originalTranscript.split { $0.isWhitespace || $0.isNewline }.count
                    self.wallet?.recordUsageEvent(
                        audioDurationSeconds: capture.duration,
                        inputTokens: 0,
                        outputTokens: 0,
                        wordCount: spokenWords,
                        isPolished: !shouldSkip,
                        modelSTT: "",
                        modelRewriter: nil,
                        estimatedCostUSD: 0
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
            guard !Task.isCancelled else { return }
            self.lastFailedCapture = capture
            self.lastFailedContext = context
            self.lastFailedIdempotencyKey = idempotencyKey
            if let apiErr = error as? SvaramAPIError, apiErr.code == .insufficientBalance {
                self.pillState = .error("Out of minutes · Top up")
            } else {
                self.pillState = .error(error.localizedDescription)
            }
            self.schedulePillReset(after: 4.0)
        }
    }

    public func schedulePillReset(after seconds: Double) {
        statusResetTask?.cancel()
        statusResetTask = Task { [weak self] in
            try? await Task.sleep(nanoseconds: UInt64(seconds * 1_000_000_000))
            guard !Task.isCancelled else { return }
            self?.pillState = .resting
        }
    }
}
