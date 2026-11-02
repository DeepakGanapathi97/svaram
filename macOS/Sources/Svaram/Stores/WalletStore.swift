import Foundation
import Combine
import AppKit
import SvaramCore

/// WalletStore manages wallet balances (trial and paid minutes), trial expiry,
/// live server balance sync, and local session usage event persistence.
/// Balances are shown as minutes with rupees beneath; never "credits" per UI/UX §6.3.
@MainActor
public final class WalletStore: ObservableObject {
    @Published public var trialMinutesRemaining: Int = 15
    @Published public var paidMinutesRemaining: Int = 0
    @Published public var totalSecondsRemaining: Int = 900
    @Published public var trialExpiresAt: Date? = nil
    @Published public var isLoading: Bool = false
    @Published public var lastSyncDate: Date? = nil
    @Published public var lastSyncError: String? = nil
    @Published public var usageHistory: [UsageEvent] = []

    private var cancellables = Set<AnyCancellable>()

    public var totalMinutesRemaining: Int {
        trialMinutesRemaining + paidMinutesRemaining
    }

    public var isLowBalance: Bool {
        totalMinutesRemaining < 30
    }

    // Live Usage & Cost Summaries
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

    public func todayCostFormatted(currency: UsageCurrency = .inr, rate: Double = 95.0) -> String {
        todayUsage.formattedCost(currency: currency, usdToInrRate: rate)
    }

    public func rolling24HourCostFormatted(currency: UsageCurrency = .inr, rate: Double = 95.0) -> String {
        rolling24HourUsage.formattedCost(currency: currency, usdToInrRate: rate)
    }

    public func totalCostFormatted(currency: UsageCurrency = .inr, rate: Double = 95.0) -> String {
        totalUsage.formattedCost(currency: currency, usdToInrRate: rate)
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
            let audioTokens = max(0, Int(e.audioDurationSeconds * 25.0))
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

    // MARK: - Live Server Balance Sync (MAC-06)

    public func fetchBalance() async {
        guard !isLoading else { return }
        isLoading = true
        lastSyncError = nil
        do {
            let payload = try await SvaramAPIClient.shared.fetchWalletBalance()
            let trialMins = payload.display?.trial_minutes ?? (payload.trial_seconds / 60)
            let paidMins = payload.display?.paid_minutes ?? (payload.paid_seconds / 60)
            var expiryDate: Date? = nil
            if let expStr = payload.trial_expires_at {
                let iso = ISO8601DateFormatter()
                expiryDate = iso.date(from: expStr)
            }
            self.trialMinutesRemaining = trialMins
            self.paidMinutesRemaining = paidMins
            self.totalSecondsRemaining = payload.total_seconds
            self.trialExpiresAt = expiryDate
            self.lastSyncDate = Date()
            self.isLoading = false
        } catch {
            self.lastSyncError = error.localizedDescription
            self.isLoading = false
        }
    }

    public func updateBalance(trialMinutes: Int, paidMinutes: Int, trialExpiresAt: Date?) {
        self.trialMinutesRemaining = trialMinutes
        self.paidMinutesRemaining = paidMinutes
        self.totalSecondsRemaining = (trialMinutes + paidMinutes) * 60
        self.trialExpiresAt = trialExpiresAt
    }

    public func openTopUp() {
        NSWorkspace.shared.open(SvaramConfig.topUpURL)
    }

    public func openAccount() {
        NSWorkspace.shared.open(SvaramConfig.accountURL)
    }

    public func shouldShowLowBalanceNudge() -> Bool {
        guard isLowBalance else { return false }
        let key = "svaram_last_low_balance_nudge_date"
        let todayStr = ISO8601DateFormatter().string(from: Calendar.current.startOfDay(for: Date()))
        let lastStr = UserDefaults.standard.string(forKey: key)
        if lastStr != todayStr {
            UserDefaults.standard.set(todayStr, forKey: key)
            return true
        }
        return false
    }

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

    private let customFileURL: URL?

    private var usageFileURL: URL {
        if let custom = customFileURL {
            return custom
        }
        let appSupport = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first!
        let dir = appSupport.appendingPathComponent("Svaram", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir.appendingPathComponent("usage.json")
    }

    public init(fileURL: URL? = nil) {
        self.customFileURL = fileURL
        loadUsageHistory()

        // Sync balance on window focus / app activation (MAC-06)
        NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification)
            .receive(on: RunLoop.main)
            .sink { [weak self] _ in
                Task { [weak self] in
                    await self?.fetchBalance()
                }
            }
            .store(in: &cancellables)

        // Initial launch sync
        Task { [weak self] in
            await self?.fetchBalance()
        }
    }

    public func loadUsageHistory() {
        if let data = try? Data(contentsOf: usageFileURL),
           let decoded = try? JSONDecoder().decode([UsageEvent].self, from: data) {
            self.usageHistory = decoded
            return
        }

        #if DEBUG
        // Seed usage history only in DEBUG preview/test builds
        let sampleEvent1 = UsageEvent(
            timestamp: Date().addingTimeInterval(-120),
            audioDurationSeconds: 82,
            inputTokens: 160,
            outputTokens: 110,
            wordCount: 205,
            isPolished: true,
            modelSTT: "",
            modelRewriter: nil,
            estimatedCostUSD: 0.007
        )
        let sampleEvent2 = UsageEvent(
            timestamp: Date().addingTimeInterval(-600),
            audioDurationSeconds: 126,
            inputTokens: 140,
            outputTokens: 90,
            wordCount: 315,
            isPolished: true,
            modelSTT: "",
            modelRewriter: nil,
            estimatedCostUSD: 0.011
        )
        self.usageHistory = [sampleEvent1, sampleEvent2]
        saveUsageHistory()
        #else
        // BUG-06: Release builds start with clean unseeded usage events
        self.usageHistory = []
        #endif
    }

    public func saveUsageHistory() {
        let snapshot = usageHistory
        let url = usageFileURL
        Task.detached(priority: .utility) {
            if let data = try? JSONEncoder().encode(snapshot) {
                try? data.write(to: url, options: .atomic)
            }
        }
    }
}
