import Foundation
import SwiftUI
import AppKit

@MainActor
public final class AppState: ObservableObject {
    public static let shared = AppState()

    // MARK: - User Settings (No Login Required — Local Only)
    @Published public var apiKey: String {
        didSet {
            KeychainHelper.saveApiKey(apiKey)
            UserDefaults.standard.removeObject(forKey: "svara.apiKey")
            UserDefaults.standard.removeObject(forKey: "geminiflow.apiKey")
        }
    }
    @Published public var selectedModelId: String {
        didSet {
            UserDefaults.standard.set(selectedModelId, forKey: "svara.selectedModelId")
            onModelChanged?(selectedModelId)
        }
    }
    @Published public var customModelId: String {
        didSet { UserDefaults.standard.set(customModelId, forKey: "svara.customModelId") }
    }
    @Published public var useCustomModelId: Bool {
        didSet {
            UserDefaults.standard.set(useCustomModelId, forKey: "svara.useCustomModelId")
            onModelChanged?(effectiveModelId)
        }
    }
    @Published public var selectedMode: OutputMode {
        didSet {
            UserDefaults.standard.set(selectedMode.rawValue, forKey: "svara.selectedMode")
            isSmartContextualPolishingEnabled = (selectedMode == .smartContextual)
            onModeChanged?(selectedMode)
        }
    }
    @Published public var promptStructurePreset: PromptStructurePreset {
        didSet {
            UserDefaults.standard.set(promptStructurePreset.rawValue, forKey: "svara.promptStructurePreset")
            if promptStructurePreset != .customTemplate {
                draftInstructionText = instruction(for: editingMode)
            }
        }
    }
    @Published public var selectedHotkey: HotkeyOption {
        didSet {
            UserDefaults.standard.set(selectedHotkey.rawValue, forKey: "svara.selectedHotkey")
            hotkeyService.selectedHotkey = selectedHotkey
        }
    }
    @Published public var autoPasteIntoActiveApp: Bool {
        didSet { UserDefaults.standard.set(autoPasteIntoActiveApp, forKey: "svara.autoPaste") }
    }
    @Published public var isSmartContextualPolishingEnabled: Bool {
        didSet { UserDefaults.standard.set(isSmartContextualPolishingEnabled, forKey: "svara.isSmartContextualPolishingEnabled") }
    }
    public var shouldShowOutputStyleControls: Bool {
        return true
    }
    @Published public var skipPolishing: Bool {
        didSet { UserDefaults.standard.set(skipPolishing, forKey: "svara.skipPolishing") }
    }
    @Published public var restoreClipboardAfterPaste: Bool {
        didSet { UserDefaults.standard.set(restoreClipboardAfterPaste, forKey: "svara.restoreClipboard") }
    }
    @Published public var showFloatingPill: Bool {
        didSet {
            UserDefaults.standard.set(showFloatingPill, forKey: "svara.showFloatingPill")
            onFloatingPillVisibilityChanged?(showFloatingPill && pillState != .resting)
        }
    }
    @Published public var showDailyStatistics: Bool {
        didSet {
            UserDefaults.standard.set(showDailyStatistics, forKey: "svara.showDailyStatistics")
        }
    }
    @Published public var historyRetention: HistoryRetentionOption {
        didSet {
            UserDefaults.standard.set(historyRetention.rawValue, forKey: "svara.historyRetention")
            purgeExpiredHistory()
        }
    }
    @Published public var selectedCurrency: UsageCurrency {
        didSet {
            UserDefaults.standard.set(selectedCurrency.rawValue, forKey: "svara.selectedCurrency")
        }
    }
    @Published public var usdToInrRate: Double {
        didSet {
            UserDefaults.standard.set(usdToInrRate, forKey: "svara.usdToInrRate")
        }
    }
    @Published public var isFetchingExchangeRate: Bool = false
    @Published public var lastExchangeRateUpdateTime: Date? = nil
    @Published public var exchangeRateFetchStatus: String? = nil

    @Published public var customPrompts: [String: String] = [:] {
        didSet {
            if let data = try? JSONEncoder().encode(customPrompts) {
                UserDefaults.standard.set(data, forKey: "svara.customPrompts")
            }
        }
    }
    @Published public var selectedModePresets: [String: String] = [:] {
        didSet {
            if let data = try? JSONEncoder().encode(selectedModePresets) {
                UserDefaults.standard.set(data, forKey: "svara.selectedModePresets")
            }
        }
    }
    @Published public var dictionaryTerms: [String] = [] {
        didSet {
            UserDefaults.standard.set(dictionaryTerms, forKey: "svara.dictionaryTerms")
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
            let lastFetch = UserDefaults.standard.double(forKey: "svara.lastExchangeRateFetchTime")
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
                    UserDefaults.standard.set(rounded, forKey: "svara.usdToInrRate")
                    UserDefaults.standard.set(Date().timeIntervalSince1970, forKey: "svara.lastExchangeRateFetchTime")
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
    @Published public var enhancingRecordId: UUID? = nil
    @Published public var pendingDeleteRecordId: UUID? = nil
    @Published public var copiedRecordId: UUID? = nil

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
    public let audioService = AudioCaptureService()
    public let accessibilityBridge = AccessibilityBridge()
    public let hotkeyService = GlobalHotkeyService()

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
    private var activeProcessingTask: Task<Void, Never>?
    private var retentionTimerTask: Task<Void, Never>?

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

    private init() {
        let defaults = UserDefaults.standard
        let envKey = ProcessInfo.processInfo.environment["GEMINI_API_KEY"] ?? ""
        let keychainKey = KeychainHelper.loadApiKey()
        let legacyKey = defaults.string(forKey: "svara.apiKey") ?? defaults.string(forKey: "geminiflow.apiKey")
        let initialKey = keychainKey ?? legacyKey ?? envKey
        self.apiKey = initialKey
        self.isApiKeySaved = !initialKey.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
        if keychainKey == nil && !initialKey.isEmpty {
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
        self.skipPolishing = defaults.bool(forKey: "svara.skipPolishing")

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
            var sanitized = terms.filter { term in
                if Self.isBlacklistedTerm(term) { return false }
                if term.localizedCaseInsensitiveContains("gemini 3.8 flash") { return false }
                return true
            }
            for defaultTerm in Self.defaultDictionaryTerms {
                if !sanitized.contains(defaultTerm) {
                    sanitized.append(defaultTerm)
                }
            }
            self.dictionaryTerms = sanitized
            defaults.set(sanitized, forKey: "svara.dictionaryTerms")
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

        self.draftInstructionText = self.instruction(for: .structuredPrompt)
        loadHistory()
        loadUsageHistory()
        purgeExpiredHistory()
        startRetentionSweepTimer()
        bindHotkeyCallbacks()
        bindAudioCallbacks()
        refreshExchangeRate(force: false)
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
        statusResetTask?.cancel()

        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedKey.isEmpty else {
            pillState = .error("Set Gemini API Key in Settings")
            selectedTab = .settings
            onOpenHubRequested?()
            schedulePillReset(after: 3.5)
            return
        }

        // IMMEDIATELY show floating pill on screen for zero perceived latency
        self.pillState = locked ? .listeningLocked : .listeningPTT
        self.activeContext = accessibilityBridge.captureContext()

        // Pre-warm TCP + TLS socket connection to Gemini API while user is speaking
        Task {
            await GeminiService.shared.prewarmConnection(apiKey: trimmedKey)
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
        activeContext = .empty
        enhancingRecordId = nil
        pillState = .resting
    }

    public func handleNoSpeechAbort(reason: String = "No speech detected") {
        statusResetTask?.cancel()
        activeProcessingTask?.cancel()
        audioService.cancelRecording()
        audioService.playAbortSound()
        activeContext = .empty
        enhancingRecordId = nil
        pillState = .resting
    }

    public func finishVoiceSession() {
        guard let capture = audioService.stopRecording() else {
            activeContext = .empty
            enhancingRecordId = nil
            pillState = .resting
            return
        }

        // Accidental micro-tap guard (< 0.8s) -> abort silently with Pop sound without showing error banner or API call
        if capture.duration < 0.8 {
            audioService.playAbortSound()
            activeContext = .empty
            enhancingRecordId = nil
            pillState = .resting
            return
        }

        // Dual-layer speech verification: real-time meter levels + raw PCM waveform energy
        let liveDetectedSpeech = capture.hasDetectedSpeech
        let pcmDetectedSpeech = AudioCaptureService.hasAudibleSpeech(in: capture.wavData)
        let speechPresent = liveDetectedSpeech || pcmDetectedSpeech

        // If recording was short (< 2.5s) without speech, or no speech was detected in session:
        // Abort immediately with audible Pop feedback and instantly dismiss the floating pill (no error banner).
        if !speechPresent || (capture.duration < 2.5 && !speechPresent) {
            audioService.playAbortSound()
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
            self.transformingRecordId = targetId
        }

        let effectiveMode: OutputMode = selectedMode
        let currentMode = effectiveMode
        let currentModel = effectiveModelId
        let currentKey = apiKey
        let currentContext = activeContext
        let customInstruction = instruction(for: currentMode)
        let terms = dictionaryTerms
        let shouldSkip = (currentMode == .direct) || self.skipPolishing

        pillState = .processing(targetEnhanceId != nil ? "Enhancing prompt..." : "Transcribing speech")
        let startClock = Date()

        activeProcessingTask?.cancel()
        activeProcessingTask = Task { [weak self] in
            guard let self = self else { return }
            do {
                // MARK: - Branch A: Append / Enhance Context for Existing Prompt Card
                if let targetId = targetEnhanceId,
                   let recordIndex = self.history.firstIndex(where: { $0.id == targetId }) {
                    await MainActor.run {
                        self.pillState = .processing("Enhancing prompt...")
                    }

                    // 1. Transcribe the new spoken context verbatim
                    let result = try await GeminiService.shared.processAudio(
                        wavData: capture.wavData,
                        apiKey: currentKey,
                        modelId: currentModel,
                        mode: .direct,
                        skipPolishing: true,
                        customSystemInstruction: "",
                        appContext: .empty,
                        dictionaryTerms: terms,
                        onStatusUpdate: { [weak self] status in
                            Task { @MainActor [weak self] in
                                self?.pillState = .processing(status)
                            }
                        }
                    )

                    guard !Task.isCancelled else { return }

                    let newSpeech = result.originalTranscript.trimmingCharacters(in: .whitespacesAndNewlines)
                    guard !newSpeech.isEmpty else {
                        await MainActor.run {
                            self.audioService.playAbortSound()
                            self.transformingRecordId = nil
                            self.pillState = .resting
                            self.activeContext = .empty
                        }
                        return
                    }

                    let targetRecord = self.history[recordIndex]
                    let combinedTranscript = "\(targetRecord.originalTranscript)\n\n[Additional Context]: \(newSpeech)"
                    let mode = targetRecord.activeMode

                    let updatedOutput: String
                    if mode == .direct {
                        updatedOutput = combinedTranscript
                    } else {
                        updatedOutput = try await GeminiService.shared.transformText(
                            sourceText: combinedTranscript,
                            apiKey: currentKey,
                            modelId: currentModel,
                            targetMode: mode,
                            customSystemInstruction: self.instruction(for: mode),
                            appContext: .empty,
                            dictionaryTerms: terms
                        )
                    }

                    _ = Int(Date().timeIntervalSince(startClock) * 1000)
                    let cleanOutput = SmartPromptBuilder.stripJSONArtifactsIfNeeded(updatedOutput).trimmingCharacters(in: .whitespacesAndNewlines)

                    await MainActor.run {
                        if let currentIdx = self.history.firstIndex(where: { $0.id == targetId }) {
                            self.history[currentIdx].originalTranscript = combinedTranscript
                            self.history[currentIdx].variants[mode.rawValue] = cleanOutput
                            self.history[currentIdx].durationSeconds += capture.duration
                            self.history[currentIdx].isShowingOriginal = false
                            self.saveHistory()
                            self.copyRecord(self.history[currentIdx])
                        }
                        self.transformingRecordId = nil
                        self.activeContext = .empty
                        self.pillState = .completed("Prompt enhanced & copied!")
                        self.schedulePillReset(after: 1.8)
                    }
                    return
                }

                // MARK: - Branch B: Regular New Dictation Session
                let result = try await GeminiService.shared.processAudio(
                    wavData: capture.wavData,
                    apiKey: currentKey,
                    modelId: currentModel,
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
                let cleanOutput = SmartPromptBuilder.stripJSONArtifactsIfNeeded(result.structuredOutput).trimmingCharacters(in: .whitespacesAndNewlines)
                guard !cleanOutput.isEmpty else {
                    await MainActor.run {
                        self.audioService.playAbortSound()
                        self.pillState = .resting
                        self.activeContext = .empty
                    }
                    return
                }

                let output = cleanOutput
                await MainActor.run {
                    self.lastOutputText = output
                }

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
                await MainActor.run {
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
                }

                let statusMessage = result.displayStatus.isEmpty ? currentMode.completedStatusText : result.displayStatus
                let isTargetSvaram = currentContext.bundleId == (Bundle.main.bundleIdentifier ?? "com.deepakganapathi.svaram")
                    || currentContext.appName == "Svaram"

                if isTargetSvaram {
                    // Safety Guard: When dictating with Svaram Hub open, never paste into Svaram's own search bar!
                    // Copy to clipboard safely.
                    NSPasteboard.general.clearContents()
                    NSPasteboard.general.setString(output, forType: .string)
                    await MainActor.run {
                        self.pillState = .completed(statusMessage)
                    }
                } else if self.autoPasteIntoActiveApp {
                    let pasteStatus = "Pasting into \(currentContext.appName.isEmpty ? "active app" : currentContext.appName)"
                    await MainActor.run {
                        self.pillState = .processing(pasteStatus)
                    }

                    _ = await self.accessibilityBridge.pasteText(
                        output,
                        into: currentContext,
                        restoreClipboard: self.restoreClipboardAfterPaste
                    )
                    await MainActor.run {
                        self.pillState = .completed(statusMessage)
                    }
                } else {
                    NSPasteboard.general.clearContents()
                    NSPasteboard.general.setString(output, forType: .string)
                    await MainActor.run {
                        self.pillState = .completed(statusMessage)
                    }
                }

                await MainActor.run {
                    self.schedulePillReset(after: 2.2)
                }
            } catch {
                guard !Task.isCancelled else { return }
                await MainActor.run {
                    self.pillState = .error(error.localizedDescription)
                    self.schedulePillReset(after: 3.0)
                }
            }
        }
    }

    private func schedulePillReset(after seconds: Double) {
        statusResetTask?.cancel()
        statusResetTask = Task {
            try? await Task.sleep(nanoseconds: UInt64(seconds * 1_000_000_000))
            if !Task.isCancelled && !self.audioService.isRecording {
                self.pillState = .resting
                self.activeContext = .empty
            }
        }
    }

    // MARK: - Per-Card Eloquent Style Transformations & Original Toggle
    public func toggleShowOriginal(for recordId: UUID) {
        guard let idx = history.firstIndex(where: { $0.id == recordId }) else { return }
        history[idx].isShowingOriginal.toggle()
        saveHistory()
    }

    public func selectOrGenerateVariant(for recordId: UUID, mode: OutputMode) {
        guard let idx = history.firstIndex(where: { $0.id == recordId }) else { return }
        history[idx].isShowingOriginal = false
        history[idx].activeMode = mode

        // Direct mode immediately switches to original transcript without making an API call
        if mode == .direct {
            history[idx].variants[mode.rawValue] = history[idx].originalTranscript
            saveHistory()
            copyText(history[idx].originalTranscript, recordId: recordId)
            return
        }

        // If we already cached this variant on the card, switch to it immediately!
        if let existing = history[idx].variants[mode.rawValue], !existing.isEmpty {
            copyText(existing, recordId: recordId)
            saveHistory()
            return
        }

        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedKey.isEmpty else {
            selectedTab = .settings
            return
        }

        let source = history[idx].originalTranscript
        let customInstruction = instruction(for: mode)
        let terms = dictionaryTerms
        transformingRecordId = recordId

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
            self.transformingRecordId = nil
        }
    }

    public func copyRecord(_ record: DictationRecord) {
        copyText(record.displayedText, recordId: record.id)
    }

    private func copyText(_ text: String, recordId: UUID) {
        NSPasteboard.general.clearContents()
        NSPasteboard.general.setString(text, forType: .string)
        copiedRecordId = recordId
        Task {
            try? await Task.sleep(nanoseconds: 1_500_000_000)
            if self.copiedRecordId == recordId {
                self.copiedRecordId = nil
            }
        }
    }

    public func deleteHistoryRecord(_ recordId: UUID) {
        history.removeAll { $0.id == recordId }
        saveHistory()
    }

    // MARK: - Quick Text Transform in Record Tab
    public func createCardFromQuickText() {
        let raw = quickComposeText.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !raw.isEmpty else { return }
        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedKey.isEmpty else {
            selectedTab = .settings
            return
        }

        isQuickTransforming = true
        let effectiveMode: OutputMode = selectedMode
        let mode = effectiveMode
        let customInst = instruction(for: mode)
        let terms = dictionaryTerms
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
                self.prependHistory(rec)
                self.quickComposeText = ""
                self.copyText(out, recordId: rec.id)

                let isPol = (mode != .direct)
                if isPol {
                    let inToks = GeminiPricingEstimator.estimateTextTokens(text: raw) + 120
                    let outToks = GeminiPricingEstimator.estimateTextTokens(text: out) + 64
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

    // MARK: - API Key Verification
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
    private var historyFileURL: URL {
        let appSupport = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first!
        let dir = appSupport.appendingPathComponent("Svaram", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        let newURL = dir.appendingPathComponent("history.json")

        // Migration from legacy Svara directory if present
        let legacyDir = appSupport.appendingPathComponent("Svara", isDirectory: true)
        let legacyURL = legacyDir.appendingPathComponent("history.json")
        if !FileManager.default.fileExists(atPath: newURL.path), FileManager.default.fileExists(atPath: legacyURL.path) {
            try? FileManager.default.copyItem(at: legacyURL, to: newURL)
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
            **Context & Goal:**
            Ensure the hands-free shortcut and Quick Dictation feature in Svaram works seamlessly across macOS, powered by the single-model Gemini 3.5 Flash-Lite pipeline.

            **Requirements & Details:**
            - Verify single-tap shortcut activation and automatic paste behavior.
            - Maintain low-latency speech formatting and dictation accuracy.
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
        **Context & Goal:**
        Svaram transforms everyday speech into structured prompts using Gemini 3.5 Flash-Lite.

        **Requirements & Details:**
        - High-speed multimodal speech transcription.
        - Zero local battery drain on macOS with cloud-accelerated inference.
        """

        return [item1, item2, item3, item4, item5]
    }

    private func loadHistory() {
        if let data = try? Data(contentsOf: historyFileURL),
           let decoded = try? JSONDecoder().decode([DictationRecord].self, from: data),
           !decoded.isEmpty {
            // Filter out any corrupt raw-JSON blobs from legacy runs or external scraps
            let valid = decoded.filter { rec in
                let txt = rec.variants[rec.activeMode.rawValue] ?? rec.originalTranscript
                let isRawJSON = txt.contains("\"original_transcript\":") || txt.contains("\"formatted_text\":")
                let hasCompetitorScrap = Self.isBlacklistedTerm(txt) || Self.isBlacklistedTerm(rec.originalTranscript)
                return !isRawJSON && !hasCompetitorScrap && !txt.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
            }
            if !valid.isEmpty {
                self.history = valid
                saveHistory()
                return
            }
        }

        self.history = Self.defaultStarterHistory
        saveHistory()
    }

    private func prependHistory(_ record: DictationRecord) {
        purgeExpiredHistory()
        history.insert(record, at: 0)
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
        Task.detached(priority: .utility) {
            if let data = try? JSONEncoder().encode(snapshot) {
                try? data.write(to: url, options: .atomic)
            }
        }
    }

    public func clearHistory() {
        history.removeAll()
        try? FileManager.default.removeItem(at: historyFileURL)
    }

    // MARK: - Usage History Persistence
    private var usageFileURL: URL {
        let appSupport = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first!
        let dir = appSupport.appendingPathComponent("Svaram", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir.appendingPathComponent("usage.json")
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
        Task.detached(priority: .utility) {
            if let data = try? JSONEncoder().encode(snapshot) {
                try? data.write(to: url, options: .atomic)
            }
        }
    }
}
