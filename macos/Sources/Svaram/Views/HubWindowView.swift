import SwiftUI
import AppKit

// MARK: - Google AI Edge Eloquent Palette Constants
private enum EloquentTheme {
    static let windowWhite = Color.white
    static let canvasBg = Color(red: 0.953, green: 0.961, blue: 0.976)       // #F3F5F9
    static let sidebarActivePill = Color(red: 0.761, green: 0.906, blue: 1.0) // #C2E7FF
    static let sidebarActiveText = Color(red: 0.0, green: 0.114, blue: 0.208) // #001D35
    static let sidebarInactiveText = Color(red: 0.34, green: 0.36, blue: 0.38)
    static let textPrimary = Color(red: 0.12, green: 0.12, blue: 0.12)        // #1F1F1F
    static let textSecondary = Color(red: 0.455, green: 0.467, blue: 0.459)   // #747775
    static let pillBorder = Color(red: 0.769, green: 0.780, blue: 0.773)      // #C4C7C5
    static let badgeCardBg = Color(red: 0.929, green: 0.949, blue: 0.980)     // #EDF2FA
    static let badgeCardStroke = Color(red: 0.827, green: 0.890, blue: 0.992) // #D3E3FD
    static let googleBlue = Color(red: 0.043, green: 0.341, blue: 0.816)      // #0B57D0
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

            // Live Today Usage & Billing Estimator Card (Bottom-Left)
            sidebarUsageCard
                .padding(.horizontal, 14)
                .padding(.bottom, 16)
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
            appState.selectedTab = .settings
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
                                    isTransforming: appState.transformingRecordId == record.id,
                                    isCopied: appState.copiedRecordId == record.id,
                                    onCopy: { appState.copyRecord(record) },
                                    onReRecord: { appState.toggleVoiceSessionFromUI() },
                                    onDelete: { appState.deleteHistoryRecord(record.id) },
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
                        if appState.isSmartContextualPolishingEnabled {
                            HStack(spacing: 8) {
                                Image(systemName: "sparkles")
                                    .font(.system(size: 12, weight: .bold))
                                    .foregroundStyle(Color(red: 0.96, green: 0.62, blue: 0.04))
                                Text("Smart Contextual Polishing is Active")
                                    .font(.system(size: 12.5, weight: .bold))
                                    .foregroundStyle(EloquentTheme.textPrimary)
                                Text("• Adapts to \(appState.activeContext.appName.isEmpty ? "active app" : appState.activeContext.appName)")
                                    .font(.system(size: 12))
                                    .foregroundStyle(EloquentTheme.textSecondary)
                                Spacer()
                                Button("Customize Styles") {
                                    withAnimation(.easeInOut(duration: 0.2)) {
                                        appState.isSmartContextualPolishingEnabled = false
                                    }
                                }
                                .font(.system(size: 11.5, weight: .semibold))
                                .foregroundStyle(EloquentTheme.googleBlue)
                                .buttonStyle(.plain)
                            }
                            .padding(.horizontal, 14)
                            .padding(.vertical, 8)
                            .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 10))
                        }

                        if appState.shouldShowOutputStyleControls {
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
                            isTransforming: appState.transformingRecordId == latest.id,
                            isCopied: appState.copiedRecordId == latest.id,
                            onCopy: { appState.copyRecord(latest) },
                            onReRecord: { appState.toggleVoiceSessionFromUI() },
                            onDelete: { appState.deleteHistoryRecord(latest.id) },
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
                                appState.dictionaryTerms.removeAll { $0 == term }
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
        let trimmed = appState.newDictionaryWord.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty, !appState.dictionaryTerms.contains(trimmed) else { return }
        appState.dictionaryTerms.append(trimmed)
        appState.newDictionaryWord = ""
    }

    // MARK: - 4. Settings Tab (API Key, Gemini Models, Shortcuts, Permissions)
    private var settingsTabView: some View {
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

                // 2. Gemini AI Engine Pipeline (Clean & Minimalist Dual-Model)
                VStack(alignment: .leading, spacing: 14) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("AI Engine Pipeline")
                            .font(.system(size: 16, weight: .bold))
                            .foregroundStyle(EloquentTheme.textPrimary)
                        Text("Pre-configured dual-model pipeline delivering instant speech transcription and token-efficient formatting")
                            .font(.system(size: 12.5))
                            .foregroundStyle(EloquentTheme.textSecondary)
                    }

                    HStack(spacing: 12) {
                        // Speech to Text Step
                        HStack(spacing: 10) {
                            Circle()
                                .fill(EloquentTheme.googleBlue.opacity(0.12))
                                .frame(width: 32, height: 32)
                                .overlay(
                                    Image(systemName: "mic.fill")
                                        .font(.system(size: 14, weight: .semibold))
                                        .foregroundStyle(EloquentTheme.googleBlue)
                                )

                            VStack(alignment: .leading, spacing: 2) {
                                Text("Speech-to-Text")
                                    .font(.system(size: 11, weight: .medium))
                                    .foregroundStyle(EloquentTheme.textSecondary)
                                Text("Gemini 3.5 Transcribe")
                                    .font(.system(size: 13, weight: .bold))
                                    .foregroundStyle(EloquentTheme.textPrimary)
                            }
                        }
                        .padding(.horizontal, 14)
                        .padding(.vertical, 10)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 11))

                        Image(systemName: "arrow.right")
                            .font(.system(size: 13, weight: .semibold))
                            .foregroundStyle(EloquentTheme.textSecondary.opacity(0.6))

                        // Text Rewriting Step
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
                                Text("Text Rewriting")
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
                            Text("Usage & Billing Estimator")
                                .font(.system(size: 16, weight: .bold))
                                .foregroundStyle(EloquentTheme.textPrimary)
                            Text("Real-time live estimation calculated from Google's official Gemini API pricing")
                                .font(.system(size: 12.5))
                                .foregroundStyle(EloquentTheme.textSecondary)
                        }
                        Spacer()

                        // Currency Selector (INR / USD)
                        HStack(spacing: 3) {
                            ForEach(UsageCurrency.allCases) { curr in
                                let isSel = (appState.selectedCurrency == curr)
                                Button {
                                    withAnimation(.easeInOut(duration: 0.15)) {
                                        appState.selectedCurrency = curr
                                    }
                                } label: {
                                    Text(curr.displayName)
                                        .font(.system(size: 11.5, weight: isSel ? .bold : .medium))
                                        .foregroundStyle(isSel ? Color.white : EloquentTheme.textPrimary)
                                        .padding(.horizontal, 10)
                                        .padding(.vertical, 4.5)
                                        .background(
                                            Capsule().fill(isSel ? Color(red: 0.07, green: 0.07, blue: 0.07) : Color.clear)
                                        )
                                }
                                .buttonStyle(.plain)
                            }
                        }
                        .padding(3)
                        .background(EloquentTheme.canvasBg, in: Capsule())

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

                    // Exchange Rate Bar & Location Auto-Detection Badge
                    HStack(spacing: 8) {
                        if UsageCurrency.isDeviceInIndia {
                            HStack(spacing: 4) {
                                Image(systemName: "location.fill")
                                    .font(.system(size: 9.5))
                                Text("Auto-Detected: India (en_IN)")
                                    .font(.system(size: 11, weight: .semibold))
                            }
                            .foregroundStyle(Color(red: 0.10, green: 0.55, blue: 0.30))
                            .padding(.horizontal, 8)
                            .padding(.vertical, 4)
                            .background(Color(red: 0.88, green: 0.96, blue: 0.90), in: Capsule())
                        }

                        // Live Exchange Rate Indicator with Interactive Refresh Button
                        HStack(spacing: 6) {
                            Text(String(format: "1 USD ≈ ₹%.2f INR", appState.usdToInrRate))
                                .font(.system(size: 11.5, weight: .semibold, design: .monospaced))
                                .foregroundStyle(EloquentTheme.textPrimary)

                            Button {
                                appState.refreshExchangeRate()
                            } label: {
                                HStack(spacing: 2) {
                                    if appState.isFetchingExchangeRate {
                                        ProgressView()
                                            .controlSize(.mini)
                                            .scaleEffect(0.65)
                                    } else {
                                        Image(systemName: "arrow.triangle.2.circlepath")
                                            .font(.system(size: 11, weight: .semibold))
                                            .foregroundStyle(EloquentTheme.googleBlue)
                                    }
                                }
                                .frame(width: 16, height: 16)
                            }
                            .buttonStyle(.plain)
                            .disabled(appState.isFetchingExchangeRate)
                            .help("Refresh real-time USD to INR exchange rate from global currency markets (ExchangeRate-API & European Central Bank)")
                        }
                        .padding(.horizontal, 9)
                        .padding(.vertical, 4)
                        .background(EloquentTheme.canvasBg, in: Capsule())

                        if let status = appState.exchangeRateFetchStatus {
                            HStack(spacing: 4) {
                                Image(systemName: status.contains("Updated") ? "checkmark.circle.fill" : "arrow.triangle.2.circlepath")
                                    .font(.system(size: 9.5))
                                    .foregroundStyle(status.contains("Updated") ? Color.green : EloquentTheme.googleBlue)
                                Text(status)
                                    .font(.system(size: 10.5))
                                    .foregroundStyle(EloquentTheme.textSecondary)
                            }
                        }

                        Spacer()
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

                    // Explanatory Pricing Note & FX Market Provider
                    VStack(alignment: .leading, spacing: 4) {
                        HStack(spacing: 6) {
                            Image(systemName: "info.circle")
                                .font(.system(size: 11.5))
                                .foregroundStyle(EloquentTheme.textSecondary)
                            if curr == .inr {
                                let inrAudioMin = 0.005 * rate
                                let inrToksIn = 0.10 * rate
                                let inrToksOut = 0.40 * rate
                                Text(String(format: "Gemini 3.5 Transcribe: ~₹%.2f/min audio • Gemini 3.5 Flash-Lite: ~₹%.2f/M in, ~₹%.2f/M out (1 USD ≈ ₹%.2f)", inrAudioMin, inrToksIn, inrToksOut, rate))
                                    .font(.system(size: 11.5))
                                    .foregroundStyle(EloquentTheme.textSecondary)
                            } else {
                                Text("Gemini 3.5 Transcribe: ~$0.005/min audio • Gemini 3.5 Flash-Lite: $0.10/M in, $0.40/M out • Direct mode consumes 0 rewrite tokens")
                                    .font(.system(size: 11.5))
                                    .foregroundStyle(EloquentTheme.textSecondary)
                            }
                        }

                        HStack(spacing: 6) {
                            Image(systemName: "bolt.fill")
                                .font(.system(size: 10))
                                .foregroundStyle(Color(red: 0.12, green: 0.70, blue: 0.35))
                            Text("Natural speech averages ~130–160 WPM—about 3× faster than typing on a physical keyboard.")
                                .font(.system(size: 11))
                                .foregroundStyle(EloquentTheme.textSecondary)
                        }

                        Text("Live FX rates powered by ExchangeRate-API (Primary) & European Central Bank / ECB (Fallback). Refreshed automatically.")
                            .font(.system(size: 10.5))
                            .foregroundStyle(EloquentTheme.textSecondary.opacity(0.8))
                            .padding(.leading, 18)
                    }
                }
                .padding(20)
                .background(Color.white, in: RoundedRectangle(cornerRadius: 16, style: .continuous))

                // 3. Smart Contextual Polishing Master Card
                VStack(alignment: .leading, spacing: 16) {
                    HStack(alignment: .top) {
                        Image(systemName: "sparkles")
                            .font(.system(size: 20, weight: .bold))
                            .foregroundStyle(Color(red: 0.96, green: 0.62, blue: 0.04))
                            .padding(.top, 2)

                        VStack(alignment: .leading, spacing: 4) {
                            HStack(spacing: 8) {
                                Text("Smart Contextual Polishing")
                                    .font(.system(size: 16, weight: .bold))
                                    .foregroundStyle(EloquentTheme.textPrimary)

                                if appState.isSmartContextualPolishingEnabled {
                                    Text("AI Active")
                                        .font(.system(size: 11, weight: .semibold))
                                        .foregroundStyle(EloquentTheme.sidebarActiveText)
                                        .padding(.horizontal, 7)
                                        .padding(.vertical, 2)
                                        .background(EloquentTheme.sidebarActivePill, in: Capsule())
                                }
                            }

                            Text("When enabled, Svaram automatically detects the destination app and your speech intent to choose the optimal formatting. Powered by Gemini 3.5 Flash-Lite.")
                                .font(.system(size: 13))
                                .foregroundStyle(EloquentTheme.textSecondary)
                                .lineSpacing(2)
                        }

                        Spacer()

                        Toggle("", isOn: $appState.isSmartContextualPolishingEnabled.animation(.easeInOut(duration: 0.22)))
                            .toggleStyle(.switch)
                            .labelsHidden()
                    }

                    if appState.isSmartContextualPolishingEnabled {
                        VStack(alignment: .leading, spacing: 10) {
                            HStack(spacing: 12) {
                                // Rule 1: Antigravity & IDEs
                                VStack(alignment: .leading, spacing: 3) {
                                    HStack(spacing: 6) {
                                        Image(systemName: "chevron.left.forwardslash.chevron.right")
                                            .font(.system(size: 11, weight: .semibold))
                                            .foregroundStyle(EloquentTheme.googleBlue)
                                        Text("Antigravity & Cursor")
                                            .font(.system(size: 12, weight: .bold))
                                            .foregroundStyle(EloquentTheme.textPrimary)
                                    }
                                    Text("Short queries stay clean questions; complex instructions become structured task specs.")
                                        .font(.system(size: 11.5))
                                        .foregroundStyle(EloquentTheme.textSecondary)
                                }
                                .padding(12)
                                .frame(maxWidth: .infinity, alignment: .leading)
                                .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 12))

                                // Rule 2: Chat & Messaging
                                VStack(alignment: .leading, spacing: 3) {
                                    HStack(spacing: 6) {
                                        Image(systemName: "bubble.left.and.bubble.right.fill")
                                            .font(.system(size: 11, weight: .semibold))
                                            .foregroundStyle(Color(red: 0.12, green: 0.70, blue: 0.35))
                                        Text("Slack & WhatsApp")
                                            .font(.system(size: 12, weight: .bold))
                                            .foregroundStyle(EloquentTheme.textPrimary)
                                    }
                                    Text("Casual, natural messaging voice with fillers removed and zero markdown headers.")
                                        .font(.system(size: 11.5))
                                        .foregroundStyle(EloquentTheme.textSecondary)
                                }
                                .padding(12)
                                .frame(maxWidth: .infinity, alignment: .leading)
                                .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 12))

                                // Rule 3: Mail & Docs
                                VStack(alignment: .leading, spacing: 3) {
                                    HStack(spacing: 6) {
                                        Image(systemName: "envelope.fill")
                                            .font(.system(size: 11, weight: .semibold))
                                            .foregroundStyle(Color.orange)
                                        Text("Mail & Outlook")
                                            .font(.system(size: 12, weight: .bold))
                                            .foregroundStyle(EloquentTheme.textPrimary)
                                    }
                                    Text("Articulate, professional executive tone and polished grammar.")
                                        .font(.system(size: 11.5))
                                        .foregroundStyle(EloquentTheme.textSecondary)
                                }
                                .padding(12)
                                .frame(maxWidth: .infinity, alignment: .leading)
                                .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 12))
                            }

                            HStack(spacing: 6) {
                                Image(systemName: "macbook")
                                    .font(.system(size: 11))
                                    .foregroundStyle(EloquentTheme.textSecondary)
                                Text("Current Active Target:")
                                    .font(.system(size: 11.5, weight: .medium))
                                    .foregroundStyle(EloquentTheme.textSecondary)
                                Text(appState.activeContext.appName.isEmpty ? "Mac System" : "\(appState.activeContext.appName) (\(appState.activeContext.category))")
                                    .font(.system(size: 11.5, weight: .bold, design: .rounded))
                                    .foregroundStyle(EloquentTheme.googleBlue)
                            }
                            .padding(.top, 4)
                        }
                    } else {
                        Text("Disabled: Svaram will strictly apply the manually chosen default style below to all spoken speech.")
                            .font(.system(size: 12))
                            .foregroundStyle(EloquentTheme.textSecondary)
                            .padding(.vertical, 4)
                    }
                }
                .padding(20)
                .background(Color.white, in: RoundedRectangle(cornerRadius: 16, style: .continuous))

                // 4. Prompt Structuring & Default Output Format Card
                VStack(alignment: .leading, spacing: 16) {
                    VStack(alignment: .leading, spacing: 4) {
                        Text("Output Formatting & Style Presets")
                            .font(.system(size: 16, weight: .bold))
                            .foregroundStyle(EloquentTheme.textPrimary)
                        Text("Choose your default dictation mode and customize how Svaram formats speech for each style.")
                            .font(.system(size: 13))
                            .foregroundStyle(EloquentTheme.textSecondary)
                    }

                    if appState.isSmartContextualPolishingEnabled {
                        // Clean, minimal note when Smart Polishing is active
                        HStack(spacing: 12) {
                            Image(systemName: "sparkles")
                                .font(.system(size: 16))
                                .foregroundStyle(EloquentTheme.googleBlue)

                            VStack(alignment: .leading, spacing: 2) {
                                Text("Output styles are managed automatically by Smart Polishing")
                                    .font(.system(size: 13, weight: .semibold))
                                    .foregroundStyle(EloquentTheme.textPrimary)
                                Text("Turn off Smart Polishing to choose manual formatting styles or custom presets.")
                                    .font(.system(size: 12))
                                    .foregroundStyle(EloquentTheme.textSecondary)
                            }

                            Spacer()

                            Button("Turn Off") {
                                withAnimation(.easeInOut(duration: 0.2)) {
                                    appState.isSmartContextualPolishingEnabled = false
                                }
                            }
                            .font(.system(size: 12, weight: .semibold))
                            .foregroundStyle(EloquentTheme.textPrimary)
                            .padding(.horizontal, 12)
                            .padding(.vertical, 6)
                            .background(EloquentTheme.canvasBg, in: Capsule())
                            .overlay(Capsule().strokeBorder(EloquentTheme.pillBorder, lineWidth: 1))
                            .buttonStyle(.plain)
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
                    } else {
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
                                            if mode == .direct {
                                                appState.isStylePresetsExpanded = false
                                                appState.isPromptEditorExpanded = false
                                            }
                                            appState.editingMode = mode
                                            appState.draftInstructionText = appState.instruction(for: mode)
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
                        // Dedicated Direct Transcript Details Card (No style or edit buttons)
                        VStack(alignment: .leading, spacing: 10) {
                            HStack(alignment: .top, spacing: 14) {
                                Image(systemName: "waveform")
                                    .font(.system(size: 18, weight: .medium))
                                    .foregroundStyle(EloquentTheme.googleBlue)
                                    .padding(.top, 2)

                                VStack(alignment: .leading, spacing: 5) {
                                    HStack(spacing: 8) {
                                        Text("Direct Verbatim Transcription")
                                            .font(.system(size: 13.5, weight: .semibold))
                                            .foregroundStyle(EloquentTheme.textPrimary)

                                        Text("0 Rewrite Tokens")
                                            .font(.system(size: 10.5, weight: .semibold))
                                            .foregroundStyle(EloquentTheme.sidebarActiveText)
                                            .padding(.horizontal, 7)
                                            .padding(.vertical, 2)
                                            .background(EloquentTheme.sidebarActivePill, in: Capsule())
                                    }

                                    Text("Delivers raw speech-to-text directly from Gemini 3.5 Transcribe with zero LLM rewriting. No formatting or prompt adjustments are applied, maximizing response speed and eliminating 100% of rewriting token usage.")
                                        .font(.system(size: 12))
                                        .foregroundStyle(EloquentTheme.textSecondary)
                                        .lineSpacing(2)

                                    HStack(spacing: 16) {
                                        HStack(spacing: 4) {
                                            Image(systemName: "bolt.fill")
                                                .font(.system(size: 10))
                                                .foregroundStyle(EloquentTheme.googleBlue)
                                            Text("Fastest Speed")
                                                .font(.system(size: 11, weight: .medium))
                                                .foregroundStyle(EloquentTheme.textSecondary)
                                        }

                                        HStack(spacing: 4) {
                                            Image(systemName: "slash.circle")
                                                .font(.system(size: 10))
                                                .foregroundStyle(EloquentTheme.googleBlue)
                                            Text("No AI Rewriting")
                                                .font(.system(size: 11, weight: .medium))
                                                .foregroundStyle(EloquentTheme.textSecondary)
                                        }

                                        HStack(spacing: 4) {
                                            Image(systemName: "quote.opening")
                                                .font(.system(size: 10))
                                                .foregroundStyle(EloquentTheme.googleBlue)
                                            Text("Pure Spoken Text")
                                                .font(.system(size: 11, weight: .medium))
                                                .foregroundStyle(EloquentTheme.textSecondary)
                                        }
                                    }
                                    .padding(.top, 4)
                                }

                                Spacer()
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
    }

    // MARK: - 5. How It Works Tab (Concise, Non-Technical User Guide)
    private var howItWorksTabView: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 18) {
                Text("How Svaram Works")
                    .font(.system(size: 28, weight: .regular))
                    .foregroundStyle(EloquentTheme.textPrimary)

                Text("Turn your natural spoken thoughts into clear, structured prompts or polished writing anywhere on your computer.")
                    .font(.system(size: 14))
                    .foregroundStyle(EloquentTheme.textSecondary)

                infoCard(
                    title: "Quick Start — Speak Into Any App",
                    body: "Place your cursor in any text box, chat window, email, or document. Press your shortcut key (\(appState.selectedHotkey.displayName)) once and speak naturally—even if you pause or change your mind mid-sentence. When you are done speaking, press the shortcut key again. Svaram stops listening, turns what you said into clean writing or structured prompts, and pastes it right where you are typing."
                )

                infoCard(
                    title: "Record",
                    body: "Use the Record tab when you want to dictate inside Svaram or see your most recent recording at a glance. You can also type or paste rough, unorganized notes into the text box and turn them into a structured prompt with one click."
                )

                infoCard(
                    title: "History",
                    body: "Every dictation you record appears in History so you never lose a thought. On any card, you can click 'See original' to view your exact spoken words, or click the style buttons—Polish, Structured Prompt, Key points, Formal, Short, or Long—to instantly rewrite that recording in a different style."
                )

                infoCard(
                    title: "Dictionaries",
                    body: "Add personal names, company names, project titles, or uncommon words to your Personal Dictionary. Svaram uses this list every time you speak so your important terms are always spelled the way you want."
                )

                infoCard(
                    title: "Settings",
                    body: "Manage everything in one place: save your Gemini API key (Svaram automatically uses Gemini 3.5 Transcribe for speech-to-text and Gemini 3.5 Flash-Lite with minimal thinking for rewriting), choose how your prompts are formatted, customize your keyboard shortcut, and set automatic history expiration (30 Days, 7 Days, 24 Hours, or 1 Hour) so old recordings are cleaned up automatically."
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

    private func infoCard(title: String, body: String) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            Text(title)
                .font(.system(size: 15, weight: .bold))
                .foregroundStyle(EloquentTheme.textPrimary)
            Text(body)
                .font(.system(size: 13.5))
                .foregroundStyle(EloquentTheme.textSecondary)
                .lineSpacing(3)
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

// MARK: - Google AI Edge Eloquent Dictation Card Component (Matches Screenshot Pixel-for-Pixel)
private struct EloquentHistoryCard: View {
    let record: DictationRecord
    let isTransforming: Bool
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
                        Image(systemName: "mic.badge.plus")
                            .font(.system(size: 14.5, weight: .medium))
                            .foregroundStyle(EloquentTheme.textPrimary)
                    }
                    .buttonStyle(.plain)
                    .help("Record new dictation")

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
                    Text("Transforming with Gemini...")
                        .font(.system(size: 13.5, weight: .medium))
                        .foregroundStyle(EloquentTheme.textSecondary)
                }
                .padding(.vertical, 8)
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
