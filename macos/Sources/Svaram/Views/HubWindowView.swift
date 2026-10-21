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
            // Top Brand Header: App Icon + Svaram Wordmark
            HStack(spacing: 12) {
                appIconView

                Text("Svaram")
                    .font(.system(size: 24, weight: .bold, design: .rounded))
                    .foregroundStyle(EloquentTheme.textPrimary)
            }
            .padding(.horizontal, 22)
            .padding(.top, 26)
            .padding(.bottom, 24)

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
        }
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
                    // Active Shortcut Indicator & Live Voice Balance Pill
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

                        // Live Voice Time Remaining Pill (Always visible to user)
                        if !appState.isDeveloperByokEnabled {
                            Button {
                                appState.selectedTab = .settings
                            } label: {
                                HStack(spacing: 6) {
                                    Image(systemName: appState.walletState.freeRequestsLeft > 0 ? "gift.fill" : "timer")
                                        .font(.system(size: 11))
                                        .foregroundStyle(appState.walletState.hasUsableBalance ? EloquentTheme.googleBlue : Color.orange)
                                    Text(appState.walletState.remainingTimeSummary)
                                        .font(.system(size: 12.5, weight: .semibold))
                                        .foregroundStyle(EloquentTheme.textPrimary)
                                }
                                .padding(.horizontal, 12)
                                .padding(.vertical, 6)
                                .background(EloquentTheme.badgeCardBg, in: Capsule())
                                .overlay(
                                    Capsule().strokeBorder(EloquentTheme.pillBorder, lineWidth: 1)
                                )
                            }
                            .buttonStyle(.plain)
                            .help("Voice dictation balance remaining. Click to view account wallet.")
                        }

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

                        HStack(spacing: 8) {
                            ForEach(OutputMode.allCases) { mode in
                                let isSelected = (appState.selectedMode == mode)
                                Button {
                                    appState.selectedMode = mode
                                } label: {
                                    Text(mode.title)
                                        .font(.system(size: 13, weight: .medium))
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

                // 1. Svaram Account & Pay-As-You-Go Wallet Card
                VStack(alignment: .leading, spacing: 16) {
                    HStack {
                        VStack(alignment: .leading, spacing: 3) {
                            Text("Svaram Account & Wallet")
                                .font(.system(size: 16, weight: .bold))
                                .foregroundStyle(EloquentTheme.textPrimary)
                            Text("1 Credit = 1 Minute of voice or 10 style rewrites (0.10 credits / 10 paise). Credits never expire.")
                                .font(.system(size: 12.5))
                                .foregroundStyle(EloquentTheme.textSecondary)
                        }
                        Spacer()

                        if appState.walletState.isAuthenticated {
                            Button {
                                appState.signOut()
                            } label: {
                                Text("Sign Out")
                                    .font(.system(size: 11.5, weight: .semibold))
                                    .foregroundStyle(EloquentTheme.textSecondary)
                                    .padding(.horizontal, 10)
                                    .padding(.vertical, 4)
                                    .background(EloquentTheme.canvasBg, in: Capsule())
                            }
                            .buttonStyle(.plain)
                        }
                    }

                    if !appState.walletState.isAuthenticated {
                        // Guest / Welcome Trial State
                        VStack(alignment: .leading, spacing: 14) {
                            HStack(spacing: 12) {
                                Image(systemName: "gift.fill")
                                    .font(.system(size: 20))
                                    .foregroundStyle(EloquentTheme.googleBlue)

                                VStack(alignment: .leading, spacing: 2) {
                                    Text("10 Free Dictations Included")
                                        .font(.system(size: 14, weight: .semibold))
                                        .foregroundStyle(EloquentTheme.textPrimary)
                                    Text("Speak naturally into Slack, Cursor, Notes, or any app right now.")
                                        .font(.system(size: 12))
                                        .foregroundStyle(EloquentTheme.textSecondary)
                                }
                                Spacer()
                            }
                            .padding(14)
                            .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 12))

                            HStack(spacing: 12) {
                                Button {
                                    if let url = URL(string: "https://svaram-app.vercel.app") {
                                        NSWorkspace.shared.open(url)
                                    }
                                } label: {
                                    HStack(spacing: 6) {
                                        Image(systemName: "person.crop.circle.badge.plus")
                                            .font(.system(size: 13, weight: .semibold))
                                        Text("Sign in with Google")
                                            .font(.system(size: 13, weight: .semibold))
                                    }
                                    .foregroundStyle(.white)
                                    .padding(.horizontal, 18)
                                    .frame(height: 38)
                                    .background(Capsule().fill(Color(red: 0.07, green: 0.07, blue: 0.07)))
                                }
                                .buttonStyle(.plain)

                                Text("Syncs your credits securely across all your Macs.")
                                    .font(.system(size: 11.5))
                                    .foregroundStyle(EloquentTheme.textSecondary)
                            }
                        }
                    } else {
                        // Authenticated Wallet State
                        VStack(alignment: .leading, spacing: 14) {
                            HStack(spacing: 14) {
                                Image(systemName: "person.circle.fill")
                                    .font(.system(size: 28))
                                    .foregroundStyle(EloquentTheme.googleBlue)

                                VStack(alignment: .leading, spacing: 2) {
                                    Text(appState.walletState.email.isEmpty ? "Connected Account" : appState.walletState.email)
                                        .font(.system(size: 13.5, weight: .semibold))
                                        .foregroundStyle(EloquentTheme.textPrimary)

                                    if appState.walletState.freeRequestsLeft > 0 || appState.walletState.freeTransformsLeft > 0 {
                                        HStack(spacing: 8) {
                                            if appState.walletState.freeRequestsLeft > 0 {
                                                HStack(spacing: 4) {
                                                    Image(systemName: "gift.fill")
                                                        .font(.system(size: 10))
                                                        .foregroundStyle(EloquentTheme.googleGreen)
                                                    Text("\(appState.walletState.freeRequestsLeft) Free Dictations")
                                                        .font(.system(size: 11.5, weight: .bold))
                                                        .foregroundStyle(EloquentTheme.googleGreen)
                                                }
                                            }
                                            if appState.walletState.freeTransformsLeft > 0 {
                                                HStack(spacing: 4) {
                                                    Image(systemName: "wand.and.stars")
                                                        .font(.system(size: 10))
                                                        .foregroundStyle(EloquentTheme.googleBlue)
                                                    Text("\(appState.walletState.freeTransformsLeft) Free Rewrites")
                                                        .font(.system(size: 11.5, weight: .bold))
                                                        .foregroundStyle(EloquentTheme.googleBlue)
                                                }
                                            }
                                        }
                                    } else {
                                        Text(appState.walletState.formattedBalance)
                                            .font(.system(size: 12, weight: .semibold))
                                            .foregroundStyle(EloquentTheme.textSecondary)
                                    }
                                }

                                Spacer()

                                Button {
                                    Task { await appState.refreshWalletStatus() }
                                } label: {
                                    Image(systemName: "arrow.clockwise")
                                        .font(.system(size: 12, weight: .semibold))
                                        .foregroundStyle(appState.isRefreshingWallet ? EloquentTheme.googleBlue : EloquentTheme.textSecondary)
                                        .rotationEffect(.degrees(appState.isRefreshingWallet ? 360 : 0))
                                        .animation(appState.isRefreshingWallet ? .linear(duration: 0.7).repeatForever(autoreverses: false) : .default, value: appState.isRefreshingWallet)
                                        .padding(8)
                                        .background(EloquentTheme.canvasBg, in: Circle())
                                }
                                .buttonStyle(.plain)
                                .disabled(appState.isRefreshingWallet)
                                .help("Sync latest wallet balance from cloud")
                            }
                            .padding(14)
                            .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 12))

                            // Balance & Speech Time Metrics Grid
                            HStack(spacing: 20) {
                                VStack(alignment: .leading, spacing: 3) {
                                    Text("Voice Balance")
                                        .font(.system(size: 11, weight: .semibold))
                                        .foregroundStyle(EloquentTheme.textSecondary)
                                    Text(appState.walletState.freeRequestsLeft > 0 ? "\(appState.walletState.freeRequestsLeft) free dictations" : "\(appState.walletState.remainingMinutesInt) minutes")
                                        .font(.system(size: 14, weight: .bold))
                                        .foregroundStyle(EloquentTheme.textPrimary)
                                }

                                Divider().frame(height: 24)

                                VStack(alignment: .leading, spacing: 3) {
                                    Text("Dictation Time")
                                        .font(.system(size: 11, weight: .semibold))
                                        .foregroundStyle(EloquentTheme.textSecondary)
                                    Text(appState.walletState.hoursAndMinutesDescription)
                                        .font(.system(size: 14, weight: .bold))
                                        .foregroundStyle(EloquentTheme.textPrimary)
                                }

                                Divider().frame(height: 24)

                                VStack(alignment: .leading, spacing: 3) {
                                    Text("Estimated Words")
                                        .font(.system(size: 11, weight: .semibold))
                                        .foregroundStyle(EloquentTheme.textSecondary)
                                    Text(appState.walletState.estimatedWordsDescription)
                                        .font(.system(size: 14, weight: .bold))
                                        .foregroundStyle(EloquentTheme.textPrimary)
                                }
                            }
                            .padding(.horizontal, 14)
                            .padding(.vertical, 10)
                            .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 10))

                            // Top-Up Credit Packs
                            VStack(alignment: .leading, spacing: 8) {
                                Text("Add Minutes / Credits")
                                    .font(.system(size: 13, weight: .bold))
                                    .foregroundStyle(EloquentTheme.textPrimary)

                                HStack(spacing: 10) {
                                    ForEach(TopUpPack.availablePacks) { pack in
                                        Button {
                                            appState.topUp(packId: pack.id)
                                        } label: {
                                            VStack(alignment: .leading, spacing: 6) {
                                                HStack {
                                                    Text("₹\(pack.amountInr)")
                                                        .font(.system(size: 16, weight: .bold))
                                                        .foregroundStyle(EloquentTheme.textPrimary)
                                                    Spacer()
                                                    Text(pack.badge)
                                                        .font(.system(size: 10, weight: .bold))
                                                        .foregroundStyle(pack.isRecommended ? Color(red: 0.08, green: 0.50, blue: 0.24) : EloquentTheme.textSecondary)
                                                        .padding(.horizontal, 6)
                                                        .padding(.vertical, 2)
                                                        .background(pack.isRecommended ? Color(red: 0.86, green: 0.96, blue: 0.89) : EloquentTheme.canvasBg, in: Capsule())
                                                }

                                                Text("\(pack.credits) Minutes")
                                                    .font(.system(size: 12.5, weight: .semibold))
                                                    .foregroundStyle(EloquentTheme.textPrimary)

                                                Text(pack.subtitle)
                                                    .font(.system(size: 10.5))
                                                    .foregroundStyle(EloquentTheme.textSecondary)
                                                    .lineLimit(2)
                                            }
                                            .padding(12)
                                            .frame(maxWidth: .infinity, alignment: .leading)
                                            .background(
                                                RoundedRectangle(cornerRadius: 12)
                                                    .fill(pack.isRecommended ? EloquentTheme.badgeCardBg : Color.white)
                                            )
                                            .overlay(
                                                RoundedRectangle(cornerRadius: 12)
                                                    .strokeBorder(pack.isRecommended ? EloquentTheme.googleBlue.opacity(0.4) : EloquentTheme.pillBorder, lineWidth: 1)
                                            )
                                        }
                                        .buttonStyle(.plain)
                                    }
                                }
                            }
                        }
                    }
                }
                .padding(22)
                .background(Color.white, in: RoundedRectangle(cornerRadius: 16, style: .continuous))

                // 3. Prompt Structuring & Default Output Format Card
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

                    // B. Compact Active Style Summary Card (Shows default/current behavior cleanly)
                    let activePresets = ModeStylePreset.presets(for: appState.selectedMode)
                    let currentPresetId = appState.selectedPresetId(for: appState.selectedMode)
                    let activePreset = appState.activePreset(for: appState.selectedMode)

                    VStack(alignment: .leading, spacing: 10) {
                        HStack(alignment: .top, spacing: 12) {
                            Image(systemName: "wand.and.stars")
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
                                    withAnimation(.spring(response: 0.32, dampingFraction: 0.82)) {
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
                                    withAnimation(.spring(response: 0.32, dampingFraction: 0.82)) {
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
                                        withAnimation(.spring(response: 0.32, dampingFraction: 0.82)) {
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
                            .transition(.asymmetric(
                                insertion: .opacity.combined(with: .move(edge: .top)),
                                removal: .opacity.combined(with: .move(edge: .top))
                            ))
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
                                        withAnimation(.spring(response: 0.32, dampingFraction: 0.82)) {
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
                                        withAnimation(.spring(response: 0.32, dampingFraction: 0.82)) {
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
                            .transition(.asymmetric(
                                insertion: .opacity.combined(with: .move(edge: .top)),
                                removal: .opacity.combined(with: .move(edge: .top))
                            ))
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

                // 5. Developer Options (Bring Your Own Key)
                DisclosureGroup(isExpanded: $appState.isDeveloperByokEnabled) {
                    VStack(alignment: .leading, spacing: 14) {
                        Text("Connect your personal Google AI Studio key directly. When enabled, Svaram bypasses the managed wallet and connects directly using your personal Gemini API quota.")
                            .font(.system(size: 12.5))
                            .foregroundStyle(EloquentTheme.textSecondary)

                        HStack(spacing: 10) {
                            SecureField("Paste AIzaSy... personal Gemini API key", text: $appState.apiKey)
                                .textFieldStyle(.plain)
                                .font(.system(size: 13, design: .monospaced))
                                .padding(.horizontal, 14)
                                .frame(height: 38)
                                .background(EloquentTheme.canvasBg, in: RoundedRectangle(cornerRadius: 8))

                            Button {
                                appState.verifyAndSaveApiKey()
                            } label: {
                                HStack(spacing: 5) {
                                    if appState.apiKeyVerificationState == .verifying {
                                        ProgressView().controlSize(.small)
                                    }
                                    Text("Save Key")
                                        .font(.system(size: 12.5, weight: .semibold))
                                }
                                .foregroundStyle(.white)
                                .padding(.horizontal, 14)
                                .frame(height: 38)
                                .background(Capsule().fill(Color(red: 0.07, green: 0.07, blue: 0.07)))
                            }
                            .buttonStyle(.plain)
                        }

                        if appState.isApiKeySaved {
                            HStack(spacing: 6) {
                                Image(systemName: "checkmark.circle.fill")
                                    .foregroundStyle(.green)
                                Text("Personal key active and saved in macOS Keychain")
                                    .font(.system(size: 12, weight: .medium))
                                    .foregroundStyle(.green)
                            }
                        }
                    }
                    .padding(.top, 10)
                } label: {
                    HStack(spacing: 8) {
                        Image(systemName: "curlybraces")
                            .font(.system(size: 13))
                            .foregroundStyle(EloquentTheme.textSecondary)
                        Text("Developer Mode — Bring Your Own Gemini Key")
                            .font(.system(size: 13, weight: .semibold))
                            .foregroundStyle(EloquentTheme.textPrimary)
                        Spacer()
                        Text(appState.isDeveloperByokEnabled ? "Enabled" : "Off")
                            .font(.system(size: 11.5, weight: .medium))
                            .foregroundStyle(appState.isDeveloperByokEnabled ? EloquentTheme.googleBlue : EloquentTheme.textSecondary)
                    }
                }
                .padding(20)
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
                    body: "Manage everything in one place: save your Gemini API key, pick your preferred model (Gemini 3.5 Transcribe is recommended for the best transcription accuracy), choose how your prompts are formatted, customize your keyboard shortcut, and set automatic history expiration (30 Days, 7 Days, 24 Hours, or 1 Hour) so old recordings are cleaned up automatically."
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
    // MARK: - App Icon Rendering (Icon Left of Svaram Title)
    private var appIconView: some View {
        Group {
            if let img = loadAppIconImage() {
                Image(nsImage: img)
                    .resizable()
                    .aspectRatio(contentMode: .fit)
            } else {
                SvaramVectorIconView()
            }
        }
        .frame(width: 30, height: 30)
        .clipShape(RoundedRectangle(cornerRadius: 7, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: 7, style: .continuous)
                .strokeBorder(Color.white.opacity(0.2), lineWidth: 0.8)
        )
        .shadow(color: Color.black.opacity(0.12), radius: 2.5, x: 0, y: 1.5)
    }

    private func loadAppIconImage() -> NSImage? {
        if let img = NSImage(named: "AppIcon"), img.isValid {
            return img
        }
        if let resPath = Bundle.main.path(forResource: "AppIcon", ofType: "icns"),
           let img = NSImage(contentsOfFile: resPath), img.isValid {
            return img
        }
        if let resPath = Bundle.main.path(forResource: "AppIcon", ofType: "png"),
           let img = NSImage(contentsOfFile: resPath), img.isValid {
            return img
        }
        if let img = NSImage(contentsOfFile: "assets/icons/svaram-icon-1024.png"), img.isValid {
            return img
        }
        let appIcon = NSApplication.shared.applicationIconImage
        if appIcon.isValid && appIcon.size.width > 0 {
            return appIcon
        }
        return nil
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
                    // Order pills starting with Polish & Structured Prompt, then Key points, Formal, Short, Long
                    ForEach([OutputMode.polish, .structuredPrompt, .keyPoints, .formal, .short, .long]) { mode in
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


// MARK: - Svaram Vector Icon View (Pixel-perfect tactile obsidian squircle + waveform)
public struct SvaramVectorIconView: View {
    public init() {}

    public var body: some View {
        ZStack {
            LinearGradient(
                colors: [Color(red: 0.11, green: 0.11, blue: 0.14), Color(red: 0.05, green: 0.05, blue: 0.07)],
                startPoint: .top,
                endPoint: .bottom
            )

            HStack(spacing: 2.2) {
                RoundedRectangle(cornerRadius: 1.5)
                    .fill(Color(red: 0.94, green: 0.94, blue: 0.96))
                    .frame(width: 2.6, height: 9.5)
                RoundedRectangle(cornerRadius: 1.5)
                    .fill(Color(red: 0.94, green: 0.94, blue: 0.96))
                    .frame(width: 2.6, height: 16.0)
                RoundedRectangle(cornerRadius: 1.5)
                    .fill(Color(red: 0.94, green: 0.94, blue: 0.96))
                    .frame(width: 2.6, height: 21.0)
                RoundedRectangle(cornerRadius: 1.5)
                    .fill(
                        LinearGradient(
                            colors: [Color(red: 0.98, green: 0.75, blue: 0.14), Color(red: 0.96, green: 0.62, blue: 0.04)],
                            startPoint: .top,
                            endPoint: .bottom
                        )
                    )
                    .frame(width: 2.6, height: 15.0)
                RoundedRectangle(cornerRadius: 1.5)
                    .fill(Color(red: 0.94, green: 0.94, blue: 0.96))
                    .frame(width: 2.6, height: 8.5)
            }
        }
    }
}
