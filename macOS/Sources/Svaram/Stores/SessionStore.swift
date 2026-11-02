import Foundation
import SwiftUI
import AppKit
import Combine

/// SessionStore manages the live voice session lifecycle, pill states, text capture,
/// insertion into the frontmost application, and background polish/transcribe tasks.
/// Enforces Clean Code Rule 1: strictly under 400 lines.
@MainActor
public final class SessionStore: ObservableObject {
    public enum VerificationState: Equatable {
        case idle
        case verifying
        case valid(Int)
        case invalid(String)
    }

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

    // Transition API key support (until MAC-04 removes BYOK)
    @Published public var apiKey: String = "" {
        didSet {
            KeychainHelper.saveApiKey(apiKey)
            UserDefaults.standard.removeObject(forKey: "svara.apiKey")
            UserDefaults.standard.removeObject(forKey: "geminiflow.apiKey")
        }
    }
    @Published public var apiKeyVerificationState: VerificationState = .idle
    @Published public var fetchedRemoteModels: [String] = []
    @Published public var isApiKeySaved: Bool = false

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

        let envKey = ProcessInfo.processInfo.environment["GEMINI_API_KEY"] ?? ""
        let keychainKey = KeychainHelper.loadApiKey()
        let initialKey = keychainKey ?? envKey
        self.apiKey = initialKey
        self.isApiKeySaved = !initialKey.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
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

        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedKey.isEmpty else {
            pillState = .error("Set Gemini API Key in Settings")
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
                    self.pillState = .error("Microphone permission required")
                    self.schedulePillReset(after: 4.0)
                    return
                }
                do {
                    try audioService.startRecording()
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
        guard let capture = audioService.stopRecording() else {
            pillState = .resting
            return
        }

        if capture.duration < 1.2 {
            audioService.cancelRecording()
            pillState = .resting
            return
        }

        let isSmart = settings?.isSmartContextualPolishingEnabled ?? true
        let currentMode = isSmart ? OutputMode.smartContextual : (settings?.selectedMode ?? .smartContextual)
        let currentKey = apiKey
        let currentContext = activeContext
        let customInstruction = settings?.instruction(for: currentMode) ?? currentMode.defaultSystemInstruction
        let terms = dictionary?.dictionaryTerms ?? []
        let shouldSkip = (currentMode == .direct)

        pillState = .processing("⚡ Transcribing speech...")
        let startClock = Date()

        activeProcessingTask?.cancel()
        activeProcessingTask = Task { [weak self] in
            guard let self = self else { return }
            do {
                let result = try await GeminiService.shared.processAudio(
                    wavData: capture.wavData,
                    apiKey: currentKey,
                    modelId: GeminiService.transcriptionModelId,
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
                    modelId: GeminiService.transcriptionModelId,
                    targetAppName: currentContext.appName,
                    originalTranscript: result.originalTranscript,
                    structuredOutput: output,
                    latencyMs: latencyMs
                )
                await MainActor.run {
                    self.history?.prependHistory(record, retention: self.settings?.historyRetention ?? .sevenDays)
                }

                let inputToks = shouldSkip ? 0 : (GeminiPricingEstimator.estimateTextTokens(text: result.originalTranscript) + 120)
                let outputToks = shouldSkip ? 0 : (GeminiPricingEstimator.estimateTextTokens(text: output) + 64)
                let estCost = GeminiPricingEstimator.calculateCost(
                    audioDurationSeconds: capture.duration,
                    inputTokens: inputToks,
                    outputTokens: outputToks,
                    isPolished: !shouldSkip
                )
                let spokenWords = result.originalTranscript.split { $0.isWhitespace || $0.isNewline }.count
                await MainActor.run {
                    self.wallet?.recordUsageEvent(
                        audioDurationSeconds: capture.duration,
                        inputTokens: inputToks,
                        outputTokens: outputToks,
                        wordCount: spokenWords,
                        isPolished: !shouldSkip,
                        modelSTT: GeminiService.transcriptionModelId,
                        modelRewriter: shouldSkip ? nil : GeminiService.rewritingModelId,
                        estimatedCostUSD: estCost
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

                await MainActor.run { self.pillState = .resting }
            } catch {
                guard !Task.isCancelled else { return }
                await MainActor.run {
                    self.pillState = .error(error.localizedDescription)
                    self.schedulePillReset(after: 3.0)
                }
            }
        }
    }

    public func schedulePillReset(after seconds: Double) {
        statusResetTask?.cancel()
        statusResetTask = Task {
            try? await Task.sleep(nanoseconds: UInt64(seconds * 1_000_000_000))
            if !Task.isCancelled && !self.audioService.isRecording {
                self.pillState = .resting
            }
        }
    }

    public func selectOrGenerateVariant(for recordId: UUID, mode: OutputMode) {
        guard let hist = history, let idx = hist.history.firstIndex(where: { $0.id == recordId }) else { return }
        hist.history[idx].isShowingOriginal = false
        hist.history[idx].activeMode = mode

        if mode == .direct {
            hist.history[idx].variants[mode.rawValue] = hist.history[idx].originalTranscript
            hist.saveHistory()
            hist.copyText(hist.history[idx].originalTranscript, recordId: recordId)
            return
        }

        if let existing = hist.history[idx].variants[mode.rawValue], !existing.isEmpty {
            hist.copyText(existing, recordId: recordId)
            hist.saveHistory()
            return
        }

        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedKey.isEmpty else {
            settings?.selectedTab = .settings
            return
        }

        let source = hist.history[idx].originalTranscript
        let customInstruction = settings?.instruction(for: mode) ?? mode.defaultSystemInstruction
        let terms = dictionary?.dictionaryTerms ?? []
        hist.transformingRecordId = recordId

        Task {
            do {
                let transformed = try await GeminiService.shared.transformText(
                    sourceText: source,
                    apiKey: trimmedKey,
                    modelId: GeminiService.rewritingModelId,
                    targetMode: mode,
                    customSystemInstruction: customInstruction,
                    dictionaryTerms: terms
                )
                if let currentIdx = hist.history.firstIndex(where: { $0.id == recordId }), !transformed.isEmpty {
                    hist.history[currentIdx].variants[mode.rawValue] = transformed
                    hist.history[currentIdx].activeMode = mode
                    hist.history[currentIdx].isShowingOriginal = false
                    hist.saveHistory()
                    hist.copyText(transformed, recordId: recordId)

                    let inToks = GeminiPricingEstimator.estimateTextTokens(text: source) + 120
                    let outToks = GeminiPricingEstimator.estimateTextTokens(text: transformed) + 64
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
            hist.transformingRecordId = nil
        }
    }
}

