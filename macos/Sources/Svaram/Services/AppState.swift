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
    @Published public var restoreClipboardAfterPaste: Bool {
        didSet { UserDefaults.standard.set(restoreClipboardAfterPaste, forKey: "svara.restoreClipboard") }
    }
    @Published public var showFloatingPill: Bool {
        didSet {
            UserDefaults.standard.set(showFloatingPill, forKey: "svara.showFloatingPill")
            onFloatingPillVisibilityChanged?(showFloatingPill && pillState != .resting)
        }
    }
    @Published public var historyRetention: HistoryRetentionOption {
        didSet {
            UserDefaults.standard.set(historyRetention.rawValue, forKey: "svara.historyRetention")
            purgeExpiredHistory()
        }
    }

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

    // MARK: - Pay-As-You-Go Wallet & Account State
    @Published public var walletState: WalletState = .initialGuest
    @Published public var isRefreshingWallet: Bool = false
    @Published public var isDeveloperByokEnabled: Bool = false {
        didSet {
            UserDefaults.standard.set(isDeveloperByokEnabled, forKey: "svara.isDeveloperByokEnabled")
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

    // MARK: - Pay-As-You-Go Wallet Actions
    public func refreshWalletStatus() async {
        guard !isDeveloperByokEnabled else { return }
        await MainActor.run { isRefreshingWallet = true }
        defer {
            Task { @MainActor in
                try? await Task.sleep(nanoseconds: 600_000_000)
                self.isRefreshingWallet = false
            }
        }
        do {
            let status = try await SvaramBackendService.shared.fetchWalletStatus()
            await MainActor.run {
                self.walletState = status
            }
        } catch {
            print("Failed to fetch wallet status: \(error)")
        }
    }

    public func saveAuthToken(jwt: String, email: String) {
        Task {
            await SvaramBackendService.shared.saveAuthSession(jwt: jwt, email: email)
            await refreshWalletStatus()
        }
    }

    public func signOut() {
        Task {
            await SvaramBackendService.shared.clearAuthSession()
            self.walletState = .initialGuest
        }
    }

    public func topUp(packId: String) {
        Task {
            do {
                let url = try await SvaramBackendService.shared.createTopUpLink(packId: packId)
                NSWorkspace.shared.open(url)
            } catch {
                self.pillState = .error(error.localizedDescription)
                self.schedulePillReset(after: 3.0)
            }
        }
    }

    /// Atomically updates active model selection, guarding against redundant mutations
    public func selectModel(_ modelId: String) {
        let trimmed = modelId.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return }
        guard selectedModelId != trimmed || useCustomModelId else { return }
        objectWillChange.send()
        useCustomModelId = false
        selectedModelId = trimmed
    }

    private var statusResetTask: Task<Void, Never>?
    private var activeProcessingTask: Task<Void, Never>?
    private var retentionTimerTask: Task<Void, Never>?

    public var effectiveModelId: String {
        if useCustomModelId && !customModelId.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            return customModelId.trimmingCharacters(in: .whitespacesAndNewlines)
        }
        return selectedModelId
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

        if !defaults.bool(forKey: "svara.migratedDefaultTranscribeModel") {
            defaults.set(true, forKey: "svara.migratedDefaultTranscribeModel")
            let existing = defaults.string(forKey: "svara.selectedModelId")
            if existing == nil || existing == "gemini-3.8-flash" {
                defaults.set("gemini-3.5-transcribe", forKey: "svara.selectedModelId")
            }
        }
        self.selectedModelId = defaults.string(forKey: "svara.selectedModelId") ?? "gemini-3.5-transcribe"
        self.customModelId = defaults.string(forKey: "svara.customModelId") ?? ""
        self.useCustomModelId = defaults.bool(forKey: "svara.useCustomModelId")

        if let modeRaw = defaults.string(forKey: "svara.selectedMode"),
           let mode = OutputMode(rawValue: modeRaw) {
            self.selectedMode = mode
        } else {
            self.selectedMode = .structuredPrompt
        }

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

        if defaults.object(forKey: "svara.showFloatingPill") == nil {
            self.showFloatingPill = true
        } else {
            self.showFloatingPill = defaults.bool(forKey: "svara.showFloatingPill")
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

        if let terms = defaults.stringArray(forKey: "svara.dictionaryTerms") {
            self.dictionaryTerms = terms
        } else {
            self.dictionaryTerms = ["Svaram", "Gemini 3.5 Transcribe", "Google AI", "Antigravity", "macOS", "SwiftUI"]
        }

        self.draftInstructionText = self.instruction(for: .structuredPrompt)
        loadHistory()
        purgeExpiredHistory()
        startRetentionSweepTimer()
        self.isDeveloperByokEnabled = defaults.bool(forKey: "svara.isDeveloperByokEnabled")
        bindHotkeyCallbacks()

        Task { [weak self] in
            await self?.refreshWalletStatus()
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

        if capture.duration < 0.22 {
            pillState = .resting
            return
        }

        let currentMode = selectedMode
        let currentModel = effectiveModelId
        let currentKey = apiKey
        let currentContext = activeContext
        let customInstruction = instruction(for: currentMode)
        let terms = dictionaryTerms

        if !isDeveloperByokEnabled && !walletState.hasUsableBalance {
            pillState = .error("Low balance • Click to top up")
            schedulePillReset(after: 4.0)
            return
        }

        pillState = .processing(currentMode.processingStatusText)
        let startClock = Date()

        activeProcessingTask?.cancel()
        activeProcessingTask = Task {
            do {
                let originalTranscriptText: String
                let structuredOutputText: String
                let latencyMs: Int

                if !self.isDeveloperByokEnabled {
                    let backendResult = try await SvaramBackendService.shared.processAudio(
                        wavData: capture.wavData,
                        audioDurationSeconds: capture.duration,
                        mode: currentMode,
                        customInstruction: customInstruction,
                        appName: currentContext.appName,
                        dictionaryTerms: terms
                    )
                    originalTranscriptText = backendResult.originalTranscript
                    structuredOutputText = backendResult.structuredOutput
                    latencyMs = backendResult.latencyMs
                    self.walletState.freeRequestsLeft = backendResult.remainingFree
                    self.walletState.balanceCredits = backendResult.remainingCredits
                } else {
                    let result = try await GeminiService.shared.processAudio(
                        wavData: capture.wavData,
                        apiKey: currentKey,
                        modelId: currentModel,
                        mode: currentMode,
                        customSystemInstruction: customInstruction,
                        appContext: currentContext,
                        dictionaryTerms: terms
                    )
                    originalTranscriptText = result.originalTranscript
                    structuredOutputText = result.structuredOutput
                    latencyMs = Int(Date().timeIntervalSince(startClock) * 1000)
                }

                guard !Task.isCancelled else { return }

                let output = structuredOutputText
                guard !output.isEmpty else {
                    self.pillState = .resting
                    return
                }

                self.lastOutputText = output

                let record = DictationRecord(
                    durationSeconds: capture.duration,
                    activeMode: currentMode,
                    modelId: self.isDeveloperByokEnabled ? currentModel : "gemini-3.5-transcribe",
                    targetAppName: currentContext.appName,
                    originalTranscript: originalTranscriptText,
                    structuredOutput: output,
                    latencyMs: latencyMs
                )
                self.prependHistory(record)

                if self.autoPasteIntoActiveApp {
                    _ = await self.accessibilityBridge.pasteText(
                        output,
                        into: currentContext,
                        restoreClipboard: self.restoreClipboardAfterPaste
                    )
                    self.pillState = .completed(currentMode.completedStatusText)
                } else {
                    NSPasteboard.general.clearContents()
                    NSPasteboard.general.setString(output, forType: .string)
                    self.pillState = .completed(currentMode.copiedStatusText)
                }

                self.schedulePillReset(after: 1.2)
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
            if !Task.isCancelled && !self.audioService.isRecording {
                self.pillState = .resting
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

        // If we already cached this variant on the card, switch to it immediately!
        if let existing = history[idx].variants[mode.rawValue], !existing.isEmpty {
            copyText(existing, recordId: recordId)
            saveHistory()
            return
        }

        // Balance guard for managed users
        if !isDeveloperByokEnabled && !walletState.hasUsableTransformBalance {
            pillState = .error("Low balance • Top up to rewrite")
            schedulePillReset(after: 3.5)
            return
        }

        let source = history[idx].originalTranscript
        let customInstruction = instruction(for: mode)
        let terms = dictionaryTerms
        transformingRecordId = recordId

        Task {
            do {
                let transformed: String
                if !self.isDeveloperByokEnabled {
                    let result = try await SvaramBackendService.shared.transformText(
                        sourceText: source,
                        targetMode: mode,
                        customInstruction: customInstruction
                    )
                    transformed = result.transformedText
                    self.walletState.balanceCredits = result.remainingCredits
                    self.walletState.freeTransformsLeft = result.remainingFreeTransforms
                    self.walletState.freeRequestsLeft = result.remainingFreeRequests
                } else {
                    let trimmedKey = self.apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
                    guard !trimmedKey.isEmpty else {
                        self.selectedTab = .settings
                        self.transformingRecordId = nil
                        return
                    }
                    transformed = try await GeminiService.shared.transformText(
                        sourceText: source,
                        apiKey: trimmedKey,
                        modelId: "gemini-3.5-flash-lite",
                        targetMode: mode,
                        customSystemInstruction: customInstruction,
                        dictionaryTerms: terms
                    )
                }
                if let currentIdx = self.history.firstIndex(where: { $0.id == recordId }), !transformed.isEmpty {
                    self.history[currentIdx].variants[mode.rawValue] = transformed
                    self.history[currentIdx].activeMode = mode
                    self.history[currentIdx].isShowingOriginal = false
                    self.saveHistory()
                    self.copyText(transformed, recordId: recordId)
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
        let mode = selectedMode
        let model = effectiveModelId
        let customInst = instruction(for: mode)
        let terms = dictionaryTerms
        let startClock = Date()

        Task {
            do {
                let out = try await GeminiService.shared.transformText(
                    sourceText: raw,
                    apiKey: trimmedKey,
                    modelId: model,
                    targetMode: mode,
                    customSystemInstruction: customInst,
                    dictionaryTerms: terms
                )
                let latencyMs = Int(Date().timeIntervalSince(startClock) * 1000)
                let rec = DictationRecord(
                    durationSeconds: Double(max(3, raw.split(separator: " ").count / 3)),
                    activeMode: mode,
                    modelId: model,
                    targetAppName: "Svaram Studio",
                    originalTranscript: raw,
                    structuredOutput: out,
                    latencyMs: latencyMs
                )
                self.prependHistory(rec)
                self.quickComposeText = ""
                self.copyText(out, recordId: rec.id)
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

    private func loadHistory() {
        if let data = try? Data(contentsOf: historyFileURL),
           let decoded = try? JSONDecoder().decode([DictationRecord].self, from: data),
           !decoded.isEmpty {
            self.history = decoded
            return
        }

        // Seed with realistic starter examples matching everyday voice dictation and prompt engineering
        var sample1 = DictationRecord(
            timestamp: Date().addingTimeInterval(-120),
            durationSeconds: 48,
            activeMode: .polish,
            modelId: "gemini-3.5-transcribe",
            targetAppName: "Slack",
            originalTranscript: "hey team let's make sure the engineering specs for the payment gateway are reviewed by Wednesday and all pull requests are merged before sprint freeze on Friday",
            structuredOutput: "Hey team, let's make sure the engineering specs for the payment gateway are reviewed by Wednesday, and all pull requests are merged before the sprint freeze on Friday.",
            latencyMs: 420
        )
        sample1.variants[OutputMode.structuredPrompt.rawValue] = """
        **Objective:** Finalize payment gateway engineering review and merge open PRs before sprint freeze.

        **Key Deliverables:**
        - Complete engineering spec reviews by Wednesday.
        - Verify and merge all open pull requests by Friday.
        """
        sample1.variants[OutputMode.keyPoints.rawValue] = """
        • Review payment gateway engineering specs by Wednesday.
        • Merge all approved pull requests before Friday sprint freeze.
        """

        var sample2 = DictationRecord(
            timestamp: Date().addingTimeInterval(-600),
            durationSeconds: 74,
            activeMode: .polish,
            modelId: "gemini-3.5-transcribe",
            targetAppName: "Cursor",
            originalTranscript: "we need to optimize the checkout flow on mobile to reduce user drop-off at shipping make sure address auto-completion works and keep the total summary visible on small screens",
            structuredOutput: "We need to optimize the mobile checkout flow to reduce user drop-off during the shipping step. Please ensure address auto-completion works smoothly and keep the order summary visible on smaller screens.",
            latencyMs: 490
        )
        sample2.variants[OutputMode.structuredPrompt.rawValue] = """
        **Objective:** Optimize mobile checkout flow to minimize user drop-off at the shipping step.

        **Requirements:**
        1. Implement address auto-completion for shipping fields.
        2. Keep order summary sticky/visible across mobile viewports.
        """

        self.history = [sample1, sample2]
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
}
