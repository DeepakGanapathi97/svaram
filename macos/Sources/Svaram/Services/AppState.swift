import Foundation
import SwiftUI
import AppKit

@MainActor
public final class AppState: ObservableObject {
    public static let shared = AppState()

    private static let hasSeededStarterHistoryKey = "svara.hasSeededStarterHistory"
    private static let storageQueue = DispatchQueue(label: "com.deepakganapathi.svaram.storage", qos: .utility)

    private let defaults: UserDefaults
    private let customStorageDirectory: URL?
    private let useKeychain: Bool
    private let enableSystemMonitors: Bool
    private let geminiService: GeminiService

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
    @Published public var customModelId: String {
        didSet { defaults.set(customModelId, forKey: "svara.customModelId") }
    }
    @Published public var useCustomModelId: Bool {
        didSet {
            defaults.set(useCustomModelId, forKey: "svara.useCustomModelId")
            onModelChanged?(effectiveModelId)
        }
    }
    @Published public var selectedMode: OutputMode {
        didSet {
            defaults.set(selectedMode.rawValue, forKey: "svara.selectedMode")
            isSmartContextualPolishingEnabled = (selectedMode == .smartContextual)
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
    @Published public var isSmartContextualPolishingEnabled: Bool {
        didSet { defaults.set(isSmartContextualPolishingEnabled, forKey: "svara.isSmartContextualPolishingEnabled") }
    }
    public var shouldShowOutputStyleControls: Bool {
        return true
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

    // MARK: - Live Usage & Cost Metrics
    public var todayUsage: UsageSummary {
        let startOfToday = Calendar.current.startOfDay(for: Date())
        let todayEvents = usageHistory.filter { $0.timestamp >= startOfToday }
        return summarize(events: todayEvents)
    }

    public var rolling24HourUsage: UsageSummary {
        let cutoff = Date().addingTimeInterval(-86400)
        let recent = usageHistory.filter { $0.timestamp >= cutoff }
        return summarize(events: recent)
    }

    public var totalUsage: UsageSummary {
        return summarize(events: usageHistory)
    }

    private func summarize(events: [UsageEvent]) -> UsageSummary {
        var totalSecs: Double = 0
        var totalTokens: Int = 0
        var totalWords: Int = 0
        var totalCost: Double = 0
        var polished = 0
        var direct = 0

        for e in events {
            totalSecs += e.audioDurationSeconds
            let audioTokens = GeminiPricingEstimator.estimateAudioTokens(durationSeconds: e.audioDurationSeconds)
            totalTokens += (audioTokens + e.inputTokens + e.outputTokens)
            totalWords += e.wordCount
            totalCost += e.estimatedCostUSD
            if e.isPolished {
                polished += 1
            } else {
                direct += 1
            }
        }

        return UsageSummary(
            audioDurationSeconds: totalSecs,
            totalTokens: totalTokens,
            totalWords: totalWords,
            estimatedCostUSD: totalCost,
            sessionCount: events.count,
            polishedCount: polished,
            directCount: direct
        )
    }

    public func recordUsageEvent(
        audioDurationSeconds: Double,
        inputTokens: Int,
        outputTokens: Int,
        wordCount: Int = 0,
        isPolished: Bool,
        modelSTT: String = GeminiService.transcriptionModelId,
        modelRewriter: String? = nil,
        estimatedCostUSD: Double
    ) {
        let event = UsageEvent(
            audioDurationSeconds: audioDurationSeconds,
            inputTokens: inputTokens,
            outputTokens: outputTokens,
            wordCount: wordCount,
            isPolished: isPolished,
            modelSTT: modelSTT,
            modelRewriter: modelRewriter,
            estimatedCostUSD: estimatedCostUSD
        )
        usageHistory.append(event)
        if usageHistory.count > 1000 {
            usageHistory = Array(usageHistory.suffix(1000))
        }
        saveUsageHistory()
    }

    public func resetUsage() {
        usageHistory.removeAll()
        saveUsageHistory()
    }

    public var todayCostFormatted: String {
        todayUsage.formattedCost(currency: selectedCurrency, usdToInrRate: usdToInrRate)
    }

    public var rolling24HourCostFormatted: String {
        rolling24HourUsage.formattedCost(currency: selectedCurrency, usdToInrRate: usdToInrRate)
    }

    public var totalCostFormatted: String {
        totalUsage.formattedCost(currency: selectedCurrency, usdToInrRate: usdToInrRate)
    }

    public func refreshExchangeRate(force: Bool = false) {
        guard !isFetchingExchangeRate else { return }

        // Once-per-day cache guard: If rate was fetched in the last 24 hours (86,400s), reuse cached rate unless forced
        if !force {
            let lastFetch = defaults.double(forKey: "svara.lastExchangeRateFetchTime")
            let now = Date().timeIntervalSince1970
            if lastFetch > 0 && (now - lastFetch) < 86_400.0 && self.usdToInrRate > 0 {
                let lastDate = Date(timeIntervalSince1970: lastFetch)
                let fmt = DateFormatter()
                fmt.dateFormat = "h:mm a"
                if Calendar.current.isDateInToday(lastDate) {
                    self.exchangeRateFetchStatus = "Updated today at \(fmt.string(from: lastDate))"
                } else {
                    self.exchangeRateFetchStatus = "Cached rate"
                }
                return
            }
        }

        isFetchingExchangeRate = true
        exchangeRateFetchStatus = "Fetching live FX rates..."

        Task { [weak self] in
            var fetchedRate: Double? = nil
            var sourceName = "ExchangeRate-API"

            // 1. Primary endpoint: Open Exchange Rates / ExchangeRate-API
            if let url = URL(string: "https://open.er-api.com/v6/latest/USD") {
                do {
                    let (data, response) = try await URLSession.shared.data(from: url)
                    if let http = response as? HTTPURLResponse, http.statusCode == 200,
                       let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
                       let rates = json["rates"] as? [String: Any],
                       let inr = rates["INR"] as? Double, inr > 0 {
                        fetchedRate = inr
                        sourceName = "ExchangeRate-API"
                    }
                } catch {
                    // Fall through to secondary
                }
            }

            // 2. Secondary fallback: European Central Bank / Frankfurter
            if fetchedRate == nil, let url = URL(string: "https://api.frankfurter.dev/v1/latest?base=USD&symbols=INR") {
                do {
                    let (data, response) = try await URLSession.shared.data(from: url)
                    if let http = response as? HTTPURLResponse, http.statusCode == 200,
                       let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
                       let rates = json["rates"] as? [String: Any],
                       let inr = rates["INR"] as? Double, inr > 0 {
                        fetchedRate = inr
                        sourceName = "European Central Bank (ECB)"
                    }
                } catch {
                    // Fall through
                }
            }

            // Provide a minimum 350ms breather so the user visibly sees the refresh action
            try? await Task.sleep(nanoseconds: 350_000_000)

            Task { @MainActor [weak self] in
                guard let self = self else { return }
                self.isFetchingExchangeRate = false
                if let rate = fetchedRate {
                    let rounded = (rate * 100).rounded() / 100.0
                    self.usdToInrRate = rounded
                    self.lastExchangeRateUpdateTime = Date()
                    self.defaults.set(rounded, forKey: "svara.usdToInrRate")
                    self.defaults.set(Date().timeIntervalSince1970, forKey: "svara.lastExchangeRateFetchTime")
                    let fmt = DateFormatter()
                    fmt.dateFormat = "h:mm a"
                    let timeStr = fmt.string(from: Date())
                    self.exchangeRateFetchStatus = "Updated at \(timeStr) (\(sourceName))"
                } else {
                    self.exchangeRateFetchStatus = "Using cached rate (offline)"
                }
            }
        }
    }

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

    public func isTransformingRecord(_ id: UUID) -> Bool {
        transformingRecordIds.contains(id) || transformingRecordId == id
    }

    @Published public var apiKeyVerificationState: VerificationState = .idle
    @Published public var fetchedRemoteModels: [String] = []
    @Published public var isApiKeySaved: Bool = false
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
        useCustomModelId = false
    }

    private var statusResetTask: Task<Void, Never>?
    private var copiedResetTask: Task<Void, Never>?
    private var activeProcessingTask: Task<Void, Never>?
    private var activeProcessingRunId: UUID? = nil
    private var prewarmKeepaliveTask: Task<Void, Never>?
    private var retentionTimerTask: Task<Void, Never>?
    private var micPermissionTask: Task<Void, Never>?
    private var currentVoiceSessionId: UUID? = nil
    private var activeEnhanceTargetId: UUID? = nil
    private var activeTransformTasks: [UUID: Task<Void, Never>] = [:]
    private var activeTransformTokens: [UUID: UUID] = [:]

    public var effectiveModelId: String {
        return GeminiService.transcriptionModelId
    }

    public var filteredHistory: [DictationRecord] {
        let q = historySearchQuery.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        guard !q.isEmpty else { return history }
        return history.filter { rec in
            rec.displayedText.lowercased().contains(q)
                || rec.originalTranscript.lowercased().contains(q)
                || rec.targetAppName.lowercased().contains(q)
        }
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
        self.customModelId = ""
        self.useCustomModelId = false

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

        self.isSmartContextualPolishingEnabled = (initialMode == .smartContextual)

        self.restoreClipboardAfterPaste = defaults.bool(forKey: "svara.restoreClipboard")
        // Purge deprecated hidden/toggle keys so stale UserDefaults never disable Smart Contextual behavior
        defaults.removeObject(forKey: "svara.skipPolishing")
        defaults.removeObject(forKey: "svara.enableDynamicPersona")
        defaults.removeObject(forKey: "svara.includeCursorContext")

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

        if let terms = defaults.stringArray(forKey: "svara.dictionaryTerms"), !terms.isEmpty {
            let sanitized = terms.filter { term in
                let trimmed = term.trimmingCharacters(in: .whitespacesAndNewlines)
                if trimmed.isEmpty { return false }
                if Self.isBlacklistedTerm(trimmed) { return false }
                if trimmed.localizedCaseInsensitiveContains("gemini 3.8 flash") { return false }
                return true
            }
            var seen = Set<String>()
            var deduped: [String] = []
            for term in sanitized + Self.defaultDictionaryTerms {
                let trimmed = term.trimmingCharacters(in: .whitespacesAndNewlines)
                if !trimmed.isEmpty && seen.insert(trimmed).inserted {
                    deduped.append(trimmed)
                }
            }
            self.dictionaryTerms = deduped
            defaults.set(deduped, forKey: "svara.dictionaryTerms")
        } else {
            self.dictionaryTerms = Self.defaultDictionaryTerms
            defaults.set(Self.defaultDictionaryTerms, forKey: "svara.dictionaryTerms")
        }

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
        guard !trimmedKey.isEmpty else {
            enhancingRecordId = nil
            pillState = .error("Set Gemini API Key in Settings")
            selectedTab = .settings
            onOpenHubRequested?()
            schedulePillReset(after: 3.5)
            return
        }

        let sessionId = UUID()
        currentVoiceSessionId = sessionId

        // IMMEDIATELY show floating pill on screen for zero perceived latency
        self.pillState = locked ? .listeningLocked : .listeningPTT
        self.activeContext = accessibilityBridge.captureContext()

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

    private func clearEnhanceTransformState(for targetId: UUID?) {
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
        pillState = .resting
    }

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

        // If no speech was detected in session:
        // Abort immediately with audible Pop feedback and instantly dismiss the floating pill (no error banner).
        if !speechPresent {
            audioService.playAbortSound()
            clearEnhanceTransformState(for: activeEnhanceTargetId)
            activeContext = .empty
            enhancingRecordId = nil
            pillState = .resting
            return
        }

        // Valid speech confirmed: play completion feedback sound
        audioService.playCompletionSound()

        let targetEnhanceId = self.enhancingRecordId
        self.enhancingRecordId = nil
        if let targetId = targetEnhanceId {
            self.activeEnhanceTargetId = targetId
            self.transformingRecordIds.insert(targetId)
            self.transformingRecordId = targetId
        }

        let effectiveMode: OutputMode = selectedMode
        let currentMode = effectiveMode
        let currentModel = effectiveModelId
        let currentKey = apiKey
        let currentContext = activeContext
        let customInstruction = instruction(for: currentMode)
        let terms = dictionaryTerms
        let shouldSkip = (currentMode == .direct)

        let initialStatus: String
        if targetEnhanceId != nil {
            initialStatus = "Enhancing prompt..."
        } else if shouldSkip {
            initialStatus = "Transcribing speech"
        } else if currentMode == .smartContextual {
            let appName = currentContext.appName.isEmpty ? "Active App" : currentContext.appName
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

                // Encode 16 kHz mono WAV -> 24 kbps ADTS AAC off the MainActor (~9-10x smaller upload payload)
                let wavSnapshot = capture.wavData
                let wavDuration = AudioCaptureService.pcmDurationSeconds(in: wavSnapshot) ?? capture.duration
                let preparedAudio = await Task.detached(priority: .userInitiated) { () -> (data: Data, mimeType: String) in
                    if let aacData = AudioCaptureService.compressPCMToAACADTS(wavData: wavSnapshot) {
                        return (aacData, "audio/aac")
                    }
                    return (wavSnapshot, "audio/wav")
                }.value
                guard !Task.isCancelled else { return }

                // MARK: - Branch A: Append / Enhance Context for Existing Prompt Card
                if let targetId = targetEnhanceId {
                    guard let recordIndex = self.history.firstIndex(where: { $0.id == targetId }) else {
                        self.activeContext = .empty
                        self.pillState = .resting
                        return
                    }
                    self.pillState = .processing("Enhancing prompt...")

                    // 1. Transcribe the new spoken context verbatim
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
                    let targetAppName = targetRecord.targetAppName
                    let recordContext = targetAppName.isEmpty ? currentContext : ActiveAppContext(
                        appName: targetAppName,
                        bundleId: "",
                        category: ActiveAppContext.categorize(bundleId: "", appName: targetAppName)
                    )

                    let updatedOutput: String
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

                // Track live usage & estimated billing using single-model Gemini 3.5 Flash-Lite rates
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

                if isTargetSvaram {
                    // Safety Guard: When dictating with Svaram Hub open, never paste into Svaram's own search bar!
                    // Copy to clipboard safely.
                    NSPasteboard.general.clearContents()
                    NSPasteboard.general.setString(output, forType: .string)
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
                    NSPasteboard.general.clearContents()
                    NSPasteboard.general.setString(output, forType: .string)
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

    private func schedulePillReset(after seconds: Double) {
        statusResetTask?.cancel()
        statusResetTask = Task {
            try? await Task.sleep(nanoseconds: UInt64(seconds * 1_000_000_000))
            if !Task.isCancelled && !self.audioService.isRecording && self.activeProcessingTask == nil {
                self.pillState = .resting
                self.activeContext = .empty
            }
        }
    }

    // MARK: - Per-Card Style Transformations & Original Toggle
    public func toggleShowOriginal(for recordId: UUID) {
        guard let idx = history.firstIndex(where: { $0.id == recordId }) else { return }
        history[idx].isShowingOriginal.toggle()
        saveHistory()
    }

    private func cancelTransformTask(for recordId: UUID) {
        activeTransformTasks[recordId]?.cancel()
        activeTransformTasks[recordId] = nil
        activeTransformTokens[recordId] = nil
        transformingRecordIds.remove(recordId)
        if transformingRecordId == recordId {
            transformingRecordId = transformingRecordIds.first
        }
    }

    public func selectOrGenerateVariant(for recordId: UUID, mode: OutputMode) {
        guard let idx = history.firstIndex(where: { $0.id == recordId }) else { return }

        // Direct mode immediately switches to original transcript without making an API call
        if mode == .direct {
            cancelTransformTask(for: recordId)
            history[idx].isShowingOriginal = false
            history[idx].activeMode = mode
            history[idx].variants[mode.rawValue] = history[idx].originalTranscript
            saveHistory()
            copyText(history[idx].originalTranscript, recordId: recordId)
            return
        }

        // If we already cached this variant on the card, switch to it immediately!
        if let existing = history[idx].variants[mode.rawValue], !existing.isEmpty {
            cancelTransformTask(for: recordId)
            history[idx].isShowingOriginal = false
            history[idx].activeMode = mode
            copyText(existing, recordId: recordId)
            saveHistory()
            return
        }

        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedKey.isEmpty else {
            pillState = .error("Set Gemini API Key in Settings")
            selectedTab = .settings
            schedulePillReset(after: 3.5)
            return
        }

        cancelTransformTask(for: recordId)
        let runToken = UUID()
        activeTransformTokens[recordId] = runToken

        let source = history[idx].originalTranscript
        let targetAppName = history[idx].targetAppName
        let recordContext = targetAppName.isEmpty ? ActiveAppContext.empty : ActiveAppContext(
            appName: targetAppName,
            bundleId: "",
            category: ActiveAppContext.categorize(bundleId: "", appName: targetAppName)
        )
        let customInstruction = instruction(for: mode)
        let terms = dictionaryTerms
        transformingRecordIds.insert(recordId)
        transformingRecordId = recordId

        let task = Task { @MainActor [weak self] in
            guard let self = self else { return }
            defer {
                if self.activeTransformTokens[recordId] == runToken {
                    self.activeTransformTasks[recordId] = nil
                    self.activeTransformTokens[recordId] = nil
                    self.transformingRecordIds.remove(recordId)
                    if self.transformingRecordId == recordId {
                        self.transformingRecordId = self.transformingRecordIds.first
                    }
                }
            }
            do {
                let rawTransformed: String
                if mode == .smartContextual {
                    let smartResult = try await self.geminiService.smartTransformText(
                        sourceText: source,
                        apiKey: trimmedKey,
                        modelId: GeminiService.rewritingModelId,
                        appContext: recordContext,
                        dictionaryTerms: terms
                    )
                    rawTransformed = smartResult.transformedText
                } else {
                    rawTransformed = try await self.geminiService.transformText(
                        sourceText: source,
                        apiKey: trimmedKey,
                        modelId: GeminiService.rewritingModelId,
                        targetMode: mode,
                        customSystemInstruction: customInstruction,
                        appContext: recordContext,
                        dictionaryTerms: terms
                    )
                }
                guard !Task.isCancelled, self.activeTransformTokens[recordId] == runToken else { return }
                let allowStars = SmartPromptBuilder.shouldAllowMarkdownStars(
                    appContext: recordContext,
                    customInstruction: customInstruction,
                    spokenOrSourceText: source,
                    isCustomInstructionExplicit: !ModeStylePreset.isBuiltInSystemInstruction(customInstruction, for: mode)
                )
                let transformed = SmartPromptBuilder.stripJSONArtifactsIfNeeded(
                    SmartPromptBuilder.sanitizeOutput(rawTransformed, allowMarkdownStars: allowStars),
                    allowMarkdownStars: allowStars
                ).trimmingCharacters(in: .whitespacesAndNewlines)
                if let currentIdx = self.history.firstIndex(where: { $0.id == recordId }), !transformed.isEmpty {
                    self.history[currentIdx].variants[mode.rawValue] = transformed
                    self.history[currentIdx].activeMode = mode
                    self.history[currentIdx].isShowingOriginal = false
                    self.saveHistory()
                    self.copyText(transformed, recordId: recordId)

                    // Track live usage for card style transformation
                    let inToks = GeminiPricingEstimator.estimateTextTokens(text: source) + 120
                    let outToks = GeminiPricingEstimator.estimateTextTokens(text: transformed) + 64
                    let estCost = GeminiPricingEstimator.calculateCost(
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        isPolished: true
                    )
                    self.recordUsageEvent(
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        wordCount: GeminiPricingEstimator.countWords(in: transformed),
                        isPolished: true,
                        modelSTT: GeminiService.transcriptionModelId,
                        modelRewriter: GeminiService.rewritingModelId,
                        estimatedCostUSD: estCost
                    )
                }
            } catch is CancellationError {
                // Superseded by a newer variant selection on the same card
            } catch {
                guard !Task.isCancelled, self.activeTransformTokens[recordId] == runToken else { return }
                self.pillState = .error(error.localizedDescription)
                self.schedulePillReset(after: 3.5)
            }
        }
        activeTransformTasks[recordId] = task
    }

    public func copyRecord(_ record: DictationRecord) {
        copyText(record.displayedText, recordId: record.id)
    }

    private func copyText(_ text: String, recordId: UUID) {
        NSPasteboard.general.clearContents()
        NSPasteboard.general.setString(text, forType: .string)
        copiedRecordId = recordId
        copiedResetTask?.cancel()
        copiedResetTask = Task {
            try? await Task.sleep(nanoseconds: 1_500_000_000)
            if !Task.isCancelled && self.copiedRecordId == recordId {
                self.copiedRecordId = nil
            }
        }
    }

    public func deleteHistoryRecord(_ recordId: UUID) {
        cancelTransformTask(for: recordId)
        history.removeAll { $0.id == recordId }
        defaults.set(true, forKey: Self.hasSeededStarterHistoryKey)
        saveHistory()
    }

    // MARK: - Quick Text Transform in Record Tab
    public func createCardFromQuickText() {
        guard !isQuickTransforming else { return }
        let raw = quickComposeText.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !raw.isEmpty else { return }
        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedKey.isEmpty else {
            pillState = .error("Set Gemini API Key in Settings")
            selectedTab = .settings
            schedulePillReset(after: 3.5)
            return
        }

        isQuickTransforming = true
        let effectiveMode: OutputMode = selectedMode
        let mode = effectiveMode
        let customInst = instruction(for: mode)
        let terms = dictionaryTerms
        let baseContext = (activeContext.appName == "Svaram" || activeContext.appName.isEmpty) ? .empty : activeContext
        let currentContext = baseContext
        let startClock = Date()

        Task { @MainActor [weak self] in
            guard let self = self else { return }
            defer { self.isQuickTransforming = false }
            do {
                let rawOut: String
                var smartUsage: GeminiUsageMetadata? = nil
                if mode == .direct {
                    rawOut = raw
                } else if mode == .smartContextual {
                    let smartResult = try await self.geminiService.smartTransformText(
                        sourceText: raw,
                        apiKey: trimmedKey,
                        modelId: GeminiService.rewritingModelId,
                        appContext: currentContext,
                        dictionaryTerms: terms
                    )
                    rawOut = smartResult.transformedText
                    smartUsage = smartResult.usage
                } else {
                    rawOut = try await self.geminiService.transformText(
                        sourceText: raw,
                        apiKey: trimmedKey,
                        modelId: GeminiService.rewritingModelId,
                        targetMode: mode,
                        customSystemInstruction: customInst,
                        appContext: currentContext,
                        dictionaryTerms: terms
                    )
                }
                let allowStars = mode == .direct || SmartPromptBuilder.shouldAllowMarkdownStars(
                    appContext: currentContext,
                    customInstruction: customInst,
                    spokenOrSourceText: raw,
                    isCustomInstructionExplicit: !ModeStylePreset.isBuiltInSystemInstruction(customInst, for: mode)
                )
                let cleanedOut = SmartPromptBuilder.stripJSONArtifactsIfNeeded(
                    mode == .direct ? rawOut : SmartPromptBuilder.sanitizeOutput(rawOut, allowMarkdownStars: allowStars),
                    allowMarkdownStars: allowStars
                ).trimmingCharacters(in: .whitespacesAndNewlines)
                let finalOut = cleanedOut.isEmpty ? raw : cleanedOut

                let latencyMs = Int(Date().timeIntervalSince(startClock) * 1000)
                let isPol = (mode != .direct)
                let inToks: Int
                let outToks: Int
                let estCost: Double
                if isPol {
                    inToks = (smartUsage?.promptTokenCount ?? 0) > 0
                        ? (smartUsage?.promptTokenCount ?? 0)
                        : (GeminiPricingEstimator.estimateTextTokens(text: raw) + 120)
                    outToks = (smartUsage?.candidatesTokenCount ?? 0) > 0
                        ? (smartUsage?.candidatesTokenCount ?? 1)
                        : (GeminiPricingEstimator.estimateTextTokens(text: finalOut) + 64)
                    estCost = GeminiPricingEstimator.calculateCost(
                        actualPromptTokens: inToks,
                        actualCandidateTokens: outToks,
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        isPolished: true
                    )
                } else {
                    inToks = 0
                    outToks = 0
                    estCost = 0
                }

                let rec = DictationRecord(
                    durationSeconds: Double(max(3, raw.split(separator: " ").count / 3)),
                    activeMode: mode,
                    modelId: GeminiService.transcriptionModelId,
                    targetAppName: "Svaram Studio",
                    originalTranscript: raw,
                    structuredOutput: finalOut,
                    latencyMs: latencyMs,
                    promptTokens: isPol ? inToks : nil,
                    candidateTokens: isPol ? outToks : nil,
                    estimatedCostUSD: isPol ? estCost : nil
                )
                self.prependHistory(rec)
                self.quickComposeText = ""
                self.copyText(finalOut, recordId: rec.id)

                if isPol {
                    self.recordUsageEvent(
                        audioDurationSeconds: 0,
                        inputTokens: inToks,
                        outputTokens: outToks,
                        wordCount: GeminiPricingEstimator.countWords(in: finalOut),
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
        }
    }

    // MARK: - API Key Verification
    public func verifyAndSaveApiKey() {
        let trimmed = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        apiKey = trimmed
        guard !trimmed.isEmpty else {
            apiKeyVerificationState = .invalid("API key cannot be empty")
            return
        }

        if useKeychain {
            KeychainHelper.saveApiKey(trimmed)
        }
        isApiKeySaved = true
        apiKeyVerificationState = .verifying
        Task { @MainActor [weak self] in
            guard let self = self else { return }
            do {
                let models = try await self.geminiService.verifyApiKey(trimmed)
                guard self.apiKey.trimmingCharacters(in: .whitespacesAndNewlines) == trimmed else { return }
                self.fetchedRemoteModels = models.sorted()
                self.apiKeyVerificationState = .valid(models.count)
                self.isApiKeySaved = true
            } catch {
                guard self.apiKey.trimmingCharacters(in: .whitespacesAndNewlines) == trimmed else { return }
                self.isApiKeySaved = false
                self.apiKeyVerificationState = .invalid(error.localizedDescription)
            }
        }
    }

    public func replaceApiKey() {
        apiKey = ""
        if useKeychain {
            KeychainHelper.deleteApiKey()
        }
        isApiKeySaved = false
        apiKeyVerificationState = .idle
    }

    // MARK: - Custom Instructions & Contextual Style Presets
    public func selectedPresetId(for mode: OutputMode) -> String {
        if let explicit = selectedModePresets[mode.rawValue] {
            return explicit
        }
        if mode == .structuredPrompt {
            return promptStructurePreset.rawValue
        }
        return ModeStylePreset.presets(for: mode).first?.id ?? "default"
    }

    public func activePreset(for mode: OutputMode) -> ModeStylePreset? {
        let presetId = selectedPresetId(for: mode)
        let presets = ModeStylePreset.presets(for: mode)
        return presets.first(where: { $0.id == presetId }) ?? presets.first
    }

    public func setPreset(_ presetId: String, for mode: OutputMode) {
        selectedModePresets[mode.rawValue] = presetId
        if mode == .structuredPrompt, let p = PromptStructurePreset(rawValue: presetId) {
            self.promptStructurePreset = p
        }
        self.editingMode = mode
        self.draftInstructionText = instruction(for: mode)
    }

    public func instruction(for mode: OutputMode) -> String {
        let activePresetId = selectedPresetId(for: mode)

        if activePresetId == "custom_template" {
            if let custom = customPrompts[mode.rawValue],
               !custom.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
                return custom
            }
        }

        let presets = ModeStylePreset.presets(for: mode)
        if let found = presets.first(where: { $0.id == activePresetId }) {
            return found.systemInstruction
        }

        if let custom = customPrompts[mode.rawValue], !custom.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            return custom
        }

        return mode.defaultSystemInstruction
    }

    public func setInstruction(_ text: String, for mode: OutputMode) {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return }
        customPrompts[mode.rawValue] = trimmed

        let presets = ModeStylePreset.presets(for: mode)
        let activePresetId = selectedPresetId(for: mode)
        let matchesActive = presets.first(where: { $0.id == activePresetId })?.systemInstruction == trimmed

        if !matchesActive {
            setPreset("custom_template", for: mode)
        }
    }

    public func resetInstruction(for mode: OutputMode) {
        customPrompts.removeValue(forKey: mode.rawValue)
        let defaultPresetId = ModeStylePreset.presets(for: mode).first?.id ?? "default"
        setPreset(defaultPresetId, for: mode)
        draftInstructionText = instruction(for: mode)
    }

    // MARK: - History Persistence
    private var storageDirectoryURL: URL {
        if let customDir = customStorageDirectory {
            try? FileManager.default.createDirectory(at: customDir, withIntermediateDirectories: true)
            return customDir
        }
        let appSupport = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first!
        let dir = appSupport.appendingPathComponent("Svaram", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir
    }

    private var historyFileURL: URL {
        let dir = storageDirectoryURL
        let newURL = dir.appendingPathComponent("history.json")

        if customStorageDirectory == nil {
            // Migration from legacy Svara directory if present
            let appSupport = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first!
            let legacyDir = appSupport.appendingPathComponent("Svara", isDirectory: true)
            let legacyURL = legacyDir.appendingPathComponent("history.json")
            if !FileManager.default.fileExists(atPath: newURL.path), FileManager.default.fileExists(atPath: legacyURL.path) {
                try? FileManager.default.copyItem(at: legacyURL, to: newURL)
            }
        }
        return newURL
    }

    // MARK: - Canonical Svaram Ecosystem Dictionary Terms (Shared Across All Users)
    public static let defaultDictionaryTerms: [String] = [
        "Svaram",
        "Gemini 3.5 Flash-Lite",
        "Smart Contextual",
        "Quick Dictation",
        "macOS"
    ]

    // MARK: - Sanitization Blacklist (Prevent Competitor Terms & Legacy Test Scraps)
    private static let blacklistedTokens: [String] = {
        let encoded = ["d2lzcHI=", "d2hpc3BlciBmbG93", "d2hpc3BlcmZsb3c=", "Zmxvdy12MQ=="]
        return encoded.compactMap {
            guard let data = Data(base64Encoded: $0) else { return nil }
            return String(data: data, encoding: .utf8)?.lowercased()
        }
    }()

    public static func isBlacklistedTerm(_ text: String) -> Bool {
        let lower = text.lowercased()
        return blacklistedTokens.contains { lower.contains($0) }
    }

    @discardableResult
    public func addDictionaryTerm(_ raw: String) -> Bool {
        let trimmed = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !Self.isBlacklistedTerm(trimmed),
              !trimmed.localizedCaseInsensitiveContains("gemini 3.8 flash"),
              !trimmed.isEmpty,
              !dictionaryTerms.contains(trimmed) else {
            return false
        }
        dictionaryTerms.append(trimmed)
        return true
    }

    public func removeDictionaryTerm(_ term: String) {
        dictionaryTerms.removeAll { $0 == term }
    }

    // MARK: - Pre-determined Starter History Showcase Items (Concise 5 Items)
    public static var defaultStarterHistory: [DictationRecord] {
        let now = Date()

        // 1. Structured Prompt (AI Coding Tool / IDE)
        var item1 = DictationRecord(
            timestamp: now.addingTimeInterval(-180),
            durationSeconds: 18.5,
            activeMode: .structuredPrompt,
            modelId: GeminiService.transcriptionModelId,
            targetAppName: "Antigravity",
            originalTranscript: "in svaram ensure that the hands free shortcut quick dictation feature works seamlessly across macos and uses the single model gemini 3.5 flash lite pipeline",
            structuredOutput: """
            Role: Work as a Senior macOS Swift Engineer specializing in Accessibility and low-latency audio pipelines.

            Objective: Ensure Svaram's hands-free shortcut and Quick Dictation pipeline operate reliably across macOS on the single-model Gemini 3.5 Flash-Lite architecture.

            Requirements & Constraints:
            - Verify single-tap shortcut activation, cursor context capture, and direct ⌘V paste behavior without skipping rewrite modes.
            - Maintain low-latency speech formatting (`thinkingLevel: minimal`) and phonetic dictionary accuracy.

            Verification: Run `swift run SvaramUnitTests` and validate live end-to-end dictation in an external IDE window.
            """,
            latencyMs: 720
        )
        item1.variants[OutputMode.polish.rawValue] = "In Svaram, ensure that the hands-free shortcut Quick Dictation feature works seamlessly across macOS and uses the single-model Gemini 3.5 Flash-Lite pipeline."
        item1.variants[OutputMode.keyPoints.rawValue] = """
        • Verify Svaram hands-free Quick Dictation shortcut on macOS.
        • Enforce single-model Gemini 3.5 Flash-Lite processing pipeline.
        • Guarantee low-latency direct auto-paste at the cursor.
        """

        // 2. Chat Message (Messaging / Team Communication)
        var item2 = DictationRecord(
            timestamp: now.addingTimeInterval(-900),
            durationSeconds: 9.2,
            activeMode: .smartContextual,
            modelId: GeminiService.transcriptionModelId,
            targetAppName: "Slack",
            originalTranscript: "hey team i just tested svaram on macos with quick dictation and the gemini 3.5 flash lite response is super fast",
            structuredOutput: "Hey team, I just tested Svaram on macOS with Quick Dictation. The Gemini 3.5 Flash-Lite response is super fast!",
            latencyMs: 510
        )
        item2.variants[OutputMode.polish.rawValue] = "Hey team, I just tested Svaram on macOS with Quick Dictation, and the Gemini 3.5 Flash-Lite response is super fast."

        // 3. Executive Email (Formal Communication)
        var item3 = DictationRecord(
            timestamp: now.addingTimeInterval(-3600),
            durationSeconds: 22.0,
            activeMode: .formal,
            modelId: GeminiService.transcriptionModelId,
            targetAppName: "Mail",
            originalTranscript: "hi team please find the update on svaram we have enabled smart contextual dictation on macos using gemini 3.5 flash lite everything is running smoothly and ready for deployment best regards",
            structuredOutput: """
            Hi Team,

            Please find below the latest update regarding Svaram. We have successfully enabled Smart Contextual dictation across macOS using the Gemini 3.5 Flash-Lite pipeline.

            Everything is operating smoothly and is fully prepared for deployment.

            Best regards,
            """,
            latencyMs: 640
        )
        item3.variants[OutputMode.keyPoints.rawValue] = """
        • Svaram update: Smart Contextual dictation successfully enabled on macOS.
        • Powered by the Gemini 3.5 Flash-Lite pipeline with high accuracy.
        • System is validated and ready for production deployment.
        """

        // 4. Direct Transcript (Developer Terminal / Commands)
        let item4 = DictationRecord(
            timestamp: now.addingTimeInterval(-7200),
            durationSeconds: 6.5,
            activeMode: .direct,
            modelId: GeminiService.transcriptionModelId,
            targetAppName: "Cursor",
            originalTranscript: "swift test --filter SvaramUnitTests && ./build_app.sh",
            structuredOutput: "swift test --filter SvaramUnitTests && ./build_app.sh",
            latencyMs: 380
        )

        // 5. Polished Thought / Notes (Notes & Writing)
        var item5 = DictationRecord(
            timestamp: now.addingTimeInterval(-14400),
            durationSeconds: 14.0,
            activeMode: .polish,
            modelId: GeminiService.transcriptionModelId,
            targetAppName: "Notes",
            originalTranscript: "svaram transforms everyday speech into structured prompts using gemini 3.5 flash lite with zero local battery drain on macos",
            structuredOutput: "Svaram transforms everyday speech into structured prompts using Gemini 3.5 Flash-Lite, with zero local battery drain on macOS.",
            latencyMs: 590
        )
        item5.variants[OutputMode.structuredPrompt.rawValue] = """
        Objective: Explain how Svaram converts everyday speech into intent-adapted prompts on Gemini 3.5 Flash-Lite with zero local battery drain.

        Requirements & Constraints:
        - High-speed single-pass multimodal speech transcription and selective context formatting.
        - Ground prompts safely in active window and cursor context with zero local battery drain.
        """

        return [item1, item2, item3, item4, item5]
    }

    private func loadHistory() {
        let fm = FileManager.default
        let url = historyFileURL
        if fm.fileExists(atPath: url.path),
           let data = try? Data(contentsOf: url),
           let decoded = try? JSONDecoder().decode([DictationRecord].self, from: data) {
            defaults.set(true, forKey: Self.hasSeededStarterHistoryKey)
            if decoded.isEmpty {
                self.history = []
                return
            }
            // Filter out any corrupt raw-JSON blobs from legacy runs or external scraps
            let valid = decoded.filter { rec in
                let txt = rec.variants[rec.activeMode.rawValue] ?? rec.originalTranscript
                let isRawJSON = txt.contains("\"original_transcript\":") || txt.contains("\"formatted_text\":")
                let hasCompetitorScrap = Self.isBlacklistedTerm(txt) || Self.isBlacklistedTerm(rec.originalTranscript)
                return !isRawJSON && !hasCompetitorScrap && !txt.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
            }
            self.history = valid
            if valid.count != decoded.count {
                saveHistory()
            }
            return
        }

        if defaults.bool(forKey: Self.hasSeededStarterHistoryKey) {
            self.history = []
            saveHistory()
            return
        }

        defaults.set(true, forKey: Self.hasSeededStarterHistoryKey)
        self.history = Self.defaultStarterHistory
        saveHistory()
    }

    public func prependHistory(_ record: DictationRecord) {
        let now = Date()
        let cutoff = historyRetention.maxAgeSeconds
        history.insert(record, at: 0)
        history.removeAll { rec in
            now.timeIntervalSince(rec.timestamp) > cutoff
        }
        if history.count > 200 {
            history = Array(history.prefix(200))
        }
        saveHistory()
    }

    public func purgeExpiredHistory() {
        let now = Date()
        let cutoff = historyRetention.maxAgeSeconds
        let beforeCount = history.count
        history.removeAll { rec in
            now.timeIntervalSince(rec.timestamp) > cutoff
        }
        if history.count != beforeCount {
            saveHistory()
        }
    }

    private func startRetentionSweepTimer() {
        retentionTimerTask?.cancel()
        retentionTimerTask = Task { [weak self] in
            while !Task.isCancelled {
                try? await Task.sleep(nanoseconds: 60 * 1_000_000_000) // Sweep every 60 seconds
                guard !Task.isCancelled, let self = self else { break }
                self.purgeExpiredHistory()
            }
        }
    }

    private func saveHistory() {
        let snapshot = history
        let url = historyFileURL
        Self.storageQueue.async {
            if let data = try? JSONEncoder().encode(snapshot) {
                try? data.write(to: url, options: .atomic)
            }
        }
    }

    public func clearHistory() {
        for task in activeTransformTasks.values {
            task.cancel()
        }
        activeTransformTasks.removeAll()
        activeTransformTokens.removeAll()
        transformingRecordIds.removeAll()
        transformingRecordId = nil
        history.removeAll()
        defaults.set(true, forKey: Self.hasSeededStarterHistoryKey)
        saveHistory()
    }

    // MARK: - Usage History Persistence
    private var usageFileURL: URL {
        storageDirectoryURL.appendingPathComponent("usage.json")
    }

    private func loadUsageHistory() {
        if let data = try? Data(contentsOf: usageFileURL),
           let decoded = try? JSONDecoder().decode([UsageEvent].self, from: data) {
            // Recalibrate any legacy events that had 0 output tokens or were calculated with old rates
            var migrated = false
            let recalibrated: [UsageEvent] = decoded.map { event in
                let needsFix = (event.outputTokens == 0 && (event.wordCount > 0 || event.audioDurationSeconds > 0)) ||
                               (event.audioDurationSeconds >= 30 && event.estimatedCostUSD < 0.0005)
                guard needsFix else { return event }
                migrated = true
                let effectiveWords = max(1, event.wordCount > 0 ? event.wordCount : Int(round(event.audioDurationSeconds * 2.3)))
                let fixedOutTokens = event.outputTokens > 0 ? event.outputTokens : max(1, Int(round(Double(effectiveWords) * 1.3)))
                let fixedInTokens = event.inputTokens > 0 ? event.inputTokens : 120
                let newCost = GeminiPricingEstimator.calculateCost(
                    audioDurationSeconds: event.audioDurationSeconds,
                    inputTokens: fixedInTokens,
                    outputTokens: fixedOutTokens,
                    isPolished: event.isPolished
                )
                return UsageEvent(
                    id: event.id,
                    timestamp: event.timestamp,
                    audioDurationSeconds: event.audioDurationSeconds,
                    inputTokens: fixedInTokens,
                    outputTokens: fixedOutTokens,
                    wordCount: effectiveWords,
                    isPolished: event.isPolished,
                    modelSTT: GeminiService.transcriptionModelId,
                    modelRewriter: event.isPolished ? GeminiService.rewritingModelId : nil,
                    estimatedCostUSD: newCost
                )
            }
            self.usageHistory = recalibrated
            if migrated {
                saveUsageHistory()
            }
            return
        }

        // Initialize with realistic initial usage matching starter history
        let sampleEvent1 = UsageEvent(
            timestamp: Date().addingTimeInterval(-120),
            audioDurationSeconds: 82,
            inputTokens: 160,
            outputTokens: 110,
            wordCount: 205,
            isPolished: true,
            modelSTT: GeminiService.transcriptionModelId,
            modelRewriter: GeminiService.rewritingModelId,
            estimatedCostUSD: GeminiPricingEstimator.calculateCost(audioDurationSeconds: 82, inputTokens: 160, outputTokens: 110, isPolished: true)
        )
        let sampleEvent2 = UsageEvent(
            timestamp: Date().addingTimeInterval(-600),
            audioDurationSeconds: 126,
            inputTokens: 140,
            outputTokens: 90,
            wordCount: 315,
            isPolished: true,
            modelSTT: GeminiService.transcriptionModelId,
            modelRewriter: GeminiService.rewritingModelId,
            estimatedCostUSD: GeminiPricingEstimator.calculateCost(audioDurationSeconds: 126, inputTokens: 140, outputTokens: 90, isPolished: true)
        )
        self.usageHistory = [sampleEvent1, sampleEvent2]
        saveUsageHistory()
    }

    private func saveUsageHistory() {
        let snapshot = usageHistory
        let url = usageFileURL
        Self.storageQueue.async {
            if let data = try? JSONEncoder().encode(snapshot) {
                try? data.write(to: url, options: .atomic)
            }
        }
    }

    public func flushStorageForTesting() {
        Self.storageQueue.sync {}
    }
}
