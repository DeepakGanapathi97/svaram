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
    private var statusResetTask: Task<Void, Never>?
    private var activeProcessingTask: Task<Void, Never>?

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

        self.pillState = locked ? .listeningLocked : .listeningPTT
        self.activeContext = accessibilityBridge.captureContext()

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
        audioService.cancelRecording()
        pillState = .resting
    }

    public func finishVoiceSession() {
        statusResetTask?.cancel()
        guard let capture = audioService.stopRecording() else {
            pillState = .resting
            return
        }

        guard capture.duration >= 0.5 else {
            pillState = .error("Too short")
            schedulePillReset(after: 1.5)
            return
        }

        let isSmart = settings?.isSmartContextualPolishingEnabled ?? true
        let currentMode = isSmart ? OutputMode.smartContextual : (settings?.selectedMode ?? .smartContextual)
        let customInstruction = settings?.instruction(for: currentMode) ?? currentMode.defaultSystemInstruction
        let terms = dictionary?.dictionaryTerms ?? []
        let currentContext = activeContext
        let shouldSkip = (currentMode == .direct)

        pillState = .processing("⚡ Transcribing speech...")
        let startClock = Date()

        activeProcessingTask?.cancel()
        activeProcessingTask = Task { [weak self] in
            guard let self = self else { return }
            do {
                let result = try await SvaramAPIClient.shared.processAudio(
                    wavData: capture.wavData,
                    durationSeconds: capture.duration,
                    mode: currentMode,
                    skipPolishing: shouldSkip,
                    customSystemInstruction: customInstruction,
                    appContext: currentContext,
                    dictionaryTerms: terms,
                    onStatusUpdate: { [weak self] status in
                        Task { @MainActor [weak self] in
                            self?.pillState = .processing(status)
                        }
                    }
                )

                guard !Task.isCancelled else { return }
                let latencyMs = Int(Date().timeIntervalSince(startClock) * 1000)
                let output = result.structuredOutput
                guard !output.isEmpty else {
                    await MainActor.run { self.pillState = .resting }
                    return
                }

                await MainActor.run { self.lastOutputText = output }

                let record = DictationRecord(
                    durationSeconds: capture.duration,
                    activeMode: currentMode,
                    modelId: "",
                    targetAppName: currentContext.appName,
                    originalTranscript: result.originalTranscript,
                    structuredOutput: output,
                    latencyMs: latencyMs
                )
                await MainActor.run {
                    self.history?.prependHistory(record, retention: self.settings?.historyRetention ?? .sevenDays)
                }

                let spokenWords = result.originalTranscript.split { $0.isWhitespace || $0.isNewline }.count
                await MainActor.run {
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

                if self.settings?.autoPasteIntoActiveApp ?? true {
                    _ = await self.accessibilityBridge.pasteText(
                        output,
                        into: currentContext,
                        restoreClipboard: self.settings?.restoreClipboardAfterPaste ?? false
                    )
                } else {
                    NSPasteboard.general.clearContents()
                    NSPasteboard.general.setString(output, forType: .string)
                }

                await MainActor.run {
                    self.pillState = .completed(currentMode.completedStatusText)
                    self.schedulePillReset(after: 1.2)
                }
            } catch {
                guard !Task.isCancelled else { return }
                await MainActor.run {
                    self.pillState = .error(error.localizedDescription)
                    self.schedulePillReset(after: 4.0)
                }
            }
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
