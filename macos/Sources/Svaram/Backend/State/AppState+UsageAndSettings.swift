import Foundation
import SvaramModels
import SvaramStores
import SvaramAI

extension AppState {
    // MARK: - Live Usage & Cost Metrics
    /// Re-renders usage readouts just after local midnight so "Today" resets without a new dictation.
    internal func scheduleMidnightUsageRefresh() {
        midnightRefreshTask?.cancel()
        midnightRefreshTask = Task { @MainActor [weak self] in
            while !Task.isCancelled {
                let now = Date()
                let next = Calendar.current.nextDate(
                    after: now,
                    matching: DateComponents(hour: 0, minute: 0, second: 1),
                    matchingPolicy: .nextTime
                ) ?? now.addingTimeInterval(3600)
                try? await Task.sleep(nanoseconds: UInt64(max(1, next.timeIntervalSince(now)) * 1_000_000_000))
                guard let self = self, !Task.isCancelled else { return }
                self.objectWillChange.send()
            }
        }
    }

    public var todayUsage: UsageSummary {
        let startOfToday = Calendar.current.startOfDay(for: Date())
        let todayEvents = usageHistory.filter { $0.timestamp >= startOfToday }
        return UsageStore.summarize(events: todayEvents)
    }

    public var rolling24HourUsage: UsageSummary {
        let cutoff = Date().addingTimeInterval(-86400)
        let recent = usageHistory.filter { $0.timestamp >= cutoff }
        return UsageStore.summarize(events: recent)
    }

    public var totalUsage: UsageSummary {
        UsageStore.summarize(events: usageHistory)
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

    public func recordUsageEvent(
        audioDurationSeconds: Double,
        inputTokens: Int,
        outputTokens: Int,
        wordCount: Int = 0,
        isPolished: Bool,
        modelSTT: String = GeminiModelInfo.transcriptionModelId,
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

    public func refreshExchangeRate(force: Bool = false) {
        guard !isFetchingExchangeRate else { return }

        if !force {
            PreferencesKeys.migrateLegacyKeysIfNeeded(in: defaults)
            let lastFetch = defaults.double(forKey: PreferencesKeys.lastExchangeRateFetchTime)
            let now = Date().timeIntervalSince1970
            if lastFetch > 0 && (now - lastFetch) < 86_400.0 && self.usdToInrRate > 0 {
                let lastDate = Date(timeIntervalSince1970: lastFetch)
                let fmt = DateFormatter()
                fmt.dateFormat = "h:mm a"
                if Calendar.current.isDateInToday(lastDate) {
                    self.exchangeRateFetchStatus = "Updated today at \(fmt.string(from: lastDate))"
                    return
                }
            }
        }

        isFetchingExchangeRate = true
        exchangeRateFetchStatus = "Fetching live FX rates"

        Task { [weak self] in
            let result = await ExchangeRateService.fetchUSDToINRRate()
            try? await Task.sleep(nanoseconds: 350_000_000)

            Task { @MainActor [weak self] in
                guard let self = self else { return }
                self.isFetchingExchangeRate = false
                if let result {
                    let rounded = (result.rate * 100).rounded() / 100.0
                    self.usdToInrRate = rounded
                    self.lastExchangeRateUpdateTime = Date()
                    self.defaults.set(rounded, forKey: PreferencesKeys.usdToInrRate)
                    self.defaults.set(Date().timeIntervalSince1970, forKey: PreferencesKeys.lastExchangeRateFetchTime)
                    let fmt = DateFormatter()
                    fmt.dateFormat = "h:mm a"
                    self.exchangeRateFetchStatus = "Updated at \(fmt.string(from: Date())) (\(result.source))"
                } else {
                    self.exchangeRateFetchStatus = "Using cached rate (offline)"
                }
            }
        }
    }

    // MARK: - Custom Instructions & Presets
    public func selectedPresetId(for mode: OutputMode) -> String {
        SettingsStore.selectedPresetId(
            for: mode,
            selectedModePresets: selectedModePresets,
            promptStructurePreset: promptStructurePreset
        )
    }

    public func activePreset(for mode: OutputMode) -> ModeStylePreset? {
        SettingsStore.activePreset(
            for: mode,
            selectedModePresets: selectedModePresets,
            promptStructurePreset: promptStructurePreset
        )
    }

    public func combinedModePresetTitle(for mode: OutputMode, concise: Bool = false) -> String {
        ModeStylePreset.combinedDisplayTitle(
            modeLabel: concise ? mode.shortLabel : mode.title,
            modeFullTitle: mode.title,
            presetTitle: activePreset(for: mode)?.title
        )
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
        SettingsStore.resolvedInstruction(
            for: mode,
            selectedModePresets: selectedModePresets,
            promptStructurePreset: promptStructurePreset,
            customPrompts: customPrompts
        )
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

    // MARK: - Dictionary Helpers
    public static var defaultDictionaryTerms: [String] { DictionaryStore.defaultTerms }

    public static func isBlacklistedTerm(_ text: String) -> Bool {
        DictionaryStore.isBlacklistedTerm(text)
    }

    @discardableResult
    public func addDictionaryTerm(_ raw: String) -> Bool {
        guard let sanitized = DictionaryStore.canInsert(raw, existing: dictionaryTerms) else {
            return false
        }
        dictionaryTerms.append(sanitized)
        return true
    }

    public func removeDictionaryTerm(_ term: String) {
        dictionaryTerms.removeAll { $0 == term }
    }

    // MARK: - History & Usage Disk Persistence
    public static var defaultStarterHistory: [DictationRecord] {
        HistoryStore.defaultStarterHistory
    }

    internal var historyFileURL: URL {
        HistoryStore.historyFileURL(customStorageDirectory: customStorageDirectory)
    }

    internal var usageFileURL: URL {
        UsageStore.usageFileURL(customStorageDirectory: customStorageDirectory)
    }

    internal func loadHistory() {
        let result = HistoryStore.loadHistory(from: historyFileURL, defaults: defaults)
        self.history = result.records
        if result.needsSave {
            saveHistory()
        }
    }

    /// Adds timings measured after the record was saved (paste and total) and logs the breakdown.
    internal func mergeStageTimings(for id: UUID, _ extra: [String: Int]) {
        guard let index = history.firstIndex(where: { $0.id == id }) else { return }
        var timings = history[index].stageTimings ?? [:]
        timings.merge(extra) { _, new in new }
        history[index].stageTimings = timings
        saveHistory()
        let order = ["encode", "context", "model", "paste", "total"]
        let line = order.compactMap { key in timings[key].map { "\(key)=\($0)ms" } }.joined(separator: " ")
        NSLog("[Svaram][Timing] %@", line)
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

    internal func startRetentionSweepTimer() {
        retentionTimerTask?.cancel()
        retentionTimerTask = Task { [weak self] in
            while !Task.isCancelled {
                try? await Task.sleep(nanoseconds: 60 * 1_000_000_000)
                guard !Task.isCancelled, let self = self else { break }
                self.purgeExpiredHistory()
            }
        }
    }

    internal func saveHistory() {
        HistoryStore.save(history, to: historyFileURL, queue: Self.storageQueue)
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
        defaults.set(true, forKey: HistoryStore.hasSeededStarterHistoryKey)
        saveHistory()
    }

    internal func loadUsageHistory() {
        let result = UsageStore.loadUsageHistory(from: usageFileURL)
        self.usageHistory = result.events
        if result.needsSave {
            saveUsageHistory()
        }
    }

    internal func saveUsageHistory() {
        UsageStore.save(usageHistory, to: usageFileURL, queue: Self.storageQueue)
    }

    public func flushStorageForTesting() {
        Self.storageQueue.sync {}
    }
}
