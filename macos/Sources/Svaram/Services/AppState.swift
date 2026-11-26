import Foundation
import SwiftUI
import AppKit

@MainActor
public final class AppState: ObservableObject {
    public static let shared = AppState()

    internal static let storageQueue = DispatchQueue(label: "com.deepakganapathi.svaram.storage", qos: .utility)

    internal let defaults: UserDefaults
    internal let customStorageDirectory: URL?
    internal let useKeychain: Bool
    internal let enableSystemMonitors: Bool
    internal let geminiService: GeminiService

    // MARK: - User Settings (No Login Required — Local Only)
    @Published public var apiKey: String {
        didSet {
            defaults.removeObject(forKey: "svara.apiKey")
            defaults.removeObject(forKey: "geminiflow.apiKey")
        }
    }
    @Published public var selectedModelId: String {
        didSet {
            defaults.set(selectedModelId, forKey: "svara.selectedModelId")
            onModelChanged?(selectedModelId)
        }
    }
    @Published public var selectedMode: OutputMode {
        didSet {
            defaults.set(selectedMode.rawValue, forKey: "svara.selectedMode")
            if selectedMode == .direct || selectedMode == .smartContextual {
                isStylePresetsExpanded = false
                isPromptEditorExpanded = false
            }
            editingMode = selectedMode
            draftInstructionText = instruction(for: selectedMode)
            onModeChanged?(selectedMode)
        }
    }
    @Published public var promptStructurePreset: PromptStructurePreset {
        didSet {
            defaults.set(promptStructurePreset.rawValue, forKey: "svara.promptStructurePreset")
            if promptStructurePreset != .customTemplate {
                draftInstructionText = instruction(for: editingMode)
            }
        }
    }
    @Published public var selectedHotkey: HotkeyOption {
        didSet {
            defaults.set(selectedHotkey.rawValue, forKey: "svara.selectedHotkey")
            hotkeyService.selectedHotkey = selectedHotkey
        }
    }
    @Published public var autoPasteIntoActiveApp: Bool {
        didSet { defaults.set(autoPasteIntoActiveApp, forKey: "svara.autoPaste") }
    }
    @Published public var restoreClipboardAfterPaste: Bool {
        didSet { defaults.set(restoreClipboardAfterPaste, forKey: "svara.restoreClipboard") }
    }
    @Published public var showFloatingPill: Bool {
        didSet {
            defaults.set(showFloatingPill, forKey: "svara.showFloatingPill")
            onFloatingPillVisibilityChanged?(showFloatingPill && pillState != .resting)
        }
    }
    @Published public var showDailyStatistics: Bool {
        didSet {
            defaults.set(showDailyStatistics, forKey: "svara.showDailyStatistics")
        }
    }
    @Published public var historyRetention: HistoryRetentionOption {
        didSet {
            defaults.set(historyRetention.rawValue, forKey: "svara.historyRetention")
            purgeExpiredHistory()
        }
    }
    @Published public var selectedCurrency: UsageCurrency {
        didSet {
            defaults.set(selectedCurrency.rawValue, forKey: "svara.selectedCurrency")
        }
    }
    @Published public var usdToInrRate: Double {
        didSet {
            defaults.set(usdToInrRate, forKey: "svara.usdToInrRate")
        }
    }
    @Published public var isFetchingExchangeRate: Bool = false
    @Published public var lastExchangeRateUpdateTime: Date? = nil
    @Published public var exchangeRateFetchStatus: String? = nil

    @Published public var customPrompts: [String: String] = [:] {
        didSet {
            if let data = try? JSONEncoder().encode(customPrompts) {
                defaults.set(data, forKey: "svara.customPrompts")
            }
        }
    }
    @Published public var selectedModePresets: [String: String] = [:] {
        didSet {
            if let data = try? JSONEncoder().encode(selectedModePresets) {
                defaults.set(data, forKey: "svara.selectedModePresets")
            }
        }
    }
    @Published public var dictionaryTerms: [String] = [] {
        didSet {
            defaults.set(dictionaryTerms, forKey: "svara.dictionaryTerms")
        }
    }
    @Published public var history: [DictationRecord] = []
    @Published public var usageHistory: [UsageEvent] = []

    // MARK: - Live Runtime & UI State
    @Published public var selectedTab: HubTab = .history
    @Published public var historySearchQuery: String = ""
    @Published public var pillState: PillIndicatorState = .resting {
        didSet {
            onFloatingPillVisibilityChanged?(showFloatingPill && pillState != .resting)
        }
    }
    @Published public var activeContext: ActiveAppContext = .empty
    @Published public var lastOutputText: String = ""
    @Published public var transformingRecordId: UUID? = nil
    @Published public var transformingRecordIds: Set<UUID> = []
    @Published public var enhancingRecordId: UUID? = nil
    @Published public var pendingDeleteRecordId: UUID? = nil
    @Published public var copiedRecordId: UUID? = nil

    @Published public var apiKeyVerificationState: VerificationState = .idle
    @Published public var fetchedRemoteModels: [String] = []
    @Published public var isApiKeySaved: Bool = false
    @Published public var isByokKeyOverrideExpanded: Bool = false
    @Published public var activePresetPopoverMode: OutputMode? = nil
    @Published public var selectedTranscriptRecordId: UUID? = nil
    @Published public var newDictionaryWord: String = ""
    @Published public var editingMode: OutputMode = .structuredPrompt
    @Published public var draftInstructionText: String = ""
    @Published public var isPillHovering: Bool = false
    @Published public var isModelListExpanded: Bool = false
    @Published public var isStylePresetsExpanded: Bool = false
    @Published public var isPromptEditorExpanded: Bool = false
    @Published public var isShortcutSettingsExpanded: Bool = false
    @Published public var scrollToShortcutSettingsTrigger: Int = 0
    @Published public var scrollToUsageSettingsTrigger: Int = 0

    public func navigateToShortcutSettings() {
        selectedTab = .settings
        scrollToShortcutSettingsTrigger += 1
    }

    public func navigateToUsageSettings() {
        selectedTab = .settings
        scrollToUsageSettingsTrigger += 1
    }

    // Quick test text in Record tab
    @Published public var quickComposeText: String = ""
    @Published public var isQuickTransforming: Bool = false

    public enum VerificationState: Equatable {
        case idle
        case verifying
        case valid(Int)
        case invalid(String)
    }

    // MARK: - Services
    public let audioService: AudioCaptureService
    public let accessibilityBridge: AccessibilityBridge
    public let hotkeyService: GlobalHotkeyService

    public var onFloatingPillVisibilityChanged: ((Bool) -> Void)?
    public var onOpenHubRequested: (() -> Void)?
    public var onModelChanged: ((String) -> Void)?
    public var onModeChanged: ((OutputMode) -> Void)?

    /// Model selection is locked to Gemini 3.5 Flash-Lite
    public func selectModel(_ modelId: String = GeminiService.transcriptionModelId) {
        selectedModelId = GeminiService.transcriptionModelId
    }

    internal var statusResetTask: Task<Void, Never>?
    internal var copiedResetTask: Task<Void, Never>?
    internal var activeProcessingTask: Task<Void, Never>?
    internal var activeProcessingRunId: UUID? = nil
    internal var contextCaptureTask: Task<Void, Never>? = nil
    internal var prewarmKeepaliveTask: Task<Void, Never>?
    internal var retentionTimerTask: Task<Void, Never>?
    internal var micPermissionTask: Task<Void, Never>?
    internal var currentVoiceSessionId: UUID? = nil
    internal var activeEnhanceTargetId: UUID? = nil
    internal var activeTransformTasks: [UUID: Task<Void, Never>] = [:]
    internal var activeTransformTokens: [UUID: UUID] = [:]

    public var effectiveModelId: String {
        return GeminiService.transcriptionModelId
    }

    public var filteredHistory: [DictationRecord] {
        HistoryStore.filter(history, query: historySearchQuery)
    }

    public init(
        defaults: UserDefaults = .standard,
        storageDirectory: URL? = nil,
        enableSystemMonitors: Bool = true,
        useKeychain: Bool = true,
        geminiService: GeminiService = .shared
    ) {
        self.defaults = defaults
        self.customStorageDirectory = storageDirectory
        self.enableSystemMonitors = enableSystemMonitors
        self.useKeychain = useKeychain
        self.geminiService = geminiService
        self.audioService = AudioCaptureService(checkPermissions: enableSystemMonitors)
        self.accessibilityBridge = AccessibilityBridge(observeSystemEvents: enableSystemMonitors)
        self.hotkeyService = GlobalHotkeyService(installMonitors: enableSystemMonitors)

        let envKey = useKeychain ? (ProcessInfo.processInfo.environment["GEMINI_API_KEY"] ?? "") : ""
        let keychainKey = useKeychain ? KeychainHelper.loadApiKey() : nil
        let legacyKey = defaults.string(forKey: "svara.apiKey") ?? defaults.string(forKey: "geminiflow.apiKey")
        let initialKey = keychainKey ?? legacyKey ?? envKey
        self.apiKey = initialKey
        self.isApiKeySaved = !initialKey.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
        if useKeychain && keychainKey == nil && !initialKey.isEmpty {
            KeychainHelper.saveApiKey(initialKey)
        }
        defaults.removeObject(forKey: "svara.apiKey")
        defaults.removeObject(forKey: "geminiflow.apiKey")

        self.selectedModelId = GeminiService.transcriptionModelId

        let initialMode: OutputMode
        if let modeRaw = defaults.string(forKey: "svara.selectedMode"),
           let mode = OutputMode(rawValue: modeRaw) {
            initialMode = mode
        } else {
            initialMode = .smartContextual
        }
        self.selectedMode = initialMode

        if let presetRaw = defaults.string(forKey: "svara.promptStructurePreset"),
           let preset = PromptStructurePreset(rawValue: presetRaw) {
            self.promptStructurePreset = preset
        } else {
            self.promptStructurePreset = .standardSpec
        }

        if let hkRaw = defaults.string(forKey: "svara.selectedHotkey"),
           let hk = HotkeyOption(rawValue: hkRaw) {
            self.selectedHotkey = hk
        } else {
            self.selectedHotkey = .rightOption
        }

        if defaults.object(forKey: "svara.autoPaste") == nil {
            self.autoPasteIntoActiveApp = true
        } else {
            self.autoPasteIntoActiveApp = defaults.bool(forKey: "svara.autoPaste")
        }

        self.restoreClipboardAfterPaste = defaults.bool(forKey: "svara.restoreClipboard")
        SettingsStore.purgeDeprecatedKeys(in: defaults)

        if defaults.object(forKey: "svara.showFloatingPill") == nil {
            self.showFloatingPill = true
        } else {
            self.showFloatingPill = defaults.bool(forKey: "svara.showFloatingPill")
        }

        if defaults.object(forKey: "svara.showDailyStatistics") == nil {
            self.showDailyStatistics = true
        } else {
            self.showDailyStatistics = defaults.bool(forKey: "svara.showDailyStatistics")
        }

        if let retRaw = defaults.string(forKey: "svara.historyRetention"),
           let ret = HistoryRetentionOption(rawValue: retRaw) {
            self.historyRetention = ret
        } else {
            self.historyRetention = .sevenDays
        }

        if let data = defaults.data(forKey: "svara.customPrompts"),
           let decoded = try? JSONDecoder().decode([String: String].self, from: data) {
            self.customPrompts = decoded
        }

        if let data = defaults.data(forKey: "svara.selectedModePresets"),
           let decoded = try? JSONDecoder().decode([String: String].self, from: data) {
            self.selectedModePresets = decoded
        }

        self.dictionaryTerms = DictionaryStore.loadTerms(from: defaults)

        if let curRaw = defaults.string(forKey: "svara.selectedCurrency"),
           let cur = UsageCurrency(rawValue: curRaw) {
            self.selectedCurrency = cur
        } else {
            self.selectedCurrency = UsageCurrency.defaultCurrency()
        }

        let cachedRate = defaults.double(forKey: "svara.usdToInrRate")
        self.usdToInrRate = (cachedRate > 0 && cachedRate != 95.0) ? cachedRate : 86.50

        let lastFetch = defaults.double(forKey: "svara.lastExchangeRateFetchTime")
        if lastFetch > 0 && self.usdToInrRate > 0 {
            let lastDate = Date(timeIntervalSince1970: lastFetch)
            let fmt = DateFormatter()
            fmt.dateFormat = "h:mm a"
            if Calendar.current.isDateInToday(lastDate) {
                self.exchangeRateFetchStatus = "Updated today at \(fmt.string(from: lastDate))"
            }
        }

        self.editingMode = initialMode
        self.draftInstructionText = self.instruction(for: initialMode)
        loadHistory()
        loadUsageHistory()
        purgeExpiredHistory()
        bindHotkeyCallbacks()
        bindAudioCallbacks()
        if enableSystemMonitors {
            startRetentionSweepTimer()
            refreshExchangeRate(force: false)
        }
    }

    private func bindHotkeyCallbacks() {
        hotkeyService.selectedHotkey = selectedHotkey

        hotkeyService.isCurrentlyRecording = { [weak self] in
            self?.audioService.isRecording ?? false
        }

        hotkeyService.isCurrentlyLocked = { [weak self] in
            if case .listeningLocked = self?.pillState { return true }
            return false
        }

        hotkeyService.isSessionActive = { [weak self] in
            guard let self = self else { return false }
            return self.audioService.isRecording || self.micPermissionTask != nil || self.pillState != .resting
        }

        hotkeyService.onStartPushToTalk = { [weak self] in
            self?.startVoiceSession(locked: true)
        }

        hotkeyService.onPromoteToLockedMode = { [weak self] in
            guard let self = self, self.audioService.isRecording else { return }
            self.pillState = .listeningLocked
        }

        hotkeyService.onStopRecording = { [weak self] in
            self?.finishVoiceSession()
        }

        hotkeyService.onCancelRecording = { [weak self] in
            self?.cancelVoiceSession()
        }
    }

    private func bindAudioCallbacks() {
        audioService.onSilenceTimeout = { [weak self] in
            Task { @MainActor [weak self] in
                guard let self = self, self.audioService.isRecording else { return }
                self.handleNoSpeechAbort(reason: "No speech detected")
            }
        }
        audioService.onRecordingInterrupted = { [weak self] in
            Task { @MainActor [weak self] in
                guard let self = self else { return }
                self.cancelVoiceSession()
                self.pillState = .error("Microphone stream interrupted")
                self.schedulePillReset(after: 3.0)
            }
        }
    }

    // MARK: - Voice Recording Lifecycle
    public func previewFloatingPill(duration: Double = 5.0) {
        statusResetTask?.cancel()
        pillState = .listeningLocked
        schedulePillReset(after: duration)
    }

    public func toggleVoiceSessionFromUI() {
        if audioService.isRecording {
            finishVoiceSession()
        } else if micPermissionTask != nil {
            cancelVoiceSession()
        } else {
            startVoiceSession(locked: true)
        }
    }

    public func toggleEnhancePrompt(for recordId: UUID) {
        if audioService.isRecording {
            if enhancingRecordId == recordId {
                finishVoiceSession()
            } else {
                cancelVoiceSession()
                startEnhancingPrompt(for: recordId)
            }
        } else if micPermissionTask != nil {
            cancelVoiceSession()
        } else {
            startEnhancingPrompt(for: recordId)
        }
    }

    public func startEnhancingPrompt(for recordId: UUID) {
        guard history.contains(where: { $0.id == recordId }) else { return }
        self.enhancingRecordId = recordId
        startVoiceSession(locked: true)
    }

    public func startVoiceSession(locked: Bool) {
        guard !audioService.isRecording, micPermissionTask == nil else { return }
        statusResetTask?.cancel()
        statusResetTask = nil
        activeProcessingTask?.cancel()
        activeProcessingTask = nil
        activeProcessingRunId = nil
        clearEnhanceTransformState(for: activeEnhanceTargetId)

        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        let sessionId = UUID()
        currentVoiceSessionId = sessionId

        // IMMEDIATELY show floating pill on screen for zero perceived latency
        self.pillState = locked ? .listeningLocked : .listeningPTT
        self.activeContext = accessibilityBridge.captureContext()
        contextCaptureTask?.cancel()
        contextCaptureTask = Task { @MainActor [weak self] in
            guard let self = self else { return }
            let enriched = await self.accessibilityBridge.captureContextAsync(budgetMs: 180)
            guard !Task.isCancelled, self.currentVoiceSessionId == sessionId else { return }
            self.activeContext = enriched
        }

        // Pre-warm TCP + TLS socket connection while speaking and keep HTTP/2 alive on >20s recordings
        prewarmKeepaliveTask?.cancel()
        prewarmKeepaliveTask = Task { @MainActor [weak self, geminiService = self.geminiService] in
            await geminiService.prewarmConnection(apiKey: trimmedKey)
            while !Task.isCancelled {
                try? await Task.sleep(nanoseconds: 20_000_000_000)
                guard !Task.isCancelled,
                      let self = self,
                      self.audioService.isRecording else {
                    break
                }
                await geminiService.prewarmConnection(apiKey: trimmedKey)
            }
        }

        if audioService.micPermissionGranted {
            do {
                try audioService.startRecording()
            } catch {
                self.prewarmKeepaliveTask?.cancel()
                self.prewarmKeepaliveTask = nil
                self.currentVoiceSessionId = nil
                self.enhancingRecordId = nil
                self.pillState = .error(error.localizedDescription)
                self.schedulePillReset(after: 4.0)
            }
        } else {
            micPermissionTask = Task { @MainActor [weak self] in
                guard let self = self else { return }
                defer { self.micPermissionTask = nil }
                let granted = await self.audioService.requestMicrophonePermission()
                guard !Task.isCancelled, self.currentVoiceSessionId == sessionId else { return }
                guard granted else {
                    self.prewarmKeepaliveTask?.cancel()
                    self.prewarmKeepaliveTask = nil
                    self.currentVoiceSessionId = nil
                    self.enhancingRecordId = nil
                    self.pillState = .error("Microphone permission required")
                    self.schedulePillReset(after: 4.0)
                    return
                }

                do {
                    try self.audioService.startRecording()
                } catch {
                    self.prewarmKeepaliveTask?.cancel()
                    self.prewarmKeepaliveTask = nil
                    self.currentVoiceSessionId = nil
                    self.enhancingRecordId = nil
                    self.pillState = .error(error.localizedDescription)
                    self.schedulePillReset(after: 4.0)
                }
            }
        }
    }

    internal func clearEnhanceTransformState(for targetId: UUID?) {
        if let targetId = targetId {
            transformingRecordIds.remove(targetId)
            if transformingRecordId == targetId {
                transformingRecordId = transformingRecordIds.first
            }
        }
        if activeEnhanceTargetId == targetId {
            activeEnhanceTargetId = nil
        }
    }

    public func cancelVoiceSession() {
        let wasRecording = audioService.isRecording
        let wasAwaitingPermission = (micPermissionTask != nil)
        let wasProcessing: Bool
        if case .processing = pillState {
            wasProcessing = true
        } else {
            wasProcessing = false
        }

        statusResetTask?.cancel()
        statusResetTask = nil
        contextCaptureTask?.cancel()
        contextCaptureTask = nil
        prewarmKeepaliveTask?.cancel()
        prewarmKeepaliveTask = nil
        micPermissionTask?.cancel()
        micPermissionTask = nil
        activeProcessingTask?.cancel()
        activeProcessingTask = nil
        activeProcessingRunId = nil
        currentVoiceSessionId = nil
        clearEnhanceTransformState(for: activeEnhanceTargetId)

        if wasRecording {
            audioService.cancelRecording(playAbortSound: true)
        } else {
            audioService.cancelRecording(playAbortSound: false)
            if wasAwaitingPermission || wasProcessing {
                audioService.playAbortSound()
            }
        }

        activeContext = .empty
        enhancingRecordId = nil
        pillState = .resting
    }

    public func handleNoSpeechAbort(reason: String = "No speech detected") {
        statusResetTask?.cancel()
        statusResetTask = nil
        contextCaptureTask?.cancel()
        contextCaptureTask = nil
        prewarmKeepaliveTask?.cancel()
        prewarmKeepaliveTask = nil
        micPermissionTask?.cancel()
        micPermissionTask = nil
        activeProcessingTask?.cancel()
        activeProcessingTask = nil
        activeProcessingRunId = nil
        currentVoiceSessionId = nil
        clearEnhanceTransformState(for: activeEnhanceTargetId)
        audioService.cancelRecording(playAbortSound: true)
        activeContext = .empty
        enhancingRecordId = nil
        pillState = .error("Didn't catch that")
        schedulePillReset(after: 1.8)
    }

    internal func schedulePillReset(after seconds: Double) {
        statusResetTask?.cancel()
        statusResetTask = Task {
            try? await Task.sleep(nanoseconds: UInt64(seconds * 1_000_000_000))
            if !Task.isCancelled && !self.audioService.isRecording && self.activeProcessingTask == nil {
                self.pillState = .resting
                self.activeContext = .empty
            }
        }
    }
}
