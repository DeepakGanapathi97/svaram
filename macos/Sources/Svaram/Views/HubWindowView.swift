import SwiftUI
import AppKit

// MARK: - Google AI Edge Eloquent Palette Constants
public enum EloquentTheme {
    public static let windowWhite = Color.white
    public static let canvasBg = Color(red: 0.953, green: 0.961, blue: 0.976)       // #F3F5F9
    public static let sidebarActivePill = Color(red: 0.761, green: 0.906, blue: 1.0) // #C2E7FF
    public static let sidebarActiveText = Color(red: 0.0, green: 0.114, blue: 0.208) // #001D35
    public static let sidebarInactiveText = Color(red: 0.34, green: 0.36, blue: 0.38)
    public static let textPrimary = Color(red: 0.12, green: 0.12, blue: 0.12)        // #1F1F1F
    public static let textSecondary = Color(red: 0.455, green: 0.467, blue: 0.459)   // #747775
    public static let pillBorder = Color(red: 0.769, green: 0.780, blue: 0.773)      // #C4C7C5
    public static let badgeCardBg = Color(red: 0.929, green: 0.949, blue: 0.980)     // #EDF2FA
    public static let badgeCardStroke = Color(red: 0.827, green: 0.890, blue: 0.992) // #D3E3FD
    public static let googleBlue = Color(red: 0.043, green: 0.341, blue: 0.816)      // #0B57D0
}

public struct HubWindowView: View {
    @ObservedObject var appState: AppState
    @ObservedObject var audioService: AudioCaptureService
    @ObservedObject var accessibilityBridge: AccessibilityBridge

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
        self.accessibilityBridge = appState.accessibilityBridge
    }

    public var body: some View {
        HStack(spacing: 0) {
            // Left Sidebar (Pure White — Google AI Edge Eloquent style)
            sidebarView
                .frame(width: 248)
                .background(EloquentTheme.windowWhite)

            // Right Rounded Canvas (#F3F5F9 inset inside white window)
            ZStack {
                RoundedRectangle(cornerRadius: 24, style: .continuous)
                    .fill(EloquentTheme.canvasBg)

                detailContentView
                    .clipShape(RoundedRectangle(cornerRadius: 24, style: .continuous))
            }
            .padding(.top, 12)
            .padding(.bottom, 12)
            .padding(.trailing, 12)
        }
        .background(EloquentTheme.windowWhite)
        .preferredColorScheme(.light)
        .frame(minWidth: 980, minHeight: 660)
        .confirmationDialog(
            "Delete this prompt from history?",
            isPresented: Binding(
                get: { appState.pendingDeleteRecordId != nil },
                set: { if !$0 { appState.pendingDeleteRecordId = nil } }
            ),
            titleVisibility: .visible
        ) {
            Button("Delete", role: .destructive) {
                if let id = appState.pendingDeleteRecordId {
                    appState.deleteHistoryRecord(id)
                    appState.pendingDeleteRecordId = nil
                }
            }
            Button("Cancel", role: .cancel) {
                appState.pendingDeleteRecordId = nil
            }
        } message: {
            Text("This action cannot be undone.")
        }
        .onAppear {
            appState.editingMode = appState.selectedMode
            appState.draftInstructionText = appState.instruction(for: appState.selectedMode)
            audioService.refreshPermissionStatus()
            accessibilityBridge.refreshTrustStatus()
        }
    }

    // MARK: - Left Sidebar (Google AI Edge Eloquent Style)
    private var sidebarView: some View {
        VStack(alignment: .leading, spacing: 0) {
            // Top Brand Header: [App Icon] + Svaram Wordmark
            HStack(spacing: 11) {
                appIconView

                Text("Svaram")
                    .font(.system(size: 24, weight: .bold, design: .rounded))
                    .foregroundStyle(EloquentTheme.textPrimary)
            }
            .padding(.horizontal, 22)
            .padding(.top, 24)
            .padding(.bottom, 22)

            // Navigation Pill Items
            VStack(alignment: .leading, spacing: 6) {
                ForEach(HubTab.allCases) { tab in
                    let isSelected = (appState.selectedTab == tab)
                    Button {
                        appState.selectedTab = tab
                    } label: {
                        HStack(spacing: 14) {
                            Image(systemName: tab.icon)
                                .font(.system(size: 15, weight: isSelected ? .semibold : .medium))
                                .foregroundStyle(isSelected ? EloquentTheme.sidebarActiveText : EloquentTheme.sidebarInactiveText)
                                .frame(width: 20)

                            Text(tab.rawValue)
                                .font(.system(size: 14, weight: isSelected ? .semibold : .medium))
                                .foregroundStyle(isSelected ? EloquentTheme.sidebarActiveText : EloquentTheme.sidebarInactiveText)

                            Spacer()

                            if tab == .settings && appState.apiKey.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
                                Circle()
                                    .fill(Color.orange)
                                    .frame(width: 7, height: 7)
                            }
                        }
                        .padding(.horizontal, 18)
                        .frame(height: 44)
                        .background(
                            Capsule()
                                .fill(isSelected ? EloquentTheme.sidebarActivePill : Color.clear)
                        )
                    }
                    .buttonStyle(.plain)
                }
            }
            .padding(.horizontal, 14)

            Spacer()

            // Live Today Usage & Billing Estimator Card or Active Hotkey Guidance Footer (Bottom-Left)
            if appState.showDailyStatistics {
                sidebarUsageCard
                    .padding(.horizontal, 14)
                    .padding(.bottom, 16)
            } else {
                sidebarShortcutFooter
                    .padding(.horizontal, 14)
                    .padding(.bottom, 16)
            }
        }
    }

    // MARK: - App Icon View
    private var appIconView: some View {
        Group {
            if let img = NSImage(named: "AppIcon") ?? NSImage(named: NSImage.applicationIconName), img.isValid {
                Image(nsImage: img)
                    .resizable()
            } else if let path = Bundle.main.path(forResource: "AppIcon", ofType: "png") ?? Bundle.main.path(forResource: "AppIcon", ofType: "icns"),
                      let img = NSImage(contentsOfFile: path) {
                Image(nsImage: img)
                    .resizable()
            } else if let img = NSImage(contentsOfFile: "assets/icons/svaram-icon-1024.png") ?? NSImage(contentsOfFile: "/Applications/Svaram.app/Contents/Resources/AppIcon.icns") {
                Image(nsImage: img)
                    .resizable()
            } else {
                // Architectural obsidian squircle fallback with 5-bar waveform & amber resonant accent
                RoundedRectangle(cornerRadius: 8, style: .continuous)
                    .fill(
                        LinearGradient(
                            colors: [Color(red: 0.11, green: 0.12, blue: 0.15), Color(red: 0.05, green: 0.05, blue: 0.07)],
                            startPoint: .topLeading,
                            endPoint: .bottomTrailing
                        )
                    )
                    .overlay(
                        HStack(spacing: 2) {
                            RoundedRectangle(cornerRadius: 1).fill(Color.white.opacity(0.85)).frame(width: 2.2, height: 9)
                            RoundedRectangle(cornerRadius: 1).fill(Color.white.opacity(0.95)).frame(width: 2.2, height: 15)
                            RoundedRectangle(cornerRadius: 1).fill(Color(red: 0.96, green: 0.62, blue: 0.04)).frame(width: 2.2, height: 18) // Amber resonant accent
                            RoundedRectangle(cornerRadius: 1).fill(Color.white.opacity(0.95)).frame(width: 2.2, height: 12)
                            RoundedRectangle(cornerRadius: 1).fill(Color.white.opacity(0.85)).frame(width: 2.2, height: 7)
                        }
                    )
            }
        }
        .aspectRatio(contentMode: .fit)
        .frame(width: 32, height: 32)
        .clipShape(RoundedRectangle(cornerRadius: 7.5, style: .continuous))
        .shadow(color: Color.black.opacity(0.14), radius: 2.5, x: 0, y: 1.5)
    }

    // MARK: - Live Today Speech Metrics Card (Calendar Day: 12:00 AM - 11:59 PM)
    private var sidebarUsageCard: some View {
        let usage = appState.todayUsage
        let curr = appState.selectedCurrency
        let rate = appState.usdToInrRate

        return Button {
            appState.navigateToUsageSettings()
        } label: {
            VStack(alignment: .leading, spacing: 8) {
                // Header: live indicator + label + Today currency tag
                HStack(spacing: 6) {
                    Circle()
                        .fill(Color(red: 0.12, green: 0.70, blue: 0.35))
                        .frame(width: 7, height: 7)

                    Text("Today's Speech")
                        .font(.system(size: 11.5, weight: .bold))
                        .foregroundStyle(EloquentTheme.textPrimary)

                    Spacer()

                    Text("Today • \(curr.symbol)")
                        .font(.system(size: 9.5, weight: .bold, design: .rounded))
                        .foregroundStyle(EloquentTheme.textSecondary)
                        .padding(.horizontal, 5)
                        .padding(.vertical, 1.5)
                        .background(EloquentTheme.canvasBg, in: Capsule())
                }

                // Cost Hero & Speech Duration
                HStack(alignment: .firstTextBaseline, spacing: 4) {
                    Text(usage.formattedCost(currency: curr, usdToInrRate: rate))
                        .font(.system(size: 19, weight: .bold, design: .rounded))
                        .foregroundStyle(EloquentTheme.textPrimary)

                    Text("est.")
                        .font(.system(size: 10.5, weight: .medium))
                        .foregroundStyle(EloquentTheme.textSecondary)

                    Spacer()

                    Text(usage.formattedDuration)
                        .font(.system(size: 11.5, weight: .semibold, design: .monospaced))
                        .foregroundStyle(EloquentTheme.googleBlue)
                }

                // Words Spoken & Speaking Pace (WPM)
                HStack(spacing: 6) {
                    HStack(spacing: 3.5) {
                        Image(systemName: "text.quote")
                            .font(.system(size: 9.5, weight: .semibold))
                            .foregroundStyle(EloquentTheme.googleBlue)
                        Text(usage.formattedWords)
                            .font(.system(size: 11, weight: .semibold))
                            .foregroundStyle(EloquentTheme.textPrimary)
                    }

                    Spacer()

                    HStack(spacing: 3) {
                        Image(systemName: "gauge.with.needle.fill")
                            .font(.system(size: 8.5))
                            .foregroundStyle(Color(red: 0.10, green: 0.55, blue: 0.30))
                        Text(usage.formattedWPM)
                            .font(.system(size: 10, weight: .bold, design: .rounded))
                            .foregroundStyle(Color(red: 0.10, green: 0.55, blue: 0.30))
                    }
                    .padding(.horizontal, 6)
                    .padding(.vertical, 2)
                    .background(Color(red: 0.88, green: 0.96, blue: 0.90), in: Capsule())
                }
            }
            .padding(11)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(
                RoundedRectangle(cornerRadius: 13, style: .continuous)
                    .fill(EloquentTheme.canvasBg.opacity(0.85))
            )
            .overlay(
                RoundedRectangle(cornerRadius: 13, style: .continuous)
                    .strokeBorder(EloquentTheme.pillBorder.opacity(0.7), lineWidth: 0.9)
            )
        }
        .buttonStyle(.plain)
        .help("Live speech stats for today (12:00 AM – 11:59 PM): \(usage.preciseWordsFormatted), \(usage.formattedWPM) pace, \(usage.formattedDuration) audio, estimated \(usage.formattedCost(currency: curr, usdToInrRate: rate)). Click to view all-time breakdown in Settings.")
    }

    // MARK: - Sidebar Active Hotkey Guidance Footer (Shown when showDailyStatistics is false)
    private var sidebarShortcutFooter: some View {
        Button {
            appState.navigateToShortcutSettings()
        } label: {
            VStack(alignment: .leading, spacing: 8) {
                HStack(spacing: 6) {
                    Image(systemName: "mic.fill")
                        .font(.system(size: 11, weight: .semibold))
                        .foregroundStyle(EloquentTheme.googleBlue)

                    Text("Quick Dictation")
                        .font(.system(size: 11.5, weight: .bold))
                        .foregroundStyle(EloquentTheme.textPrimary)

                    Spacer()

                    Image(systemName: "gearshape")
                        .font(.system(size: 10))
                        .foregroundStyle(EloquentTheme.textSecondary.opacity(0.6))
                }

                HStack(spacing: 5) {
                    Text("Press")
                        .font(.system(size: 11))
                        .foregroundStyle(EloquentTheme.textSecondary)

                    Text(appState.selectedHotkey.displayName)
                        .font(.system(size: 10.5, weight: .semibold, design: .rounded))
                        .foregroundStyle(EloquentTheme.textPrimary)
                        .padding(.horizontal, 5)
                        .padding(.vertical, 2)
                        .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 5))

                    Text("to speak")
                        .font(.system(size: 11))
                        .foregroundStyle(EloquentTheme.textSecondary)
                }
            }
            .padding(11)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(
                RoundedRectangle(cornerRadius: 13, style: .continuous)
                    .fill(EloquentTheme.canvasBg.opacity(0.85))
            )
            .overlay(
                RoundedRectangle(cornerRadius: 13, style: .continuous)
                    .strokeBorder(EloquentTheme.pillBorder.opacity(0.7), lineWidth: 0.9)
            )
        }
        .buttonStyle(.plain)
        .help("Press \(appState.selectedHotkey.displayName) anywhere on your Mac to start speaking with Svaram.")
    }

    // MARK: - Currency Selector Component
    private var currencySelectorView: some View {
        HStack(spacing: 3) {
            ForEach(UsageCurrency.allCases) { curr in
                currencyButton(curr)
            }
        }
        .padding(3)
        .background(EloquentTheme.canvasBg, in: Capsule())
    }

    private func currencyButton(_ curr: UsageCurrency) -> some View {
        let isSel = (appState.selectedCurrency == curr)
        let fontWeight: Font.Weight = isSel ? .bold : .medium
        let fgColor = isSel ? Color.white : EloquentTheme.textPrimary
        let bgColor = isSel ? Color(red: 0.07, green: 0.07, blue: 0.07) : Color.clear

        return Button {
            withAnimation(.easeInOut(duration: 0.15)) {
                appState.selectedCurrency = curr
            }
        } label: {
            Text(curr.displayName)
                .font(.system(size: 11.5, weight: fontWeight))
                .foregroundStyle(fgColor)
                .padding(.horizontal, 10)
                .padding(.vertical, 4.5)
                .background(Capsule().fill(bgColor))
        }
        .buttonStyle(.plain)
    }

    // MARK: - Detail Router
    @ViewBuilder
    private var detailContentView: some View {
        switch appState.selectedTab {
        case .record:
            recordTabView
        case .history:
            historyTabView
        case .dictionaries:
            dictionariesTabView
        case .settings:
            settingsTabView
        case .howItWorks:
            howItWorksTabView
        }
    }

    // MARK: - 1. History Tab (Exact Google AI Edge Eloquent Layout)
    private var historyTabView: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                // Title
                HStack {
                    Text("Dictation History")
                        .font(.system(size: 28, weight: .regular))
                        .foregroundStyle(EloquentTheme.textPrimary)
                    Spacer()

                    if audioService.isRecording {
                        HStack(spacing: 8) {
                            Button {
                                appState.finishVoiceSession()
                            } label: {
                                HStack(spacing: 6) {
                                    Image(systemName: "checkmark.circle.fill")
                                    Text("Done Speaking")
                                        .font(.system(size: 12.5, weight: .semibold))
                                }
                                .foregroundStyle(.white)
                                .padding(.horizontal, 14)
                                .padding(.vertical, 8)
                                .background(Capsule().fill(EloquentTheme.googleBlue))
                            }
                            .buttonStyle(.plain)

                            Button {
                                appState.cancelVoiceSession()
                            } label: {
                                HStack(spacing: 5) {
                                    Image(systemName: "xmark")
                                    Text("Close")
                                        .font(.system(size: 12.5, weight: .semibold))
                                }
                                .foregroundStyle(EloquentTheme.textPrimary)
                                .padding(.horizontal, 12)
                                .padding(.vertical, 8)
                                .background(Capsule().fill(Color.white))
                                .overlay(Capsule().strokeBorder(EloquentTheme.pillBorder, lineWidth: 1))
                            }
                            .buttonStyle(.plain)
                        }
                    }
                }

                // Pill Search Bar (Matches Eloquent screenshot)
                HStack(spacing: 12) {
                    Image(systemName: "magnifyingglass")
                        .font(.system(size: 15, weight: .semibold))
                        .foregroundStyle(EloquentTheme.textPrimary)

                    TextField("Search for a previous dictation...", text: $appState.historySearchQuery)
                        .textFieldStyle(.plain)
                        .font(.system(size: 14.5))
                        .foregroundStyle(EloquentTheme.textPrimary)

                    if !appState.historySearchQuery.isEmpty {
                        Button {
                            appState.historySearchQuery = ""
                        } label: {
                            Image(systemName: "xmark")
                                .font(.system(size: 14, weight: .semibold))
                                .foregroundStyle(EloquentTheme.textPrimary)
                        }
                        .buttonStyle(.plain)
                    }
                }
                .padding(.horizontal, 18)
                .frame(height: 46)
                .background(
                    Capsule()
                        .fill(Color.white)
                )

                // Grouped History Cards by Date
                let records = appState.filteredHistory
                if records.isEmpty {
                    VStack(spacing: 12) {
                        Image(systemName: "waveform.and.mic")
                            .font(.system(size: 40))
                            .foregroundStyle(EloquentTheme.textSecondary)
                        Text("No dictations found")
                            .font(.system(size: 16, weight: .semibold))
                            .foregroundStyle(EloquentTheme.textPrimary)
                        Text("Press \(appState.selectedHotkey.displayName) anywhere on your Mac to record your voice and paste directly into your active text box.")
                            .font(.system(size: 13.5))
                            .foregroundStyle(EloquentTheme.textSecondary)
                    }
                    .frame(maxWidth: .infinity)
                    .padding(.vertical, 60)
                } else {
                    ForEach(groupedHistorySections(records), id: \.dateHeader) { section in
                        VStack(alignment: .leading, spacing: 14) {
                            Text(section.dateHeader)
                                .font(.system(size: 15, weight: .bold))
                                .foregroundStyle(EloquentTheme.textPrimary)
                                .padding(.top, 4)

                            ForEach(section.items) { record in
                                EloquentHistoryCard(
                                    record: record,
                                    currency: appState.selectedCurrency,
                                    usdToInrRate: appState.usdToInrRate,
                                    isTransforming: appState.isTransformingRecord(record.id),
                                    isEnhancing: appState.enhancingRecordId == record.id,
                                    isCopied: appState.copiedRecordId == record.id,
                                    onCopy: { appState.copyRecord(record) },
                                    onReRecord: { appState.toggleEnhancePrompt(for: record.id) },
                                    onDelete: { appState.pendingDeleteRecordId = record.id },
                                    onToggleOriginal: { appState.toggleShowOriginal(for: record.id) },
                                    onSelectMode: { mode in
                                        appState.selectOrGenerateVariant(for: record.id, mode: mode)
                                    }
                                )
                            }
                        }
                    }
                }
            }
            .padding(32)
        }
    }

    // MARK: - 2. Record Tab (Voice Studio & Quick Prompt Builder)
    private var recordTabView: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                Text("Record & Structure")
                    .font(.system(size: 28, weight: .regular))
                    .foregroundStyle(EloquentTheme.textPrimary)

                // Main Recording Studio Card
                VStack(spacing: 18) {
                    // Active Shortcut Indicator (No model ID shown here)
                    HStack {
                        HStack(spacing: 6) {
                            Image(systemName: "keyboard")
                                .foregroundStyle(EloquentTheme.googleBlue)
                            Text("Shortcut: \(appState.selectedHotkey.displayName)")
                                .font(.system(size: 13, weight: .semibold))
                                .foregroundStyle(EloquentTheme.textPrimary)
                        }
                        .padding(.horizontal, 12)
                        .padding(.vertical, 6)
                        .background(EloquentTheme.badgeCardBg, in: Capsule())

                        Spacer()

                        if audioService.isRecording {
                            Button {
                                appState.cancelVoiceSession()
                            } label: {
                                HStack(spacing: 4) {
                                    Image(systemName: "xmark")
                                        .font(.system(size: 11, weight: .bold))
                                    Text("Close")
                                        .font(.system(size: 12, weight: .semibold))
                                }
                                .foregroundStyle(EloquentTheme.textPrimary)
                                .padding(.horizontal, 12)
                                .padding(.vertical, 6)
                                .background(EloquentTheme.canvasBg, in: Capsule())
                            }
                            .buttonStyle(.plain)
                        }
                    }

                    // Central Mic Button & Live Waveform
                    VStack(spacing: 14) {
                        Button {
                            appState.toggleVoiceSessionFromUI()
                        } label: {
                            ZStack {
                                Circle()
                                    .fill(
                                        audioService.isRecording
                                            ? Color.red.opacity(0.14)
                                            : EloquentTheme.sidebarActivePill.opacity(0.65)
                                    )
                                    .frame(width: 92, height: 92)

                                Circle()
                                    .fill(audioService.isRecording ? Color.red : EloquentTheme.googleBlue)
                                    .frame(width: 68, height: 68)
                                    .shadow(color: (audioService.isRecording ? Color.red : EloquentTheme.googleBlue).opacity(0.3), radius: 10, x: 0, y: 4)

                                Image(systemName: audioService.isRecording ? "stop.fill" : "mic.fill")
                                    .font(.system(size: 26, weight: .semibold))
                                    .foregroundStyle(.white)
                            }
                        }
                        .buttonStyle(.plain)

                        if audioService.isRecording {
                            HStack(alignment: .center, spacing: 4) {
                                ForEach(Array(audioService.waveformLevels.enumerated()), id: \.offset) { _, lvl in
                                    RoundedRectangle(cornerRadius: 2)
                                        .fill(EloquentTheme.googleBlue)
                                        .frame(width: 4, height: max(6, lvl * 34))
                                }
                            }
                            .frame(height: 36)

                            HStack(spacing: 10) {
                                Button {
                                    appState.finishVoiceSession()
                                } label: {
                                    HStack(spacing: 6) {
                                        Image(systemName: "checkmark.circle.fill")
                                        Text("Done Speaking & Paste")
                                            .font(.system(size: 13, weight: .semibold))
                                    }
                                    .foregroundStyle(.white)
                                    .padding(.horizontal, 16)
                                    .padding(.vertical, 8)
                                    .background(Capsule().fill(EloquentTheme.googleBlue))
                                }
                                .buttonStyle(.plain)

                                Button {
                                    appState.cancelVoiceSession()
                                } label: {
                                    HStack(spacing: 5) {
                                        Image(systemName: "xmark.circle.fill")
                                        Text("Close / Cancel")
                                            .font(.system(size: 13, weight: .semibold))
                                    }
                                    .foregroundStyle(EloquentTheme.textPrimary)
                                    .padding(.horizontal, 14)
                                    .padding(.vertical, 8)
                                    .background(Capsule().fill(EloquentTheme.canvasBg))
                                }
                                .buttonStyle(.plain)
                            }
                        } else {
                            Text("Press \(appState.selectedHotkey.displayName) anywhere on your Mac, or click the mic above")
                                .font(.system(size: 14, weight: .medium))
                                .foregroundStyle(EloquentTheme.textPrimary)

                            Text("Your spoken words are structured and automatically pasted into your active text box.")
                                .font(.system(size: 12.5))
                                .foregroundStyle(EloquentTheme.textSecondary)
                        }
                    }
                    .padding(.vertical, 8)

                    Divider()

                    // Default Style Selector Pills (Same Eloquent Pill Style)
                    VStack(alignment: .leading, spacing: 10) {
                        Text("Default Output Style When You Speak:")
                            .font(.system(size: 12.5, weight: .semibold))
                            .foregroundStyle(EloquentTheme.textSecondary)

                        ScrollView(.horizontal, showsIndicators: false) {
                            HStack(spacing: 8) {
                                ForEach(OutputMode.allCases) { mode in
                                    let isSelected = (appState.selectedMode == mode)
                                    Button {
                                        appState.selectedMode = mode
                                    } label: {
                                        HStack(spacing: 6) {
                                            Image(systemName: mode.iconName)
                                                .font(.system(size: 11.5, weight: .semibold))
                                            Text(mode.title)
                                                .font(.system(size: 13, weight: .medium))
                                        }
                                        .foregroundStyle(isSelected ? Color.white : EloquentTheme.textPrimary)
                                        .padding(.horizontal, 16)
                                        .padding(.vertical, 7)
                                        .background(
                                            Capsule()
                                                .fill(isSelected ? Color(red: 0.07, green: 0.07, blue: 0.07) : Color.white)
                                        )
                                        .overlay(
                                            Capsule()
                                                .strokeBorder(isSelected ? Color.clear : EloquentTheme.pillBorder, lineWidth: 1)
                                        )
                                    }
                                    .buttonStyle(.plain)
                                }
                            }
                        }

                        Text(appState.selectedMode.summary)
                            .font(.system(size: 12.5))
                            .foregroundStyle(EloquentTheme.textSecondary)
                    }
                    .frame(maxWidth: .infinity, alignment: .leading)
                }
                .padding(24)
                .background(Color.white, in: RoundedRectangle(cornerRadius: 16, style: .continuous))

                // Quick Text-to-Structured-Prompt Box
                VStack(alignment: .leading, spacing: 12) {
                    HStack {
                        Text("Or Type / Paste Rough Thoughts to Structure")
                            .font(.system(size: 14, weight: .semibold))
                            .foregroundStyle(EloquentTheme.textPrimary)
                        Spacer()
                        Button {
                            appState.createCardFromQuickText()
                        } label: {
                            HStack(spacing: 6) {
                                if appState.isQuickTransforming {
                                    ProgressView()
                                        .controlSize(.small)
                                } else {
                                    Image(systemName: "sparkles")
                                }
                                Text("Structure as \(appState.selectedMode.title)")
                                    .font(.system(size: 12.5, weight: .semibold))
                            }
                            .foregroundStyle(.white)
                            .padding(.horizontal, 14)
                            .padding(.vertical, 7)
                            .background(Capsule().fill(Color(red: 0.07, green: 0.07, blue: 0.07)))
                        }
                        .buttonStyle(.plain)
                        .disabled(appState.isQuickTransforming)
                    }

                    TextField("Type messy notes here to test Svaram's Gemini structuring without speaking...", text: $appState.quickComposeText)
                        .textFieldStyle(.plain)
                        .font(.system(size: 14))
                        .padding(12)
                        .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 10))
                        .onSubmit {
                            appState.createCardFromQuickText()
                        }
                }
                .padding(20)
                .background(Color.white, in: RoundedRectangle(cornerRadius: 16, style: .continuous))

                // Latest Result Card Preview
                if let latest = appState.history.first {
                    VStack(alignment: .leading, spacing: 10) {
                        Text("Latest Dictation")
                            .font(.system(size: 15, weight: .bold))
                            .foregroundStyle(EloquentTheme.textPrimary)

                        EloquentHistoryCard(
                            record: latest,
                            currency: appState.selectedCurrency,
                            usdToInrRate: appState.usdToInrRate,
                            isTransforming: appState.isTransformingRecord(latest.id),
                            isEnhancing: appState.enhancingRecordId == latest.id,
                            isCopied: appState.copiedRecordId == latest.id,
                            onCopy: { appState.copyRecord(latest) },
                            onReRecord: { appState.toggleEnhancePrompt(for: latest.id) },
                            onDelete: { appState.pendingDeleteRecordId = latest.id },
                            onToggleOriginal: { appState.toggleShowOriginal(for: latest.id) },
                            onSelectMode: { mode in
                                appState.selectOrGenerateVariant(for: latest.id, mode: mode)
                            }
                        )
                    }
                }
            }
            .padding(32)
        }
    }

    // MARK: - 3. Dictionaries Tab
    private var dictionariesTabView: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                Text("Dictionaries")
                    .font(.system(size: 28, weight: .regular))
                    .foregroundStyle(EloquentTheme.textPrimary)

                Text("Add names, technical terms, project codenames, and domain vocabulary so Svaram always spells them accurately.")
                    .font(.system(size: 14))
                    .foregroundStyle(EloquentTheme.textSecondary)

                // Add Word Bar
                HStack(spacing: 12) {
                    Image(systemName: "plus.circle.fill")
                        .font(.system(size: 16))
                        .foregroundStyle(EloquentTheme.googleBlue)

                    TextField("Add a custom word, name, or technical term...", text: $appState.newDictionaryWord)
                        .textFieldStyle(.plain)
                        .font(.system(size: 14.5))
                        .foregroundStyle(EloquentTheme.textPrimary)
                        .onSubmit {
                            addDictionaryWord()
                        }

                    Button {
                        addDictionaryWord()
                    } label: {
                        Text("Add")
                            .font(.system(size: 13, weight: .semibold))
                            .foregroundStyle(.white)
                            .padding(.horizontal, 16)
                            .padding(.vertical, 7)
                            .background(Capsule().fill(Color(red: 0.07, green: 0.07, blue: 0.07)))
                    }
                    .buttonStyle(.plain)
                }
                .padding(.horizontal, 18)
                .frame(height: 48)
                .background(Capsule().fill(Color.white))

                // Terms Card
                VStack(alignment: .leading, spacing: 0) {
                    ForEach(Array(appState.dictionaryTerms.enumerated()), id: \.element) { idx, term in
                        HStack {
                            Text(term)
                                .font(.system(size: 14.5, weight: .semibold))
                                .foregroundStyle(EloquentTheme.textPrimary)
                            Spacer()
                            Button {
                                appState.removeDictionaryTerm(term)
                            } label: {
                                Image(systemName: "trash")
                                    .font(.system(size: 14))
                                    .foregroundStyle(EloquentTheme.textSecondary)
                            }
                            .buttonStyle(.plain)
                        }
                        .padding(.horizontal, 20)
                        .padding(.vertical, 14)

                        if idx < appState.dictionaryTerms.count - 1 {
                            Divider()
                                .padding(.horizontal, 20)
                        }
                    }
                }
                .background(Color.white, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
            }
            .padding(32)
        }
    }

    private func addDictionaryWord() {
        let raw = appState.newDictionaryWord
        if appState.addDictionaryTerm(raw)
            || AppState.isBlacklistedTerm(raw)
            || raw.localizedCaseInsensitiveContains("gemini 3.8 flash") {
            appState.newDictionaryWord = ""
        }
    }

    // MARK: - 4. Settings Tab (API Key, Gemini Models, Shortcuts, Permissions)
    private var settingsTabView: some View {
        ScrollViewReader { proxy in
            ScrollView {
                VStack(alignment: .leading, spacing: 20) {
                    Text("Settings")
                        .font(.system(size: 28, weight: .regular))
                        .foregroundStyle(EloquentTheme.textPrimary)

                // 1. Gemini API Key Card
                VStack(alignment: .leading, spacing: 14) {
                    HStack {
                        Text("Gemini API Key (No Login Required)")
                            .font(.system(size: 16, weight: .bold))
                            .foregroundStyle(EloquentTheme.textPrimary)
                        Spacer()
                        Link("Get API Key from Google AI Studio ↗", destination: URL(string: "https://aistudio.google.com/app/apikey")!)
                            .font(.system(size: 12.5, weight: .semibold))
                            .foregroundStyle(EloquentTheme.googleBlue)
                    }

                    Text("Your API key is stored locally on your MacBook and connects directly to Google's Gemini API.")
                        .font(.system(size: 13))
                        .foregroundStyle(EloquentTheme.textSecondary)

                    if appState.isApiKeySaved {
                        HStack(spacing: 12) {
                            Image(systemName: "lock.shield.fill")
                                .font(.system(size: 16, weight: .semibold))
                                .foregroundStyle(.green)

                            VStack(alignment: .leading, spacing: 2) {
                                Text("API Key Saved & Active")
                                    .font(.system(size: 13.5, weight: .semibold))
                                    .foregroundStyle(EloquentTheme.textPrimary)
                                Text("••••••••••••••••••••••••••••••••")
                                    .font(.system(size: 12, design: .monospaced))
                                    .foregroundStyle(EloquentTheme.textSecondary)
                            }

                            Spacer()

                            Button {
                                appState.replaceApiKey()
                            } label: {
                                HStack(spacing: 5) {
                                    Image(systemName: "arrow.triangle.2.circlepath")
                                        .font(.system(size: 12, weight: .medium))
                                    Text("Replace Key")
                                        .font(.system(size: 12.5, weight: .semibold))
                                }
                                .foregroundStyle(EloquentTheme.textPrimary)
                                .padding(.horizontal, 14)
                                .frame(height: 36)
                                .background(EloquentTheme.canvasBg, in: Capsule())
                            }
                            .buttonStyle(.plain)
                        }
                        .padding(.horizontal, 16)
                        .padding(.vertical, 12)
                        .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 12))
                    } else {
                        HStack(spacing: 10) {
                            SecureField("Paste AIzaSy... Gemini API key", text: $appState.apiKey)
                                .textFieldStyle(.plain)
                                .font(.system(size: 13.5, design: .monospaced))
                                .padding(.horizontal, 14)
                                .frame(height: 40)
                                .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 10))

                            Button {
                                pasteApiKeyFromClipboard()
                            } label: {
                                HStack(spacing: 5) {
                                    Image(systemName: "doc.on.clipboard")
                                        .font(.system(size: 13, weight: .medium))
                                    Text("Paste")
                                        .font(.system(size: 12.5, weight: .semibold))
                                }
                                .foregroundStyle(EloquentTheme.textPrimary)
                                .padding(.horizontal, 12)
                                .frame(height: 40)
                                .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 10))
                            }
                            .buttonStyle(.plain)
                            .help("Paste API Key from Clipboard (⌘V)")

                            Button {
                                appState.verifyAndSaveApiKey()
                            } label: {
                                HStack(spacing: 6) {
                                    if appState.apiKeyVerificationState == .verifying {
                                        ProgressView().controlSize(.small)
                                    }
                                    Text("Save & Verify")
                                        .font(.system(size: 13, weight: .semibold))
                                }
                                .foregroundStyle(.white)
                                .padding(.horizontal, 18)
                                .frame(height: 40)
                                .background(Capsule().fill(Color(red: 0.07, green: 0.07, blue: 0.07)))
                            }
                            .buttonStyle(.plain)
                        }
                    }

                    switch appState.apiKeyVerificationState {
                    case .idle:
                        EmptyView()
                    case .verifying:
                        Text("Verifying API key with Google Gemini API...")
                            .font(.system(size: 12.5))
                            .foregroundStyle(EloquentTheme.textSecondary)
                    case .valid(let count):
                        HStack(spacing: 6) {
                            Image(systemName: "checkmark.circle.fill")
                                .foregroundStyle(.green)
                            Text("Verified! Connected to Gemini API (\(count) models available).")
                                .font(.system(size: 12.5, weight: .semibold))
                                .foregroundStyle(.green)
                        }
                    case .invalid(let err):
                        HStack(spacing: 6) {
                            Image(systemName: "exclamationmark.triangle.fill")
                                .foregroundStyle(.red)
                            Text(err)
                                .font(.system(size: 12.5, weight: .medium))
                                .foregroundStyle(.red)
                        }
                    }
                }
                .padding(22)
                .background(Color.white, in: RoundedRectangle(cornerRadius: 16, style: .continuous))

                // 2. Gemini AI Engine Pipeline (Single-Model Pipeline)
                VStack(alignment: .leading, spacing: 14) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("AI Engine")
                            .font(.system(size: 16, weight: .bold))
                            .foregroundStyle(EloquentTheme.textPrimary)
                        Text("Instant speech transcription and intelligent contextual formatting")
                            .font(.system(size: 12.5))
                            .foregroundStyle(EloquentTheme.textSecondary)
                    }

                    HStack(spacing: 12) {
                        HStack(spacing: 10) {
                            Circle()
                                .fill(Color(red: 0.55, green: 0.20, blue: 0.85).opacity(0.12))
                                .frame(width: 32, height: 32)
                                .overlay(
                                    Image(systemName: "sparkles")
                                        .font(.system(size: 14, weight: .semibold))
                                        .foregroundStyle(Color(red: 0.55, green: 0.20, blue: 0.85))
                                )

                            VStack(alignment: .leading, spacing: 2) {
                                Text("Speech & Smart Polishing")
                                    .font(.system(size: 11, weight: .medium))
                                    .foregroundStyle(EloquentTheme.textSecondary)
                                Text("Gemini 3.5 Flash-Lite")
                                    .font(.system(size: 13, weight: .bold))
                                    .foregroundStyle(EloquentTheme.textPrimary)
                            }
                        }
                        .padding(.horizontal, 14)
                        .padding(.vertical, 10)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 11))
                    }
                }
                .padding(20)
                .background(Color.white, in: RoundedRectangle(cornerRadius: 16, style: .continuous))

                // 3. Usage & Billing Estimator Card (Lifetime Stats, Currency Selection & Reset)
                VStack(alignment: .leading, spacing: 14) {
                    HStack(alignment: .top) {
                        VStack(alignment: .leading, spacing: 2) {
                            Text("Usage & Cost Estimator")
                                .font(.system(size: 16, weight: .bold))
                                .foregroundStyle(EloquentTheme.textPrimary)
                            Text("Estimated dictation usage and speech metrics")
                                .font(.system(size: 12.5))
                                .foregroundStyle(EloquentTheme.textSecondary)
                        }
                        Spacer()

                        // Currency Selector (INR / USD)
                        currencySelectorView

                        // Reset Usage Button
                        Button {
                            appState.resetUsage()
                        } label: {
                            HStack(spacing: 4) {
                                Image(systemName: "arrow.counterclockwise")
                                    .font(.system(size: 11))
                                Text("Reset")
                                    .font(.system(size: 11.5, weight: .semibold))
                            }
                            .foregroundStyle(Color.red)
                            .padding(.horizontal, 10)
                            .padding(.vertical, 5)
                            .background(Color.red.opacity(0.08), in: Capsule())
                        }
                        .buttonStyle(.plain)
                        .help("Clears all recorded usage statistics and resets billing counters to zero")
                    }

                    // Live Exchange Rate Indicator (shown when INR is selected)
                    if appState.selectedCurrency == .inr {
                        HStack(spacing: 6) {
                            Text(String(format: "1 USD ≈ ₹%.2f INR", appState.usdToInrRate))
                                .font(.system(size: 11, weight: .medium, design: .monospaced))
                                .foregroundStyle(EloquentTheme.textSecondary)

                            Button {
                                appState.refreshExchangeRate(force: true)
                            } label: {
                                if appState.isFetchingExchangeRate {
                                    ProgressView()
                                        .controlSize(.mini)
                                        .scaleEffect(0.6)
                                } else {
                                    Image(systemName: "arrow.triangle.2.circlepath")
                                        .font(.system(size: 10))
                                        .foregroundStyle(EloquentTheme.textSecondary)
                                }
                            }
                            .buttonStyle(.plain)
                            .disabled(appState.isFetchingExchangeRate)
                            .help("Refresh real-time USD to INR exchange rate")

                            if let status = appState.exchangeRateFetchStatus {
                                Text("• \(status)")
                                    .font(.system(size: 10.5))
                                    .foregroundStyle(EloquentTheme.textSecondary.opacity(0.8))
                            }

                            Spacer()
                        }
                        .padding(.top, -2)
                    }

                    let tot = appState.totalUsage
                    let today = appState.todayUsage
                    let curr = appState.selectedCurrency
                    let rate = appState.usdToInrRate

                    // 3 Metric Cards Grid
                    HStack(spacing: 12) {
                        // Card 1: Today Estimated Cost
                        VStack(alignment: .leading, spacing: 4) {
                            Text("Today (\(curr.code))")
                                .font(.system(size: 11, weight: .medium))
                                .foregroundStyle(EloquentTheme.textSecondary)
                            Text(today.formattedCost(currency: curr, usdToInrRate: rate))
                                .font(.system(size: 20, weight: .bold, design: .rounded))
                                .foregroundStyle(EloquentTheme.textPrimary)
                            Text("\(today.formattedDuration) • \(today.sessionCount) sessions today")
                                .font(.system(size: 11))
                                .foregroundStyle(EloquentTheme.textSecondary)
                        }
                        .padding(14)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 12))

                        // Card 2: All-Time Cost
                        VStack(alignment: .leading, spacing: 4) {
                            Text("All-Time Total (\(curr.code))")
                                .font(.system(size: 11, weight: .medium))
                                .foregroundStyle(EloquentTheme.textSecondary)
                            Text(tot.formattedCost(currency: curr, usdToInrRate: rate))
                                .font(.system(size: 20, weight: .bold, design: .rounded))
                                .foregroundStyle(EloquentTheme.textPrimary)
                            Text("\(tot.formattedDuration) • \(tot.sessionCount) sessions")
                                .font(.system(size: 11))
                                .foregroundStyle(EloquentTheme.textSecondary)
                        }
                        .padding(14)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 12))

                        // Card 3: Words Spoken & Pace
                        VStack(alignment: .leading, spacing: 4) {
                            Text("Words Spoken & Pace")
                                .font(.system(size: 11, weight: .medium))
                                .foregroundStyle(EloquentTheme.textSecondary)
                            Text(tot.formattedWords)
                                .font(.system(size: 20, weight: .bold, design: .rounded))
                                .foregroundStyle(EloquentTheme.textPrimary)
                            Text("\(tot.formattedWPM) pace • \(tot.sessionCount) sessions")
                                .font(.system(size: 11))
                                .foregroundStyle(EloquentTheme.textSecondary)
                        }
                        .padding(14)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 12))
                    }

                    Divider()
                        .foregroundStyle(EloquentTheme.pillBorder.opacity(0.5))

                    Toggle(isOn: $appState.showDailyStatistics) {
                        VStack(alignment: .leading, spacing: 2) {
                            Text("Show Today's Usage in Sidebar")
                                .font(.system(size: 13, weight: .semibold))
                                .foregroundStyle(EloquentTheme.textPrimary)
                            Text("Display live speech duration and cost in the sidebar. When turned off, shows your active shortcut key indicator instead.")
                                .font(.system(size: 11.5))
                                .foregroundStyle(EloquentTheme.textSecondary)
                        }
                    }
                    .toggleStyle(.switch)
                }
                .padding(20)
                .background(Color.white, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
                .id("usage_cost_estimator_section")

                // 3. Output Formatting & Style Presets Card
                VStack(alignment: .leading, spacing: 16) {
                    VStack(alignment: .leading, spacing: 4) {
                        Text("Output Formatting & Style Presets")
                            .font(.system(size: 16, weight: .bold))
                            .foregroundStyle(EloquentTheme.textPrimary)
                        Text("Choose your default dictation mode and customize how Svaram formats speech for each style.")
                            .font(.system(size: 13))
                            .foregroundStyle(EloquentTheme.textSecondary)
                    }

                    // A. Default Dictation Mode Pills
                    VStack(alignment: .leading, spacing: 8) {
                        Text("Default Dictation Mode")
                            .font(.system(size: 13, weight: .semibold))
                            .foregroundStyle(EloquentTheme.textPrimary)

                        ScrollView(.horizontal, showsIndicators: false) {
                            HStack(spacing: 8) {
                                ForEach(OutputMode.allCases) { mode in
                                    let isSelected = (appState.selectedMode == mode)
                                    Button {
                                        withAnimation(.easeInOut(duration: 0.18)) {
                                            appState.selectedMode = mode
                                        }
                                    } label: {
                                        HStack(spacing: 6) {
                                            Image(systemName: mode.iconName)
                                                .font(.system(size: 12, weight: .semibold))
                                            Text(mode.title)
                                                .font(.system(size: 13, weight: .medium))
                                        }
                                        .foregroundStyle(isSelected ? Color.white : EloquentTheme.textPrimary)
                                        .padding(.horizontal, 14)
                                        .padding(.vertical, 7)
                                        .background(
                                            Capsule().fill(isSelected ? Color(red: 0.07, green: 0.07, blue: 0.07) : Color.white)
                                        )
                                        .overlay(
                                            Capsule().strokeBorder(isSelected ? Color.clear : EloquentTheme.pillBorder, lineWidth: 1)
                                        )
                                    }
                                    .buttonStyle(.plain)
                                }
                            }
                        }

                        Text(appState.selectedMode.summary)
                            .font(.system(size: 12.5))
                            .foregroundStyle(EloquentTheme.textSecondary)
                    }

                    Divider()

                    // B. Mode Details & Style Customization
                    if appState.selectedMode == .direct {
                        DirectTranscriptCardView()
                    } else if appState.selectedMode == .smartContextual {
                        SmartContextualGuidelinesCardView(appState: appState)
                    } else {
                        // Active Style Summary Card for Rewrite Modes
                        let activePresets = ModeStylePreset.presets(for: appState.selectedMode)
                        let currentPresetId = appState.selectedPresetId(for: appState.selectedMode)
                        let activePreset = appState.activePreset(for: appState.selectedMode)

                        VStack(alignment: .leading, spacing: 10) {
                            HStack(alignment: .top, spacing: 12) {
                                Image(systemName: appState.selectedMode.iconName)
                                    .font(.system(size: 16))
                                    .foregroundStyle(EloquentTheme.googleBlue)
                                    .padding(.top, 2)

                                VStack(alignment: .leading, spacing: 3) {
                                    HStack(spacing: 8) {
                                        Text(activePreset?.title ?? "Standard")
                                            .font(.system(size: 13.5, weight: .semibold))
                                            .foregroundStyle(EloquentTheme.textPrimary)

                                        if let badge = activePreset?.badge, !badge.isEmpty {
                                            Text(badge)
                                                .font(.system(size: 10.5, weight: .semibold))
                                                .foregroundStyle(EloquentTheme.sidebarActiveText)
                                                .padding(.horizontal, 7)
                                                .padding(.vertical, 2)
                                                .background(EloquentTheme.sidebarActivePill, in: Capsule())
                                        }
                                    }

                                    Text(activePreset?.subtitle ?? "")
                                        .font(.system(size: 12))
                                        .foregroundStyle(EloquentTheme.textSecondary)
                                        .lineLimit(2)

                                    if let preview = activePreset?.previewExample, !preview.isEmpty {
                                        Text("Preview: \(preview)")
                                            .font(.system(size: 11, design: .monospaced))
                                            .foregroundStyle(EloquentTheme.textSecondary)
                                            .lineLimit(1)
                                            .padding(.top, 2)
                                    }
                                }

                                Spacer()

                                HStack(spacing: 8) {
                                    // 1. Change Style Preset Button
                                    Button {
                                        withAnimation(.easeInOut(duration: 0.22)) {
                                            appState.isStylePresetsExpanded.toggle()
                                        }
                                    } label: {
                                        HStack(spacing: 5) {
                                            Text(appState.isStylePresetsExpanded ? "Hide Styles" : "Change Style")
                                                .font(.system(size: 12, weight: .semibold))
                                            Image(systemName: "chevron.down")
                                                .font(.system(size: 10, weight: .bold))
                                                .rotationEffect(.degrees(appState.isStylePresetsExpanded ? 180 : 0))
                                        }
                                        .foregroundStyle(EloquentTheme.googleBlue)
                                        .padding(.horizontal, 10)
                                        .padding(.vertical, 5)
                                        .background(EloquentTheme.googleBlue.opacity(0.09), in: Capsule())
                                    }
                                    .buttonStyle(.plain)

                                    // 2. Edit Prompt Structure / Instructions Button
                                    Button {
                                        withAnimation(.easeInOut(duration: 0.22)) {
                                            appState.isPromptEditorExpanded.toggle()
                                            if appState.isPromptEditorExpanded {
                                                appState.editingMode = appState.selectedMode
                                                appState.draftInstructionText = appState.instruction(for: appState.selectedMode)
                                            }
                                        }
                                    } label: {
                                        HStack(spacing: 5) {
                                            Image(systemName: "pencil")
                                                .font(.system(size: 11, weight: .semibold))
                                            Text(appState.isPromptEditorExpanded ? "Hide Editor" : "Edit")
                                                .font(.system(size: 12, weight: .semibold))
                                        }
                                        .foregroundStyle(EloquentTheme.textPrimary)
                                        .padding(.horizontal, 10)
                                        .padding(.vertical, 5)
                                        .background(EloquentTheme.canvasBg, in: Capsule())
                                        .overlay(Capsule().strokeBorder(EloquentTheme.pillBorder, lineWidth: 0.8))
                                    }
                                    .buttonStyle(.plain)
                                }
                            }
                            .padding(12)
                            .background(
                                RoundedRectangle(cornerRadius: 12)
                                    .fill(EloquentTheme.badgeCardBg.opacity(0.6))
                            )
                            .overlay(
                                RoundedRectangle(cornerRadius: 12)
                                    .strokeBorder(EloquentTheme.badgeCardStroke, lineWidth: 1)
                            )

                            // Collapsible Section 1: Style Presets for Active Mode
                            if appState.isStylePresetsExpanded {
                                VStack(alignment: .leading, spacing: 8) {
                                    HStack {
                                        Text("\(appState.selectedMode.title) Style Options")
                                            .font(.system(size: 12.5, weight: .semibold))
                                            .foregroundStyle(EloquentTheme.textPrimary)
                                        Spacer()
                                        Text("Select a formatting style for '\(appState.selectedMode.title)'")
                                            .font(.system(size: 11.5))
                                            .foregroundStyle(EloquentTheme.textSecondary)
                                    }
                                    .padding(.top, 4)

                                    ForEach(activePresets) { preset in
                                        let isSelected = (currentPresetId == preset.id)
                                        Button {
                                            withAnimation(.easeInOut(duration: 0.22)) {
                                                appState.setPreset(preset.id, for: appState.selectedMode)
                                                appState.isStylePresetsExpanded = false
                                            }
                                        } label: {
                                            HStack(alignment: .top, spacing: 12) {
                                                Image(systemName: isSelected ? "largecircle.fill.circle" : "circle")
                                                    .font(.system(size: 15))
                                                    .foregroundStyle(isSelected ? EloquentTheme.googleBlue : EloquentTheme.textSecondary)
                                                    .padding(.top, 2)

                                                VStack(alignment: .leading, spacing: 2) {
                                                    HStack(spacing: 8) {
                                                        Text(preset.title)
                                                            .font(.system(size: 13, weight: .semibold))
                                                            .foregroundStyle(EloquentTheme.textPrimary)
                                                        Text(preset.badge)
                                                            .font(.system(size: 10.5, weight: .semibold))
                                                            .foregroundStyle(EloquentTheme.sidebarActiveText)
                                                            .padding(.horizontal, 7)
                                                            .padding(.vertical, 1.5)
                                                            .background(EloquentTheme.sidebarActivePill, in: Capsule())
                                                    }
                                                    Text(preset.subtitle)
                                                        .font(.system(size: 12))
                                                        .foregroundStyle(EloquentTheme.textSecondary)
                                                }
                                                Spacer()

                                                if !isSelected {
                                                    Text("Select")
                                                        .font(.system(size: 11.5, weight: .semibold))
                                                        .foregroundStyle(EloquentTheme.googleBlue)
                                                        .padding(.horizontal, 9)
                                                        .padding(.vertical, 3.5)
                                                        .background(EloquentTheme.googleBlue.opacity(0.08), in: Capsule())
                                                }
                                            }
                                            .padding(10)
                                            .background(
                                                RoundedRectangle(cornerRadius: 10)
                                                    .fill(isSelected ? EloquentTheme.badgeCardBg : EloquentTheme.canvasBg.opacity(0.65))
                                            )
                                        }
                                        .buttonStyle(.plain)
                                    }
                                }
                                .padding(.top, 2)
                                .transition(.opacity)
                            }

                            // Collapsible Section 2: Inline Custom Prompt / System Instructions Editor
                            if appState.isPromptEditorExpanded {
                                VStack(alignment: .leading, spacing: 10) {
                                    HStack {
                                        Text("Customize Prompt Instructions (\(appState.selectedMode.title))")
                                            .font(.system(size: 12.5, weight: .semibold))
                                            .foregroundStyle(EloquentTheme.textPrimary)
                                        Spacer()
                                        Text("Controls Gemini system prompt for '\(appState.selectedMode.title)'")
                                            .font(.system(size: 11.5))
                                            .foregroundStyle(EloquentTheme.textSecondary)
                                    }
                                    .padding(.top, 6)

                                    TextEditor(text: $appState.draftInstructionText)
                                        .font(.system(size: 12, design: .monospaced))
                                        .frame(minHeight: 110, maxHeight: 150)
                                        .padding(8)
                                        .scrollContentBackground(.hidden)
                                        .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 10))

                                    HStack(spacing: 10) {
                                        Button {
                                            appState.setInstruction(appState.draftInstructionText, for: appState.selectedMode)
                                            withAnimation(.easeInOut(duration: 0.22)) {
                                                appState.isPromptEditorExpanded = false
                                            }
                                        } label: {
                                            HStack(spacing: 5) {
                                                Image(systemName: "checkmark.circle.fill")
                                                    .font(.system(size: 12))
                                                Text("Save Format")
                                                    .font(.system(size: 12, weight: .semibold))
                                            }
                                            .foregroundStyle(.white)
                                            .padding(.horizontal, 14)
                                            .frame(height: 30)
                                            .background(Capsule().fill(Color(red: 0.07, green: 0.07, blue: 0.07)))
                                        }
                                        .buttonStyle(.plain)

                                        Button {
                                            appState.resetInstruction(for: appState.selectedMode)
                                        } label: {
                                            Text("Reset to Default")
                                                .font(.system(size: 12, weight: .semibold))
                                                .foregroundStyle(EloquentTheme.textPrimary)
                                                .padding(.horizontal, 12)
                                                .frame(height: 30)
                                                .background(EloquentTheme.canvasBg, in: Capsule())
                                        }
                                        .buttonStyle(.plain)

                                        Spacer()

                                        Button {
                                            withAnimation(.easeInOut(duration: 0.22)) {
                                                appState.isPromptEditorExpanded = false
                                            }
                                        } label: {
                                            Text("Close")
                                                .font(.system(size: 12, weight: .medium))
                                                .foregroundStyle(EloquentTheme.textSecondary)
                                        }
                                        .buttonStyle(.plain)
                                    }
                                }
                                .padding(.top, 2)
                                .transition(.opacity)
                            }
                        }
                    }
                }
                .padding(22)
                .background(Color.white, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
                .onAppear {
                    if appState.draftInstructionText.isEmpty {
                        appState.draftInstructionText = appState.instruction(for: appState.selectedMode)
                    }
                }

                // 4. Shortcut, Permissions & Floating Pill Card (Collapsible for compact UX)
                VStack(alignment: .leading, spacing: 14) {
                    HStack {
                        VStack(alignment: .leading, spacing: 2) {
                            Text("Hands-Free Shortcut & macOS Integration")
                                .font(.system(size: 16, weight: .bold))
                                .foregroundStyle(EloquentTheme.textPrimary)
                            Text("Press hotkey once to speak hands-free, press again when done to format and paste")
                                .font(.system(size: 12.5))
                                .foregroundStyle(EloquentTheme.textSecondary)
                        }
                        Spacer()

                        Button {
                            withAnimation(.spring(response: 0.32, dampingFraction: 0.82)) {
                                appState.isShortcutSettingsExpanded.toggle()
                            }
                        } label: {
                            HStack(spacing: 5) {
                                Text(appState.isShortcutSettingsExpanded ? "Hide Options" : "More Options")
                                    .font(.system(size: 12, weight: .semibold))
                                Image(systemName: "chevron.down")
                                    .font(.system(size: 10, weight: .bold))
                                    .rotationEffect(.degrees(appState.isShortcutSettingsExpanded ? 180 : 0))
                            }
                            .foregroundStyle(EloquentTheme.googleBlue)
                            .padding(.horizontal, 10)
                            .padding(.vertical, 5)
                            .background(EloquentTheme.googleBlue.opacity(0.09), in: Capsule())
                        }
                        .buttonStyle(.plain)
                    }

                    // A. Hotkey Selector Pills
                    HStack(spacing: 8) {
                        ForEach(HotkeyOption.allCases) { hk in
                            let isSelected = (appState.selectedHotkey == hk)
                            Button {
                                appState.selectedHotkey = hk
                            } label: {
                                Text(hk.displayName)
                                    .font(.system(size: 13, weight: .medium))
                                    .foregroundStyle(isSelected ? Color.white : EloquentTheme.textPrimary)
                                    .padding(.horizontal, 14)
                                    .padding(.vertical, 7)
                                    .background(
                                        Capsule().fill(isSelected ? Color(red: 0.07, green: 0.07, blue: 0.07) : Color.white)
                                    )
                                    .overlay(
                                        Capsule().strokeBorder(isSelected ? Color.clear : EloquentTheme.pillBorder, lineWidth: 1)
                                    )
                            }
                            .buttonStyle(.plain)
                        }
                    }

                    Text(appState.selectedHotkey == .rightOption ? "Right Option (⌥ Right) is dedicated to Svaram. Left Option (⌥ Left) remains 100% free for symbols, text navigation, and system shortcuts." : (appState.selectedHotkey == .leftOption ? "Left Option (⌥ Left) is dedicated to Svaram. Right Option (⌥ Right) remains 100% free." : "Fn / Globe key (🌐) is dedicated to Svaram."))
                        .font(.system(size: 12))
                        .foregroundStyle(EloquentTheme.textSecondary)

                    // B. Compact Status & Fast Preview Strip (Always visible)
                    HStack(spacing: 12) {
                        // Mic Status
                        HStack(spacing: 5) {
                            Circle()
                                .fill(audioService.micPermissionGranted ? Color.green : Color.orange)
                                .frame(width: 7, height: 7)
                            Text(audioService.micPermissionGranted ? "Mic Ready" : "Mic Needed")
                                .font(.system(size: 12, weight: .medium))
                                .foregroundStyle(EloquentTheme.textPrimary)
                            if !audioService.micPermissionGranted {
                                Button("Grant") {
                                    Task { _ = await audioService.requestMicrophonePermission() }
                                }
                                .buttonStyle(.borderedProminent)
                                .controlSize(.mini)
                            }
                        }
                        .padding(.horizontal, 10)
                        .padding(.vertical, 5)
                        .background(EloquentTheme.canvasBg, in: Capsule())

                        // Accessibility Status
                        HStack(spacing: 5) {
                            Circle()
                                .fill(accessibilityBridge.isAccessibilityTrusted ? Color.green : Color.orange)
                                .frame(width: 7, height: 7)
                            Text(accessibilityBridge.isAccessibilityTrusted ? "Direct Paste Ready" : "Accessibility Needed")
                                .font(.system(size: 12, weight: .medium))
                                .foregroundStyle(EloquentTheme.textPrimary)
                            if !accessibilityBridge.isAccessibilityTrusted {
                                Button("Authorize") {
                                    accessibilityBridge.promptForAccessibilityPermission()
                                }
                                .buttonStyle(.borderedProminent)
                                .controlSize(.mini)
                            }
                        }
                        .padding(.horizontal, 10)
                        .padding(.vertical, 5)
                        .background(EloquentTheme.canvasBg, in: Capsule())

                        Spacer()

                        Button {
                            appState.previewFloatingPill(duration: 5.0)
                        } label: {
                            HStack(spacing: 5) {
                                Image(systemName: "waveform")
                                    .font(.system(size: 11))
                                Text("Preview Pill (5s)")
                                    .font(.system(size: 11.5, weight: .semibold))
                            }
                            .foregroundStyle(EloquentTheme.textPrimary)
                            .padding(.horizontal, 10)
                            .padding(.vertical, 5)
                            .background(EloquentTheme.canvasBg, in: Capsule())
                        }
                        .buttonStyle(.plain)
                        .help("Displays the floating pill on your screen for 5 seconds so you can see where it appears")
                    }

                    // C. Collapsible Advanced macOS Options & Diagnostics
                    if appState.isShortcutSettingsExpanded {
                        VStack(alignment: .leading, spacing: 12) {
                            Divider()

                            VStack(alignment: .leading, spacing: 10) {
                                Toggle("Auto-paste structured output into active window (⌘V)", isOn: $appState.autoPasteIntoActiveApp)
                                Toggle("Restore previous clipboard contents after auto-pasting", isOn: $appState.restoreClipboardAfterPaste)
                                Toggle("Show non-activating floating pill at bottom of screen", isOn: $appState.showFloatingPill)
                                Toggle("Ground prompts in active window title & cursor selection", isOn: $appState.includeCursorContext)
                                Toggle("Dynamic agent role & persona (\"Work as...\")", isOn: $appState.enableDynamicPersona)
                            }
                            .font(.system(size: 13))

                            Divider()

                            VStack(alignment: .leading, spacing: 8) {
                                HStack {
                                    Text("macOS System Permissions & Diagnostics")
                                        .font(.system(size: 13, weight: .semibold))
                                        .foregroundStyle(EloquentTheme.textPrimary)
                                    Spacer()
                                    Button {
                                        accessibilityBridge.refreshTrustStatus()
                                    } label: {
                                        HStack(spacing: 4) {
                                            Image(systemName: "arrow.clockwise")
                                                .font(.system(size: 11))
                                            Text("Refresh Status")
                                                .font(.system(size: 11.5))
                                        }
                                    }
                                    .buttonStyle(.bordered)
                                    .controlSize(.small)
                                }

                                HStack(spacing: 8) {
                                    Button("Reset & Re-Authorize TCC") {
                                        accessibilityBridge.resetAndReauthorizeAccessibility()
                                    }
                                    .buttonStyle(.borderedProminent)
                                    .controlSize(.small)
                                    .help("Clears stale macOS TCC code-requirement cache and prompts to authorize Svaram")

                                    Button("Open System Settings ↗") {
                                        accessibilityBridge.openAccessibilitySettings()
                                    }
                                    .buttonStyle(.bordered)
                                    .controlSize(.small)
                                }

                                if !accessibilityBridge.isAccessibilityTrusted {
                                    Text("Why toggle alone can fail after a rebuild: macOS System Settings sends code_requirement=<xpc_null> when toggling an existing row, keeping the old binary hash in TCC.db. Click 'Reset & Re-Authorize TCC' above once to bind to Svaram's stable designated requirement.")
                                        .font(.system(size: 11.5))
                                        .foregroundStyle(EloquentTheme.textSecondary)
                                }
                            }
                        }
                        .padding(.top, 4)
                        .transition(.asymmetric(
                            insertion: .opacity.combined(with: .move(edge: .top)),
                            removal: .opacity.combined(with: .move(edge: .top))
                        ))
                    }
                }
                .padding(22)
                .background(Color.white, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
                .id("hands_free_shortcut_section")

                // 5. History Auto-Cleanup & Expiration Timeline Card
                VStack(alignment: .leading, spacing: 14) {
                    HStack {
                        VStack(alignment: .leading, spacing: 4) {
                            Text("History Auto-Cleanup & Expiration")
                                .font(.system(size: 16, weight: .bold))
                                .foregroundStyle(EloquentTheme.textPrimary)
                            Text("Choose how long recorded prompts stay in your history before being automatically deleted to keep memory usage light.")
                                .font(.system(size: 13))
                                .foregroundStyle(EloquentTheme.textSecondary)
                        }
                        Spacer()
                        if !appState.history.isEmpty {
                            Button {
                                appState.clearHistory()
                            } label: {
                                HStack(spacing: 5) {
                                    Image(systemName: "trash")
                                        .font(.system(size: 12, weight: .medium))
                                    Text("Clear All (\(appState.history.count))")
                                        .font(.system(size: 12.5, weight: .semibold))
                                }
                                .foregroundStyle(.red)
                                .padding(.horizontal, 14)
                                .frame(height: 34)
                                .background(EloquentTheme.canvasBg, in: Capsule())
                            }
                            .buttonStyle(.plain)
                        }
                    }

                    HStack(spacing: 8) {
                        ForEach(HistoryRetentionOption.allCases) { option in
                            let isSelected = (appState.historyRetention == option)
                            Button {
                                appState.historyRetention = option
                            } label: {
                                HStack(spacing: 6) {
                                    Image(systemName: "clock.badge.checkmark")
                                        .font(.system(size: 12, weight: .semibold))
                                    Text(option.displayName)
                                        .font(.system(size: 13, weight: .medium))
                                }
                                .foregroundStyle(isSelected ? Color.white : EloquentTheme.textPrimary)
                                .padding(.horizontal, 16)
                                .padding(.vertical, 7.5)
                                .background(
                                    Capsule().fill(isSelected ? Color(red: 0.07, green: 0.07, blue: 0.07) : Color.white)
                                )
                                .overlay(
                                    Capsule().strokeBorder(isSelected ? Color.clear : EloquentTheme.pillBorder, lineWidth: 1)
                                )
                            }
                            .buttonStyle(.plain)
                        }
                    }

                    Text(appState.historyRetention.summaryDescription)
                        .font(.system(size: 12.5))
                        .foregroundStyle(EloquentTheme.textSecondary)
                }
                .padding(22)
                .background(Color.white, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
            }
            .padding(32)
        }
        .onChange(of: appState.scrollToShortcutSettingsTrigger) { _, _ in
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.08) {
                withAnimation(.easeInOut(duration: 0.35)) {
                    proxy.scrollTo("hands_free_shortcut_section", anchor: .top)
                }
            }
        }
        .onChange(of: appState.scrollToUsageSettingsTrigger) { _, _ in
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.08) {
                withAnimation(.easeInOut(duration: 0.35)) {
                    proxy.scrollTo("usage_cost_estimator_section", anchor: .top)
                }
            }
        }
        .onAppear {
            if appState.scrollToShortcutSettingsTrigger > 0 {
                DispatchQueue.main.asyncAfter(deadline: .now() + 0.12) {
                    withAnimation(.easeInOut(duration: 0.35)) {
                        proxy.scrollTo("hands_free_shortcut_section", anchor: .top)
                    }
                }
            } else if appState.scrollToUsageSettingsTrigger > 0 {
                DispatchQueue.main.asyncAfter(deadline: .now() + 0.12) {
                    withAnimation(.easeInOut(duration: 0.35)) {
                        proxy.scrollTo("usage_cost_estimator_section", anchor: .top)
                    }
                }
            }
        }
    }
}

    // MARK: - 5. How It Works Tab (Comprehensive Feature & Architecture Guide)
    private var howItWorksTabView: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 20) {
                VStack(alignment: .leading, spacing: 4) {
                    Text("How Svaram Works")
                        .font(.system(size: 28, weight: .regular))
                        .foregroundStyle(EloquentTheme.textPrimary)

                    Text("Turn your natural spoken thoughts into clear, structured prompts or polished writing anywhere on your Mac.")
                        .font(.system(size: 14))
                        .foregroundStyle(EloquentTheme.textSecondary)
                }

                guideCard(
                    icon: "waveform.badge.mic",
                    title: "1. Quick Start — Hands-Free Dictation Anywhere",
                    body: "Place your cursor in any text field, code editor, chat app, or email client. Press your dedicated shortcut key (\(appState.selectedHotkey.displayName)) once to start speaking hands-free—even if you pause, hesitate, or think out loud. Svaram's floating obsidian pill displays your real-time audio waveform. When you are finished, press the shortcut key again (or click ✓ on the pill). Svaram stops listening, intelligently formats your speech, and pastes the result directly at your cursor via ⌘V.",
                    highlight: "Hands-Free Hotkey"
                )

                guideCard(
                    icon: "sparkles",
                    title: "2. Autonomous Smart Contextual Intelligence",
                    body: """
                    Svaram reads your active app, focused window title, document name, and cursor selection (automatically skipping password fields) so your speech turns into the highest-leverage format for what you're actually doing:

                    • AI Coding Agents & IDEs (Antigravity, Cursor, Xcode, VS Code, Warp, Terminal): Adapts structure dynamically to your intent rather than forcing one rigid template—Clean Questions stay concise, short commands become sharp Agent Directives, bug reports become Debug Briefs, audits become Code Reviews, and multi-step builds become full Agent Specs. When you say "work as this user" or tackle complex tasks, Svaram synthesizes a grounded **Role:** Work as ... perspective and resolves self-corrections cleanly.

                    • Messaging & Chat (Slack, Teams, WhatsApp, Messages): Natural, conversational team messages with stutters, fillers, and markdown headers stripped while preserving technical symbol casing.

                    • Email & Webmail (Mail, Outlook, Gmail tabs): Executive or collaborative drafts adapted to the thread, respecting any explicit "write as..." persona.

                    • Browsers, Notes & Docs: Detects GitHub PRs, AI web chats, Gmail, Notion, and Linear from browser window context to route accurately, or applies restrained light polish without corporate fluff.
                    """,
                    highlight: "Default Mode"
                )

                guideCard(
                    icon: "bolt.fill",
                    title: "3. Single-Pass Engine (Gemini 3.5 Flash-Lite)",
                    body: "Unlike traditional multi-stage dictation apps that transcribe with one model and rewrite with another, Svaram uses a unified single-pass multimodal pipeline powered by Gemini 3.5 Flash-Lite. Speech recognition, grammar polishing, and contextual formatting happen together in one model call—delivering sub-2-second speeds with zero local battery drain on your Mac.",
                    highlight: "Ultra-Fast Single-Model"
                )

                guideCard(
                    icon: "clock.arrow.circlepath",
                    title: "4. Dictation History & Instant Style Presets",
                    body: "Every dictation you record is safely saved in History with its duration, spoken word count, speaking pace (WPM), target application, and estimated cost. Click 'See original' on any card to view your exact verbatim spoken words. Click any style button—Polish, Structured Prompt, Key points, Formal, Short, or Long—to instantly rewrite that recording in a different style without speaking again.",
                    highlight: "Non-Destructive Rewrites"
                )

                guideCard(
                    icon: "character.book.closed",
                    title: "5. Personal Dictionary & Technical Context",
                    body: "Pre-populated with canonical Svaram keywords (\(AppState.defaultDictionaryTerms.joined(separator: ", "))). Svaram injects your dictionary directly into Gemini's context every time you speak, ensuring technical terms, project names, and proper nouns are transcribed with 100% spelling precision. You can add or remove terms anytime in the Dictionaries tab.",
                    highlight: "Phonetic Precision"
                )

                guideCard(
                    icon: "indianrupeesign.circle",
                    title: "6. Transparent Token Pricing & Billing Estimator",
                    body: "Track your exact usage and costs based on live Gemini 3.5 Flash-Lite multimodal token rates ($0.30/1M audio input tokens, $2.50/1M output text tokens). Svaram accounts for your actual speaking dynamics: faster speech produces more output tokens, while gaps and pauses consume fewer. Toggle between INR (₹) and USD ($) anytime, with daily cached USD-to-INR exchange rates. Choose whether to display live daily usage or your active shortcut key indicator in the bottom-left sidebar.",
                    highlight: "Live Token Pricing"
                )

                guideCard(
                    icon: "gearshape.2",
                    title: "7. Shortcuts, Permissions & History Auto-Cleanup",
                    body: "Customize your dedicated shortcut key in Settings (Right Option, Left Option, or Fn / Globe). Configure History Auto-Cleanup (30 Days, 7 Days, 24 Hours, or 1 Hour) so old recordings are cleaned up automatically to keep your storage light and private. Svaram requires Microphone permission for audio capture and Accessibility permission for direct ⌘V auto-pasting.",
                    highlight: "Configurable"
                )
            }
            .padding(32)
        }
    }

    // MARK: - Helpers
    private func pasteApiKeyFromClipboard() {
        if let str = NSPasteboard.general.string(forType: .string) {
            let trimmed = str.trimmingCharacters(in: .whitespacesAndNewlines)
            if !trimmed.isEmpty {
                appState.apiKey = trimmed
                appState.verifyAndSaveApiKey()
            }
        }
    }

    private func guideCard(icon: String, title: String, body: String, highlight: String? = nil) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 8) {
                Image(systemName: icon)
                    .font(.system(size: 15, weight: .semibold))
                    .foregroundStyle(EloquentTheme.textPrimary)

                Text(title)
                    .font(.system(size: 15.5, weight: .bold))
                    .foregroundStyle(EloquentTheme.textPrimary)

                Spacer()

                if let highlight = highlight {
                    Text(highlight)
                        .font(.system(size: 11, weight: .semibold))
                        .foregroundStyle(EloquentTheme.sidebarActiveText)
                        .padding(.horizontal, 9)
                        .padding(.vertical, 3)
                        .background(EloquentTheme.sidebarActivePill, in: Capsule())
                }
            }

            Text(body)
                .font(.system(size: 13.5))
                .foregroundStyle(EloquentTheme.textSecondary)
                .lineSpacing(3.5)
        }
        .padding(20)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(Color.white, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
    }

    private struct HistoryDaySection {
        let dateHeader: String
        let items: [DictationRecord]
    }

    private func groupedHistorySections(_ records: [DictationRecord]) -> [HistoryDaySection] {
        var sections: [HistoryDaySection] = []
        for rec in records {
            let header = rec.daySectionHeader
            if let lastIdx = sections.indices.last, sections[lastIdx].dateHeader == header {
                let updated = sections[lastIdx].items + [rec]
                sections[lastIdx] = HistoryDaySection(dateHeader: header, items: updated)
            } else {
                sections.append(HistoryDaySection(dateHeader: header, items: [rec]))
            }
        }
        return sections
    }
}

// MARK: - Dedicated Mode Information Cards (Direct & Smart Contextual)
private struct DirectTranscriptCardView: View {
    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 8) {
                Image(systemName: "waveform")
                    .font(.system(size: 14, weight: .semibold))
                    .foregroundStyle(EloquentTheme.googleBlue)

                Text("Direct Verbatim Transcription")
                    .font(.system(size: 13.5, weight: .semibold))
                    .foregroundStyle(EloquentTheme.textPrimary)

                Spacer()

                Text("Fastest")
                    .font(.system(size: 10.5, weight: .semibold))
                    .foregroundStyle(EloquentTheme.sidebarActiveText)
                    .padding(.horizontal, 7)
                    .padding(.vertical, 2)
                    .background(EloquentTheme.sidebarActivePill, in: Capsule())
            }

            Text("Transcribes your speech exactly as spoken with zero modifications or formatting adjustments for maximum speed.")
                .font(.system(size: 12))
                .foregroundStyle(EloquentTheme.textSecondary)
                .lineSpacing(2)
        }
        .padding(14)
        .background(
            RoundedRectangle(cornerRadius: 12)
                .fill(EloquentTheme.badgeCardBg.opacity(0.6))
        )
        .overlay(
            RoundedRectangle(cornerRadius: 12)
                .strokeBorder(EloquentTheme.badgeCardStroke, lineWidth: 1)
        )
    }
}

private struct SmartContextualGuidelinesCardView: View {
    @ObservedObject var appState: AppState

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack(spacing: 8) {
                Image(systemName: "sparkles")
                    .font(.system(size: 14, weight: .semibold))
                    .foregroundStyle(Color(red: 0.96, green: 0.62, blue: 0.04))

                Text("Smart Contextual Prompt Architecture")
                    .font(.system(size: 13.5, weight: .semibold))
                    .foregroundStyle(EloquentTheme.textPrimary)

                Spacer()

                Text("Intent-Adaptive")
                    .font(.system(size: 10.5, weight: .semibold))
                    .foregroundStyle(EloquentTheme.sidebarActiveText)
                    .padding(.horizontal, 7)
                    .padding(.vertical, 2)
                    .background(EloquentTheme.sidebarActivePill, in: Capsule())
            }

            Text("Shapes each dictation from your active app, window title, selection, and intent—routing between Clean Questions, Agent Directives, Debug Briefs, Code Reviews, Agent Specs, Chat, and Emails.")
                .font(.system(size: 12))
                .foregroundStyle(EloquentTheme.textSecondary)
                .lineSpacing(2)

            Divider()
                .foregroundStyle(EloquentTheme.badgeCardStroke)

            VStack(alignment: .leading, spacing: 8) {
                Toggle(isOn: $appState.enableDynamicPersona) {
                    VStack(alignment: .leading, spacing: 1.5) {
                        Text("Dynamic agent role & persona (\"Work as...\")")
                            .font(.system(size: 12.5, weight: .medium))
                            .foregroundStyle(EloquentTheme.textPrimary)
                        Text("Adopts spoken perspectives (e.g. \"work as this user\") or synthesizes a domain specialist stance for complex tasks.")
                            .font(.system(size: 11))
                            .foregroundStyle(EloquentTheme.textSecondary)
                    }
                }
                .toggleStyle(.switch)

                Toggle(isOn: $appState.includeCursorContext) {
                    VStack(alignment: .leading, spacing: 1.5) {
                        Text("Ground prompts in window title & cursor selection")
                            .font(.system(size: 12.5, weight: .medium))
                            .foregroundStyle(EloquentTheme.textPrimary)
                        Text("Resolves \"this file\" / \"this error\" and symbol casing while automatically excluding password fields.")
                            .font(.system(size: 11))
                            .foregroundStyle(EloquentTheme.textSecondary)
                    }
                }
                .toggleStyle(.switch)
            }
        }
        .padding(14)
        .background(
            RoundedRectangle(cornerRadius: 12)
                .fill(EloquentTheme.badgeCardBg.opacity(0.6))
        )
        .overlay(
            RoundedRectangle(cornerRadius: 12)
                .strokeBorder(EloquentTheme.badgeCardStroke, lineWidth: 1)
        )
    }
}

// MARK: - Google AI Edge Eloquent Dictation Card Component (Matches Screenshot Pixel-for-Pixel)
private struct EloquentHistoryCard: View {
    let record: DictationRecord
    let currency: UsageCurrency
    let usdToInrRate: Double
    let isTransforming: Bool
    let isEnhancing: Bool
    let isCopied: Bool
    let onCopy: () -> Void
    let onReRecord: () -> Void
    let onDelete: () -> Void
    let onToggleOriginal: () -> Void
    let onSelectMode: (OutputMode) -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            // Top Row: Timestamp | Duration on left, Copy / Mic / Trash icons on right
            HStack {
                HStack(spacing: 8) {
                    Text(record.formattedTimeAndDuration)
                        .font(.system(size: 12.5, weight: .regular))
                        .foregroundStyle(EloquentTheme.textSecondary)

                    if record.wordCount > 0 {
                        Text("• \(record.wordCount) words")
                            .font(.system(size: 12, weight: .medium))
                            .foregroundStyle(EloquentTheme.textSecondary)

                        if record.wordsPerMinute > 0 {
                            Text("(\(record.wordsPerMinute) WPM)")
                                .font(.system(size: 11, weight: .semibold, design: .rounded))
                                .foregroundStyle(Color(red: 0.10, green: 0.55, blue: 0.30))
                        }
                    }

                    if !record.targetAppName.isEmpty {
                        Text("• \(record.targetAppName)")
                            .font(.system(size: 12, weight: .medium))
                            .foregroundStyle(EloquentTheme.textSecondary)
                    }

                    // Dynamic Session Billing & Token Consumption Badge
                    Text("• \(record.formattedCost(currency: currency, usdToInrRate: usdToInrRate))")
                        .font(.system(size: 11.5, weight: .bold, design: .rounded))
                        .foregroundStyle(EloquentTheme.textPrimary)
                        .help("Dynamic Billing: \(record.formattedCost(currency: currency, usdToInrRate: usdToInrRate)) • \(record.formattedTokens) total • Token-based calculation from exact speech volume and words generated.")

                    if record.latencyMs > 0 {
                        let sec = Double(record.latencyMs) / 1000.0
                        Text("• \(String(format: "%.1fs", sec))")
                            .font(.system(size: 11.5, weight: .regular, design: .rounded))
                            .foregroundStyle(EloquentTheme.textSecondary)
                            .help("Response Latency: \(record.latencyMs)ms from audio stop to text generation")
                    }
                }

                Spacer()

                HStack(spacing: 16) {
                    Button(action: onCopy) {
                        HStack(spacing: 4) {
                            Image(systemName: isCopied ? "checkmark" : "doc.on.doc")
                                .font(.system(size: 14, weight: .medium))
                                .foregroundStyle(isCopied ? Color.green : EloquentTheme.textPrimary)
                            if isCopied {
                                Text("Copied")
                                    .font(.system(size: 11, weight: .semibold))
                                    .foregroundStyle(.green)
                            }
                        }
                    }
                    .buttonStyle(.plain)
                    .help("Copy text")

                    Button(action: onReRecord) {
                        Image(systemName: isEnhancing ? "waveform" : "mic.badge.plus")
                            .font(.system(size: 14.5, weight: .medium))
                            .foregroundStyle(isEnhancing ? EloquentTheme.googleBlue : EloquentTheme.textPrimary)
                    }
                    .buttonStyle(.plain)
                    .help(isEnhancing ? "Stop recording and enhance prompt" : "Enhance prompt with voice")

                    Button(action: onDelete) {
                        Image(systemName: "trash")
                            .font(.system(size: 14, weight: .medium))
                            .foregroundStyle(EloquentTheme.textPrimary)
                    }
                    .buttonStyle(.plain)
                    .help("Delete dictation")
                }
            }

            // Main Dictation / Structured Text Body
            if isTransforming {
                HStack(spacing: 10) {
                    ProgressView().controlSize(.small)
                    Text("Enhancing prompt with Gemini...")
                        .font(.system(size: 13.5, weight: .medium))
                        .foregroundStyle(EloquentTheme.textSecondary)
                }
                .padding(.vertical, 8)
            } else if isEnhancing {
                HStack(spacing: 8) {
                    Circle()
                        .fill(Color.red)
                        .frame(width: 8, height: 8)
                    Text("Listening... speak additional instructions or context to enhance this prompt")
                        .font(.system(size: 13, weight: .medium))
                        .foregroundStyle(EloquentTheme.googleBlue)
                }
                .padding(.vertical, 6)
            } else {
                Text(record.displayedText)
                    .font(.system(size: 14.5, weight: .semibold))
                    .foregroundStyle(EloquentTheme.textPrimary)
                    .lineSpacing(4)
                    .textSelection(.enabled)
                    .frame(maxWidth: .infinity, alignment: .leading)
            }

            // "See original" underlined link
            Button(action: onToggleOriginal) {
                Text(record.isShowingOriginal ? "Hide original" : "See original")
                    .font(.system(size: 12.5, weight: .regular))
                    .underline()
                    .foregroundStyle(EloquentTheme.textPrimary)
            }
            .buttonStyle(.plain)

            // Bottom Row of Transform Pills (Polish, Structured Prompt, Key points, Formal, Short, Long)
            ScrollView(.horizontal, showsIndicators: false) {
                HStack(spacing: 8) {
                    // Order pills starting with Smart Contextual, Polish & Direct, then Structured Prompt, Key points, Formal, Short, Long
                    ForEach([OutputMode.smartContextual, .polish, .direct, .structuredPrompt, .keyPoints, .formal, .short, .long]) { mode in
                        let isSelected = (!record.isShowingOriginal && record.activeMode == mode)
                        Button {
                            onSelectMode(mode)
                        } label: {
                            Text(mode.title)
                                .font(.system(size: 13, weight: .medium))
                                .foregroundStyle(isSelected ? Color.white : EloquentTheme.textPrimary)
                                .padding(.horizontal, 16)
                                .padding(.vertical, 6.5)
                                .background(
                                    Capsule()
                                        .fill(isSelected ? Color(red: 0.07, green: 0.07, blue: 0.07) : Color.white)
                                )
                                .overlay(
                                    Capsule()
                                        .strokeBorder(isSelected ? Color.clear : EloquentTheme.pillBorder, lineWidth: 1)
                                )
                        }
                        .buttonStyle(.plain)
                    }
                }
            }
        }
        .padding(22)
        .background(
            RoundedRectangle(cornerRadius: 16, style: .continuous)
                .fill(Color.white)
        )
    }
}

// MARK: - 4-Color Google Eloquent Sparkle Diamond Icon
private struct EloquentSparkleLogo: View {
    var body: some View {
        Canvas { context, size in
            let w = size.width
            let h = size.height
            let cx = w / 2
            let cy = h / 2

            var path = Path()
            path.move(to: CGPoint(x: cx, y: 0))
            path.addQuadCurve(to: CGPoint(x: w, y: cy), control: CGPoint(x: cx + w * 0.12, y: cy - h * 0.12))
            path.addQuadCurve(to: CGPoint(x: cx, y: h), control: CGPoint(x: cx + w * 0.12, y: cy + h * 0.12))
            path.addQuadCurve(to: CGPoint(x: 0, y: cy), control: CGPoint(x: cx - w * 0.12, y: cy + h * 0.12))
            path.addQuadCurve(to: CGPoint(x: cx, y: 0), control: CGPoint(x: cx - w * 0.12, y: cy - h * 0.12))
            path.closeSubpath()

            context.fill(
                path,
                with: .linearGradient(
                    Gradient(colors: [
                        Color(red: 0.26, green: 0.52, blue: 0.96), // Google Blue
                        Color(red: 0.92, green: 0.26, blue: 0.21), // Google Red
                        Color(red: 0.98, green: 0.74, blue: 0.02), // Google Yellow
                        Color(red: 0.20, green: 0.66, blue: 0.33)  // Google Green
                    ]),
                    startPoint: CGPoint(x: 0, y: 0),
                    endPoint: CGPoint(x: w, y: h)
                )
            )
        }
    }
}
