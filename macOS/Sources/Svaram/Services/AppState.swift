import Foundation
import SwiftUI
import AppKit
import Combine

/// AppState is a transitional facade over AppEnvironment and focused stores.
/// ARCH-07 resolution: all actual business logic and persistence live in dedicated stores:
/// - SettingsStore
/// - HistoryStore
/// - DictionaryStore
/// - WalletStore
/// - SessionStore
/// This file will be phased out in MAC-03 when HubWindowView is split into modular components.
@MainActor
public final class AppState: ObservableObject {
    public static let shared = AppState()

    public let env: AppEnvironment
    private var cancellables = Set<AnyCancellable>()

    public enum VerificationState: Equatable {
        case idle
        case verifying
        case valid(Int)
        case invalid(String)
    }

    // MARK: - Initializer & Store Observation
    public init(env: AppEnvironment? = nil) {
        let activeEnv = env ?? AppEnvironment.shared
        self.env = activeEnv

        // Forward store updates to any view observing AppState during the transition period
        activeEnv.settings.objectWillChange
            .sink { [weak self] _ in self?.objectWillChange.send() }
            .store(in: &cancellables)

        activeEnv.history.objectWillChange
            .sink { [weak self] _ in self?.objectWillChange.send() }
            .store(in: &cancellables)

        activeEnv.dictionary.objectWillChange
            .sink { [weak self] _ in self?.objectWillChange.send() }
            .store(in: &cancellables)

        activeEnv.wallet.objectWillChange
            .sink { [weak self] _ in self?.objectWillChange.send() }
            .store(in: &cancellables)

        activeEnv.session.objectWillChange
            .sink { [weak self] _ in self?.objectWillChange.send() }
            .store(in: &cancellables)
    }

    // MARK: - Services Accessors
    public var audioService: AudioCaptureService { env.audioService }
    public var accessibilityBridge: AccessibilityBridge { env.accessibilityBridge }
    public var hotkeyService: GlobalHotkeyService { env.hotkeyService }

    public var onFloatingPillVisibilityChanged: ((Bool) -> Void)? {
        get { env.onFloatingPillVisibilityChanged }
        set { env.onFloatingPillVisibilityChanged = newValue }
    }
    public var onOpenHubRequested: (() -> Void)? {
        get { env.onOpenHubRequested }
        set { env.onOpenHubRequested = newValue }
    }

    // MARK: - Settings Store Delegation
    public var selectedMode: OutputMode {
        get { env.settings.selectedMode }
        set { env.settings.selectedMode = newValue }
    }
    public var promptStructurePreset: PromptStructurePreset {
        get { env.settings.promptStructurePreset }
        set { env.settings.promptStructurePreset = newValue }
    }
    public var selectedHotkey: HotkeyOption {
        get { env.settings.selectedHotkey }
        set { env.settings.selectedHotkey = newValue }
    }
    public var autoPasteIntoActiveApp: Bool {
        get { env.settings.autoPasteIntoActiveApp }
        set { env.settings.autoPasteIntoActiveApp = newValue }
    }
    public var isSmartContextualPolishingEnabled: Bool {
        get { env.settings.isSmartContextualPolishingEnabled }
        set { env.settings.isSmartContextualPolishingEnabled = newValue }
    }
    public var shouldShowOutputStyleControls: Bool {
        env.settings.shouldShowOutputStyleControls
    }
    public var restoreClipboardAfterPaste: Bool {
        get { env.settings.restoreClipboardAfterPaste }
        set { env.settings.restoreClipboardAfterPaste = newValue }
    }
    public var showFloatingPill: Bool {
        get { env.settings.showFloatingPill }
        set { env.settings.showFloatingPill = newValue }
    }
    public var isOnboardingDismissed: Bool {
        get { env.settings.isOnboardingDismissed }
        set { env.settings.isOnboardingDismissed = newValue }
    }
    public var showDailyStatistics: Bool {
        get { env.settings.showDailyStatistics }
        set { env.settings.showDailyStatistics = newValue }
    }
    public var historyRetention: HistoryRetentionOption {
        get { env.settings.historyRetention }
        set { env.settings.historyRetention = newValue }
    }
    public var customPrompts: [String: String] {
        get { env.settings.customPrompts }
        set { env.settings.customPrompts = newValue }
    }
    public var selectedModePresets: [String: String] {
        get { env.settings.selectedModePresets }
        set { env.settings.selectedModePresets = newValue }
    }

    public var selectedTab: HubTab {
        get { env.settings.selectedTab }
        set { env.settings.selectedTab = newValue }
    }
    public var editingMode: OutputMode {
        get { env.settings.editingMode }
        set { env.settings.editingMode = newValue }
    }
    public var draftInstructionText: String {
        get { env.settings.draftInstructionText }
        set { env.settings.draftInstructionText = newValue }
    }
    public var isModelListExpanded: Bool {
        get { env.settings.isModelListExpanded }
        set { env.settings.isModelListExpanded = newValue }
    }
    public var isStylePresetsExpanded: Bool {
        get { env.settings.isStylePresetsExpanded }
        set { env.settings.isStylePresetsExpanded = newValue }
    }
    public var isPromptEditorExpanded: Bool {
        get { env.settings.isPromptEditorExpanded }
        set { env.settings.isPromptEditorExpanded = newValue }
    }
    public var isShortcutSettingsExpanded: Bool {
        get { env.settings.isShortcutSettingsExpanded }
        set { env.settings.isShortcutSettingsExpanded = newValue }
    }

    public func selectedPresetId(for mode: OutputMode) -> String {
        env.settings.selectedPresetId(for: mode)
    }
    public func activePreset(for mode: OutputMode) -> ModeStylePreset? {
        env.settings.activePreset(for: mode)
    }
    public func setPreset(_ presetId: String, for mode: OutputMode) {
        env.settings.setPreset(presetId, for: mode)
    }
    public func instruction(for mode: OutputMode) -> String {
        env.settings.instruction(for: mode)
    }
    public func setInstruction(_ text: String, for mode: OutputMode) {
        env.settings.setInstruction(text, for: mode)
    }
    public func resetInstruction(for mode: OutputMode) {
        env.settings.resetInstruction(for: mode)
    }

    // Deprecated dead keys removed from persistence (kept in-memory for transition)
    public var skipPolishing: Bool = false
    public var showDailyPricing: Bool = true
    public var customModelId: String = ""
    public var useCustomModelId: Bool = false
    public var selectedModelId: String = ""
    public var effectiveModelId: String { "" }
    public func selectModel(_ modelId: String = "") {}
    public var selectedCurrency: UsageCurrency = .inr
    public var usdToInrRate: Double = 95.0
    public var isFetchingExchangeRate: Bool = false
    public var lastExchangeRateUpdateTime: Date? = nil
    public var exchangeRateFetchStatus: String? = nil
    public func refreshExchangeRate() {}

    // MARK: - History Store Delegation
    public var history: [DictationRecord] {
        get { env.history.history }
        set { env.history.history = newValue }
    }
    public var historySearchQuery: String {
        get { env.history.historySearchQuery }
        set { env.history.historySearchQuery = newValue }
    }
    public var transformingRecordId: UUID? {
        get { env.history.transformingRecordId }
        set { env.history.transformingRecordId = newValue }
    }
    public var copiedRecordId: UUID? {
        get { env.history.copiedRecordId }
        set { env.history.copiedRecordId = newValue }
    }
    public var filteredHistory: [DictationRecord] {
        env.history.filteredHistory
    }
    public func toggleShowOriginal(for recordId: UUID) {
        env.history.toggleShowOriginal(for: recordId)
    }
    public func copyRecord(_ record: DictationRecord) {
        env.history.copyRecord(record)
    }
    public func deleteHistoryRecord(_ recordId: UUID) {
        env.history.deleteHistoryRecord(recordId)
    }
    public func clearHistory() {
        env.history.clearHistory()
    }
    public func purgeExpiredHistory() {
        env.history.purgeExpiredHistory(retention: env.settings.historyRetention)
    }

    // MARK: - Dictionary Store Delegation
    public var dictionaryTerms: [String] {
        get { env.dictionary.dictionaryTerms }
        set { env.dictionary.dictionaryTerms = newValue }
    }
    public var newDictionaryWord: String {
        get { env.dictionary.newDictionaryWord }
        set { env.dictionary.newDictionaryWord = newValue }
    }

    // MARK: - Wallet Store Delegation
    public var walletStore: WalletStore { env.wallet }
    public var todayMinutesRecorded: Int {
        Int(env.wallet.todayUsage.audioDurationSeconds / 60.0)
    }
    public func openTopUp() { env.wallet.openTopUp() }
    public func openAccount() { env.wallet.openAccount() }
    public var usageHistory: [UsageEvent] {
        get { env.wallet.usageHistory }
        set { env.wallet.usageHistory = newValue }
    }
    public var todayUsage: UsageSummary { env.wallet.todayUsage }
    public var rolling24HourUsage: UsageSummary { env.wallet.rolling24HourUsage }
    public var totalUsage: UsageSummary { env.wallet.totalUsage }
    public var todayCostFormatted: String { env.wallet.todayCostFormatted(currency: selectedCurrency, rate: usdToInrRate) }
    public var rolling24HourCostFormatted: String { env.wallet.rolling24HourCostFormatted(currency: selectedCurrency, rate: usdToInrRate) }
    public var totalCostFormatted: String { env.wallet.totalCostFormatted(currency: selectedCurrency, rate: usdToInrRate) }
    public func recordUsageEvent(
        audioDurationSeconds: Double,
        inputTokens: Int,
        outputTokens: Int,
        wordCount: Int = 0,
        isPolished: Bool,
        modelSTT: String = "",
        modelRewriter: String? = nil,
        estimatedCostUSD: Double = 0
    ) {
        env.wallet.recordUsageEvent(
            audioDurationSeconds: audioDurationSeconds,
            inputTokens: inputTokens,
            outputTokens: outputTokens,
            wordCount: wordCount,
            isPolished: isPolished,
            modelSTT: modelSTT,
            modelRewriter: modelRewriter,
            estimatedCostUSD: estimatedCostUSD
        )
    }
    public func resetUsage() { env.wallet.resetUsage() }

    // MARK: - Session Store Delegation
    public var pillState: PillIndicatorState {
        get { env.session.pillState }
        set { env.session.pillState = newValue }
    }
    public var lastActivePillState: PillIndicatorState {
        env.session.lastActivePillState
    }
    public var activeContext: ActiveAppContext {
        get { env.session.activeContext }
        set { env.session.activeContext = newValue }
    }
    public var lastOutputText: String {
        get { env.session.lastOutputText }
        set { env.session.lastOutputText = newValue }
    }
    public var isPillHovering: Bool {
        get { env.session.isPillHovering }
        set { env.session.isPillHovering = newValue }
    }
    public var quickComposeText: String {
        get { env.session.quickComposeText }
        set { env.session.quickComposeText = newValue }
    }
    public var isQuickTransforming: Bool {
        get { env.session.isQuickTransforming }
        set { env.session.isQuickTransforming = newValue }
    }
    public var authService: AuthService { env.auth }
    public var apiKey: String = ""
    public var apiKeyVerificationState: VerificationState = .idle
    public var fetchedRemoteModels: [String] = []
    public var isApiKeySaved: Bool = false

    public func previewFloatingPill(duration: Double = 5.0) {
        env.session.previewFloatingPill(duration: duration)
    }
    public func toggleVoiceSessionFromUI() {
        env.session.toggleVoiceSessionFromUI()
    }
    public func startVoiceSession(locked: Bool) {
        env.session.startVoiceSession(locked: locked)
    }
    public func cancelVoiceSession() {
        env.session.cancelVoiceSession()
    }
    public func finishVoiceSession() {
        env.session.finishVoiceSession()
    }
    public func retryLastFailedVoiceSession() {
        env.session.retryLastFailedVoiceSession()
    }
    public func selectOrGenerateVariant(for recordId: UUID, mode: OutputMode) {
        env.session.transformRecord(recordId: recordId, mode: mode)
    }
    public func createCardFromQuickText() {
        env.session.createCardFromQuickText()
    }
    public func verifyAndSaveApiKey() {
        env.session.verifyAndSaveApiKey()
    }
    public func replaceApiKey() {
        env.session.replaceApiKey()
    }
}
