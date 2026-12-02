import Foundation
import Combine
import SvaramModels
import SvaramStores
import SvaramAudio
import SvaramAI
import SvaramSystem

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
            defaults.removeObject(forKey: "svaram.apiKey")
            defaults.removeObject(forKey: "geminiflow.apiKey")
        }
    }
    @Published public var selectedModelId: String {
        didSet {
            defaults.set(selectedModelId, forKey: PreferencesKeys.selectedModelId)
            onModelChanged?(selectedModelId)
        }
    }
    @Published public var selectedMode: OutputMode {
        didSet {
            defaults.set(selectedMode.rawValue, forKey: PreferencesKeys.selectedMode)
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
            defaults.set(promptStructurePreset.rawValue, forKey: PreferencesKeys.promptStructurePreset)
            if promptStructurePreset != .customTemplate {
                draftInstructionText = instruction(for: editingMode)
            }
        }
    }
    @Published public var selectedHotkey: HotkeyOption {
        didSet {
            defaults.set(selectedHotkey.rawValue, forKey: PreferencesKeys.selectedHotkey)
            hotkeyService.selectedHotkey = selectedHotkey
        }
    }
    @Published public var autoPasteIntoActiveApp: Bool {
        didSet { defaults.set(autoPasteIntoActiveApp, forKey: PreferencesKeys.autoPaste) }
    }
    @Published public var restoreClipboardAfterPaste: Bool {
        didSet { defaults.set(restoreClipboardAfterPaste, forKey: PreferencesKeys.restoreClipboard) }
    }
    @Published public var showFloatingPill: Bool {
        didSet {
            defaults.set(showFloatingPill, forKey: PreferencesKeys.showFloatingPill)
            onFloatingPillVisibilityChanged?(shouldShowFloatingPill)
        }
    }
    @Published public var showDailyStatistics: Bool {
        didSet {
            defaults.set(showDailyStatistics, forKey: PreferencesKeys.showDailyStatistics)
        }
    }
    @Published public var appearance: AppearancePreference = .system {
        didSet {
            defaults.set(appearance.rawValue, forKey: PreferencesKeys.appearance)
            onAppearanceChanged?(appearance)
        }
    }
    @Published public var historyRetention: HistoryRetentionOption {
        didSet {
            defaults.set(historyRetention.rawValue, forKey: PreferencesKeys.historyRetention)
            purgeExpiredHistory()
        }
    }
    @Published public var selectedCurrency: UsageCurrency {
        didSet {
            defaults.set(selectedCurrency.rawValue, forKey: PreferencesKeys.selectedCurrency)
        }
    }
    @Published public var usdToInrRate: Double {
        didSet {
            defaults.set(usdToInrRate, forKey: PreferencesKeys.usdToInrRate)
        }
    }
    @Published public var isFetchingExchangeRate: Bool = false
    @Published public var lastExchangeRateUpdateTime: Date? = nil
    @Published public var exchangeRateFetchStatus: String? = nil

    @Published public var customPrompts: [String: String] = [:] {
        didSet {
            if let data = try? JSONEncoder().encode(customPrompts) {
                defaults.set(data, forKey: PreferencesKeys.customPrompts)
            }
        }
    }
    @Published public var selectedModePresets: [String: String] = [:] {
        didSet {
            if let data = try? JSONEncoder().encode(selectedModePresets) {
                defaults.set(data, forKey: PreferencesKeys.selectedModePresets)
            }
        }
    }
    @Published public var dictionaryTerms: [String] = [] {
        didSet {
            defaults.set(dictionaryTerms, forKey: PreferencesKeys.dictionaryTerms)
        }
    }
    @Published public var history: [DictationRecord] = []
    @Published public var usageHistory: [UsageEvent] = []

    // MARK: - Live Runtime & UI State
    @Published public var selectedTab: HubTab = .transcripts
    @Published public var historySearchQuery: String = ""
    @Published public var pillState: PillIndicatorState = .resting {
        didSet {
            if pillState == .resting && activeDictationTarget != .external {
                activeDictationTarget = .external
            }
            onFloatingPillVisibilityChanged?(shouldShowFloatingPill)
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
    @Published public private(set) var isAccessibilityTrusted: Bool = false

    public func navigateToShortcutSettings() {
        selectedTab = .preferences
        scrollToShortcutSettingsTrigger += 1
    }

    public func navigateToUsageSettings() {
        selectedTab = .preferences
        scrollToUsageSettingsTrigger += 1
    }

    // Quick test text in Studio tab
    @Published public var quickComposeText: String = ""
    @Published public var isQuickTransforming: Bool = false

    public enum VerificationState: Equatable, Sendable {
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
    public var onAppearanceChanged: ((AppearancePreference) -> Void)?

    public func selectModel(_ modelId: String = GeminiModelInfo.transcriptionModelId) {
        _ = modelId
        selectedModelId = GeminiModelInfo.transcriptionModelId
    }

    // MARK: - First-launch setup
    @Published public internal(set) var hasCompletedSetup: Bool = false {
        didSet { defaults.set(hasCompletedSetup, forKey: PreferencesKeys.hasCompletedSetup) }
    }
    @Published public internal(set) var hasDictatedOnce: Bool = false {
        didSet { defaults.set(hasDictatedOnce, forKey: PreferencesKeys.hasDictatedOnce) }
    }

    // MARK: - Studio writing surface
    /// Studio's document. Saved to disk shortly after each change and kept until the user clears it.
    @Published public var studioDraft: String = "" {
        didSet { if !isLoadingStudioDraft { scheduleStudioDraftSave() } }
    }
    /// The Studio editor's selection in UTF-16 offsets; `nil` when the editor has not reported one.
    @Published public var studioSelection: NSRange? = nil
    /// Where the current dictation's result goes. Studio dictations never paste and never show the pill.
    @Published public var activeDictationTarget: DictationTarget = .external {
        didSet { onFloatingPillVisibilityChanged?(shouldShowFloatingPill) }
    }
    internal var studioDraftSaveTask: Task<Void, Never>?
    @Published public internal(set) var studioDraftCopied = false
    internal var studioCopiedResetTask: Task<Void, Never>?
    internal var isLoadingStudioDraft = false
    /// The floating pill shows for dictations into other apps; Studio shows its own inline state.
    public var shouldShowFloatingPill: Bool {
        showFloatingPill && pillState != .resting && activeDictationTarget != .studio
    }

    // MARK: - Dictation reliability
    /// Recording continues this long after the stop press so trailing syllables are not clipped.
    public static let defaultStopTailPaddingSeconds: Double = 0.4
    /// Quitting waits up to this long for in-flight dictations to finish pasting.
    public static let quitDeferralTimeoutSeconds: Double = 10
    /// Tail padding for this instance: the default in the app, zero when system monitors are off (tests).
    public var stopTailPaddingSeconds: Double = 0
    /// True while a failed dictation is held in memory (never on disk) for a one-tap retry.
    @Published public internal(set) var canRetryLastDictation: Bool = false
    internal var lastFailedDictation: PendingDictation? {
        didSet { canRetryLastDictation = (lastFailedDictation != nil) }
    }
    internal var inFlightProcessingRunIds: Set<UUID> = []
    internal var isFinishingSession = false
    internal var midnightRefreshTask: Task<Void, Never>?
    /// True while any dictation is still being formatted or pasted.
    public var isProcessingDictation: Bool { !inFlightProcessingRunIds.isEmpty }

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
    private var cancellables: Set<AnyCancellable> = []

    public var effectiveModelId: String {
        GeminiModelInfo.transcriptionModelId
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
        self.stopTailPaddingSeconds = enableSystemMonitors ? Self.defaultStopTailPaddingSeconds : 0
        self.useKeychain = useKeychain
        self.geminiService = geminiService
        self.audioService = AudioCaptureService(checkPermissions: enableSystemMonitors)
        self.accessibilityBridge = AccessibilityBridge(observeSystemEvents: enableSystemMonitors)
        self.hotkeyService = GlobalHotkeyService(installMonitors: enableSystemMonitors)
        self.isAccessibilityTrusted = self.accessibilityBridge.isAccessibilityTrusted

        let trimmedEnv = useKeychain ? (ProcessInfo.processInfo.environment["GEMINI_API_KEY"]?.trimmingCharacters(in: .whitespacesAndNewlines) ?? "") : ""
        let loadedKeychain = useKeychain ? KeychainHelper.loadApiKey()?.trimmingCharacters(in: .whitespacesAndNewlines) : nil
        let keychainKey = (loadedKeychain?.isEmpty == false) ? loadedKeychain : nil
        let loadedLegacy = (defaults.string(forKey: "svara.apiKey") ?? defaults.string(forKey: "svaram.apiKey") ?? defaults.string(forKey: "geminiflow.apiKey"))?.trimmingCharacters(in: .whitespacesAndNewlines)
        let legacyKey = (loadedLegacy?.isEmpty == false) ? loadedLegacy : nil
        let initialKey = keychainKey ?? legacyKey ?? trimmedEnv
        self.apiKey = initialKey
        self.isApiKeySaved = !initialKey.isEmpty
        if useKeychain && keychainKey == nil && !initialKey.isEmpty {
            KeychainHelper.saveApiKey(initialKey)
        }

        PreferencesKeys.migrateLegacyKeysIfNeeded(in: defaults)
        SettingsStore.purgeDeprecatedKeys(in: defaults)

        self.selectedModelId = GeminiModelInfo.transcriptionModelId

        if let modeRaw = defaults.string(forKey: PreferencesKeys.selectedMode),
           let mode = OutputMode(rawValue: modeRaw) {
            self.selectedMode = mode
        } else {
            self.selectedMode = .smartContextual
        }

        if let presetRaw = defaults.string(forKey: PreferencesKeys.promptStructurePreset),
           let preset = PromptStructurePreset(rawValue: presetRaw) {
            self.promptStructurePreset = preset
        } else {
            self.promptStructurePreset = .standardSpec
        }

        if let hkRaw = defaults.string(forKey: PreferencesKeys.selectedHotkey),
           let hk = HotkeyOption(rawValue: hkRaw) {
            self.selectedHotkey = hk
        } else {
            self.selectedHotkey = .rightOption
        }

        if defaults.object(forKey: PreferencesKeys.autoPaste) == nil {
            self.autoPasteIntoActiveApp = true
        } else {
            self.autoPasteIntoActiveApp = defaults.bool(forKey: PreferencesKeys.autoPaste)
        }

        self.restoreClipboardAfterPaste = defaults.bool(forKey: PreferencesKeys.restoreClipboard)

        if defaults.object(forKey: PreferencesKeys.showFloatingPill) == nil {
            self.showFloatingPill = true
        } else {
            self.showFloatingPill = defaults.bool(forKey: PreferencesKeys.showFloatingPill)
        }

        if defaults.object(forKey: PreferencesKeys.showDailyStatistics) == nil {
            self.showDailyStatistics = true
        } else {
            self.showDailyStatistics = defaults.bool(forKey: PreferencesKeys.showDailyStatistics)
        }
        self.appearance = defaults.string(forKey: PreferencesKeys.appearance).flatMap(AppearancePreference.init(rawValue:)) ?? .system
        self.hasCompletedSetup = defaults.bool(forKey: PreferencesKeys.hasCompletedSetup)
        self.hasDictatedOnce = defaults.bool(forKey: PreferencesKeys.hasDictatedOnce)

        if let retRaw = defaults.string(forKey: PreferencesKeys.historyRetention),
           let ret = HistoryRetentionOption(rawValue: retRaw) {
            self.historyRetention = ret
        } else {
            self.historyRetention = .sevenDays
        }

        if let data = defaults.data(forKey: PreferencesKeys.customPrompts),
           let decoded = try? JSONDecoder().decode([String: String].self, from: data) {
            self.customPrompts = decoded
        }

        if let data = defaults.data(forKey: PreferencesKeys.selectedModePresets),
           let decoded = try? JSONDecoder().decode([String: String].self, from: data) {
            self.selectedModePresets = decoded
        }

        self.dictionaryTerms = DictionaryStore.loadTerms(from: defaults)

        if let curRaw = defaults.string(forKey: PreferencesKeys.selectedCurrency),
           let cur = UsageCurrency(rawValue: curRaw) {
            self.selectedCurrency = cur
        } else {
            self.selectedCurrency = UsageCurrency.defaultCurrency()
        }

        let cachedRate = defaults.double(forKey: PreferencesKeys.usdToInrRate)
        self.usdToInrRate = (cachedRate > 0 && cachedRate != 95.0) ? cachedRate : 86.50

        let lastFetch = defaults.double(forKey: PreferencesKeys.lastExchangeRateFetchTime)
        if lastFetch > 0 && self.usdToInrRate > 0 {
            let lastDate = Date(timeIntervalSince1970: lastFetch)
            let fmt = DateFormatter()
            fmt.dateFormat = "h:mm a"
            if Calendar.current.isDateInToday(lastDate) {
                self.exchangeRateFetchStatus = "Updated today at \(fmt.string(from: lastDate))"
            }
        }

        self.editingMode = self.selectedMode
        self.draftInstructionText = self.instruction(for: self.selectedMode)
        loadHistory()
        loadUsageHistory()
        loadStudioDraft()
        purgeExpiredHistory()
        bindHotkeyCallbacks()
        bindAudioCallbacks()
        bindAccessibilityObservation()
        if enableSystemMonitors {
            scheduleMidnightUsageRefresh()
            startRetentionSweepTimer()
            refreshExchangeRate(force: false)
        }
    }

    private func bindAccessibilityObservation() {
        accessibilityBridge.$isAccessibilityTrusted
            .receive(on: RunLoop.main)
            .sink { [weak self] trusted in
                self?.isAccessibilityTrusted = trusted
            }
            .store(in: &cancellables)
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

        // Esc cancels only while listening. A dictation that is already processing keeps going;
        // the pill's close button is the one way to cancel it.
        hotkeyService.isSessionActive = { [weak self] in
            guard let self = self else { return false }
            let isListeningPill = self.pillState == .listeningLocked || self.pillState == .listeningPTT
            return self.audioService.isRecording || self.micPermissionTask != nil || isListeningPill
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
        if enableSystemMonitors {
            audioService.onPlayStartSound = { SoundCuePlayer.shared.playStart() }
            audioService.onPlayCompletionSound = { SoundCuePlayer.shared.playCompletion() }
            audioService.onPlayAbortSound = { SoundCuePlayer.shared.playAbort() }
        }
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

    // MARK: - System Permissions & Diagnostics Facade (For Frontend Views)
    public func requestMicrophonePermission() async -> Bool {
        await audioService.requestMicrophonePermission()
    }

    public func promptForAccessibilityPermission() {
        accessibilityBridge.promptForAccessibilityPermission()
    }

    public func refreshAccessibilityTrustStatus() {
        accessibilityBridge.refreshTrustStatus()
    }

    public func resetAndReauthorizeAccessibility() {
        accessibilityBridge.resetAndReauthorizeAccessibility()
    }

    public func openAccessibilitySettings() {
        accessibilityBridge.openAccessibilitySettings()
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

    /// Starts a recording. With no explicit target, a dictation started while Studio is the frontmost
    /// tab of Svaram lands in the Studio draft; anything else is pasted into the active app.
    public func startVoiceSession(locked: Bool, target: DictationTarget? = nil) {
        guard !audioService.isRecording, micPermissionTask == nil else { return }
        statusResetTask?.cancel()
        statusResetTask = nil
        // A dictation still processing keeps running and pastes when done (P4: queue, never cancel).
        clearEnhanceTransformState(for: activeEnhanceTargetId)

        let resolvedTarget = target ?? ((accessibilityBridge.isOwnAppFrontmost && selectedTab == .studio) ? .studio : .external)
        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedKey.isEmpty else {
            contextCaptureTask?.cancel()
            contextCaptureTask = nil
            prewarmKeepaliveTask?.cancel()
            prewarmKeepaliveTask = nil
            currentVoiceSessionId = nil
            enhancingRecordId = nil
            lastFailedDictation = nil
            activeDictationTarget = resolvedTarget
            pillState = .error(GeminiServiceError.missingApiKey.localizedDescription)
            schedulePillReset(after: 4.0)
            return
        }

        let sessionId = UUID()
        currentVoiceSessionId = sessionId

        self.activeDictationTarget = resolvedTarget
        self.pillState = locked ? .listeningLocked : .listeningPTT
        contextCaptureTask?.cancel()
        if resolvedTarget == .studio {
            // Studio has no target app: Smart infers the format from what is said.
            self.activeContext = .studio
            contextCaptureTask = nil
        } else {
            self.activeContext = accessibilityBridge.captureContext()
            contextCaptureTask = Task { @MainActor [weak self] in
                guard let self = self else { return }
                let enriched = await self.accessibilityBridge.captureContextAsync(budgetMs: 180)
                guard !Task.isCancelled, self.currentVoiceSessionId == sessionId else { return }
                self.activeContext = enriched
            }
        }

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
        // Cancelling a live recording leaves earlier dictations processing; only the pill's close
        // button on a processing dictation cancels the work itself.
        if wasProcessing && !wasRecording && !wasAwaitingPermission {
            activeProcessingTask?.cancel()
            activeProcessingTask = nil
            activeProcessingRunId = nil
        }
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
        _ = reason
        statusResetTask?.cancel()
        statusResetTask = nil
        contextCaptureTask?.cancel()
        contextCaptureTask = nil
        prewarmKeepaliveTask?.cancel()
        prewarmKeepaliveTask = nil
        micPermissionTask?.cancel()
        micPermissionTask = nil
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
