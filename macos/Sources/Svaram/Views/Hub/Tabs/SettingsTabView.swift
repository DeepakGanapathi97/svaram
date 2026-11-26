import SwiftUI
import AppKit

/// Settings screen: Cloud Edge Proxy / BYOK override, AI Engine, Usage Estimator, Modes, Shortcuts, Retention.
public struct SettingsTabView: View {
    @ObservedObject var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        ScrollViewReader { proxy in
            ScrollView {
                VStack(alignment: .leading, spacing: 20) {
                    Text("Settings")
                        .font(SvaramTheme.fontDisplay(size: 28, weight: .bold))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    cloudConnectivityCard
                    aiEngineCard
                    usageEstimatorCard
                    SettingsModeSectionView(appState: appState)
                    historyRetentionCard
                }
                .padding(SvaramTheme.spaceXl)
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
                if appState.isApiKeySaved {
                    appState.isByokKeyOverrideExpanded = true
                }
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

    // MARK: - 1. Cloud Edge Proxy & Optional BYOK Override (TCK-207)
    private var cloudConnectivityCard: some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Svaram Cloud & Gemini API")
                        .font(SvaramTheme.fontSans(size: 16, weight: .bold))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    Text(appState.isApiKeySaved
                         ? "Using your local Keychain Gemini API key directly against Google AI Studio."
                         : "Zero-setup Managed Cloud Proxy active via Svaram Edge Gateway. No local API key required.")
                        .font(SvaramTheme.fontSans(size: 12.5))
                        .foregroundStyle(SvaramTheme.textSecondary)
                }

                Spacer()

                HStack(spacing: 6) {
                    Circle()
                        .fill(appState.isApiKeySaved ? SvaramTheme.statusInfo : SvaramTheme.statusSuccess)
                        .frame(width: 8, height: 8)
                    Text(appState.isApiKeySaved ? "BYOK Direct" : "Managed Edge Proxy")
                        .font(SvaramTheme.fontSans(size: 11.5, weight: .semibold))
                }
                .foregroundStyle(appState.isApiKeySaved ? SvaramTheme.statusInfo : SvaramTheme.statusSuccess)
                .padding(.horizontal, 10)
                .padding(.vertical, 5)
                .background(
                    (appState.isApiKeySaved ? SvaramTheme.statusInfo : SvaramTheme.statusSuccess).opacity(0.14),
                    in: Capsule()
                )
            }

            HStack(spacing: 10) {
                Button {
                    appState.verifyAndSaveApiKey()
                } label: {
                    HStack(spacing: 6) {
                        if case .verifying = appState.apiKeyVerificationState {
                            ProgressView().controlSize(.mini)
                        } else {
                            Image(systemName: "bolt.horizontal.circle.fill")
                        }
                        Text(appState.isApiKeySaved ? "Verify BYOK Connection" : "Test Managed Proxy")
                            .font(SvaramTheme.fontSans(size: 12.5, weight: .semibold))
                    }
                    .foregroundStyle(SvaramTheme.accentOnFill)
                    .padding(.horizontal, 14)
                    .padding(.vertical, 7)
                    .background(SvaramTheme.accentPrimary, in: Capsule())
                }
                .buttonStyle(.plain)

                Button {
                    withAnimation(.easeInOut(duration: 0.2)) {
                        appState.isByokKeyOverrideExpanded.toggle()
                    }
                } label: {
                    HStack(spacing: 5) {
                        Image(systemName: "key.fill")
                            .font(.system(size: 11))
                        Text(appState.isByokKeyOverrideExpanded ? "Hide BYOK Override" : "Optional: Use Own API Key")
                            .font(SvaramTheme.fontSans(size: 12, weight: .medium))
                    }
                    .foregroundStyle(SvaramTheme.textPrimary)
                    .padding(.horizontal, 12)
                    .padding(.vertical, 7)
                    .background(SvaramTheme.surfaceRaisedBg, in: Capsule())
                    .overlay(Capsule().strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1))
                }
                .buttonStyle(.plain)

                Spacer()

                Link("Get Gemini Key ↗", destination: URL(string: "https://aistudio.google.com/app/apikey")!)
                    .font(SvaramTheme.fontSans(size: 12, weight: .semibold))
                    .foregroundStyle(SvaramTheme.accentPrimary)
            }

            verificationStatusBanner

            if appState.isByokKeyOverrideExpanded {
                VStack(alignment: .leading, spacing: 10) {
                    Divider().overlay(SvaramTheme.borderSubtle)

                    if appState.isApiKeySaved {
                        HStack(spacing: 12) {
                            Image(systemName: "lock.shield.fill")
                                .font(.system(size: 16, weight: .semibold))
                                .foregroundStyle(SvaramTheme.statusSuccess)

                            VStack(alignment: .leading, spacing: 2) {
                                Text("Custom API Key Saved in macOS Keychain")
                                    .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                                    .foregroundStyle(SvaramTheme.textPrimary)
                                Text("••••••••••••••••••••••••••••••••")
                                    .font(SvaramTheme.fontMono(size: 12))
                                    .foregroundStyle(SvaramTheme.textMuted)
                            }

                            Spacer()

                            Button {
                                appState.replaceApiKey()
                            } label: {
                                Text("Switch to Managed Proxy")
                                    .font(SvaramTheme.fontSans(size: 12, weight: .semibold))
                                    .foregroundStyle(SvaramTheme.textPrimary)
                                    .padding(.horizontal, 12)
                                    .padding(.vertical, 6)
                                    .background(SvaramTheme.surfaceRaisedBg, in: Capsule())
                                    .overlay(Capsule().strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1))
                            }
                            .buttonStyle(.plain)
                        }
                    } else {
                        HStack(spacing: 8) {
                            SecureField("Optional: Paste Google AI Studio Gemini API Key (AIza...)", text: $appState.apiKey)
                                .textFieldStyle(.plain)
                                .font(SvaramTheme.fontMono(size: 12.5))
                                .foregroundStyle(SvaramTheme.textPrimary)
                                .padding(.horizontal, 12)
                                .padding(.vertical, 9)
                                .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                                .overlay(
                                    RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
                                        .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
                                )

                            Button("Paste") {
                                if let str = NSPasteboard.general.string(forType: .string) {
                                    let trimmed = str.trimmingCharacters(in: .whitespacesAndNewlines)
                                    if !trimmed.isEmpty {
                                        appState.apiKey = trimmed
                                    }
                                }
                            }
                            .font(SvaramTheme.fontSans(size: 12, weight: .semibold))
                            .foregroundStyle(SvaramTheme.textPrimary)
                            .padding(.horizontal, 12)
                            .padding(.vertical, 8)
                            .background(SvaramTheme.surfaceRaisedBg, in: Capsule())
                            .buttonStyle(.plain)

                            Button("Save Key") {
                                appState.verifyAndSaveApiKey()
                            }
                            .font(SvaramTheme.fontSans(size: 12, weight: .semibold))
                            .foregroundStyle(SvaramTheme.accentOnFill)
                            .padding(.horizontal, 14)
                            .padding(.vertical, 8)
                            .background(SvaramTheme.accentPrimary, in: Capsule())
                            .buttonStyle(.plain)
                            .disabled(appState.apiKey.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                        }
                    }
                }
            }
        }
        .padding(20)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    @ViewBuilder
    private var verificationStatusBanner: some View {
        switch appState.apiKeyVerificationState {
        case .idle:
            EmptyView()
        case .verifying:
            HStack(spacing: 8) {
                ProgressView().controlSize(.small)
                Text(appState.isApiKeySaved ? "Verifying API key with Google Gemini API..." : "Checking Managed Edge Proxy connection...")
                    .font(SvaramTheme.fontSans(size: 12))
                    .foregroundStyle(SvaramTheme.textSecondary)
            }
        case .valid(let count):
            HStack(spacing: 6) {
                Image(systemName: "checkmark.circle.fill")
                    .foregroundStyle(SvaramTheme.statusSuccess)
                Text(appState.isApiKeySaved
                     ? "Verified! Direct Gemini API connected (\(count) models available)."
                     : "Verified! Svaram Edge Proxy connected (\(count) models available).")
                    .font(SvaramTheme.fontSans(size: 12, weight: .medium))
                    .foregroundStyle(SvaramTheme.statusSuccess)
            }
        case .invalid(let err):
            HStack(spacing: 6) {
                Image(systemName: "exclamationmark.triangle.fill")
                    .foregroundStyle(SvaramTheme.statusError)
                Text(err)
                    .font(SvaramTheme.fontSans(size: 12, weight: .medium))
                    .foregroundStyle(SvaramTheme.statusError)
                    .lineLimit(2)
            }
        }
    }

    // MARK: - 2. AI Engine Card
    private var aiEngineCard: some View {
        VStack(alignment: .leading, spacing: 12) {
            VStack(alignment: .leading, spacing: 2) {
                Text("AI Engine")
                    .font(SvaramTheme.fontSans(size: 16, weight: .bold))
                    .foregroundStyle(SvaramTheme.textPrimary)
                Text("Single-pass multimodal speech transcription and contextual formatting")
                    .font(SvaramTheme.fontSans(size: 12.5))
                    .foregroundStyle(SvaramTheme.textSecondary)
            }

            HStack(spacing: 12) {
                Circle()
                    .fill(SvaramTheme.accentSubtle)
                    .frame(width: 34, height: 34)
                    .overlay(
                        Image(systemName: "sparkles")
                            .font(.system(size: 14, weight: .semibold))
                            .foregroundStyle(SvaramTheme.accentPrimary)
                    )

                VStack(alignment: .leading, spacing: 2) {
                    Text("Speech & Smart Polishing (24 kbps ADTS AAC + SSE Streaming)")
                        .font(SvaramTheme.fontSans(size: 11.5, weight: .medium))
                        .foregroundStyle(SvaramTheme.textSecondary)
                    Text("Gemini 3.5 Flash-Lite")
                        .font(SvaramTheme.fontSans(size: 13.5, weight: .bold))
                        .foregroundStyle(SvaramTheme.textPrimary)
                }

                Spacer()
            }
            .padding(.horizontal, 14)
            .padding(.vertical, 10)
            .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
        }
        .padding(20)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    // MARK: - 3. Usage & Cost Estimator Card
    private var usageEstimatorCard: some View {
        let tot = appState.totalUsage
        let today = appState.todayUsage
        let curr = appState.selectedCurrency
        let rate = appState.usdToInrRate

        return VStack(alignment: .leading, spacing: 14) {
            HStack(alignment: .top) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Usage & Cost Estimator")
                        .font(SvaramTheme.fontSans(size: 16, weight: .bold))
                        .foregroundStyle(SvaramTheme.textPrimary)
                    Text("Estimated dictation usage and speech metrics")
                        .font(SvaramTheme.fontSans(size: 12.5))
                        .foregroundStyle(SvaramTheme.textSecondary)
                }
                Spacer()

                currencySelectorView

                Button {
                    appState.resetUsage()
                } label: {
                    HStack(spacing: 4) {
                        Image(systemName: "arrow.counterclockwise")
                            .font(.system(size: 11))
                        Text("Reset")
                            .font(SvaramTheme.fontSans(size: 11.5, weight: .semibold))
                    }
                    .foregroundStyle(SvaramTheme.statusError)
                    .padding(.horizontal, 10)
                    .padding(.vertical, 5)
                    .background(SvaramTheme.statusError.opacity(0.12), in: Capsule())
                }
                .buttonStyle(.plain)
            }

            if appState.selectedCurrency == .inr {
                HStack(spacing: 6) {
                    Text(String(format: "1 USD ≈ ₹%.2f INR", appState.usdToInrRate))
                        .font(SvaramTheme.fontMono(size: 11, weight: .medium))
                        .foregroundStyle(SvaramTheme.textSecondary)

                    Button {
                        appState.refreshExchangeRate(force: true)
                    } label: {
                        if appState.isFetchingExchangeRate {
                            ProgressView().controlSize(.mini).scaleEffect(0.65)
                        } else {
                            Image(systemName: "arrow.triangle.2.circlepath")
                                .font(.system(size: 10.5))
                                .foregroundStyle(SvaramTheme.textSecondary)
                        }
                    }
                    .buttonStyle(.plain)
                    .disabled(appState.isFetchingExchangeRate)

                    if let status = appState.exchangeRateFetchStatus {
                        Text("• \(status)")
                            .font(SvaramTheme.fontSans(size: 10.5))
                            .foregroundStyle(SvaramTheme.textMuted)
                    }
                    Spacer()
                }
            }

            HStack(spacing: 12) {
                metricBox(
                    label: "Today (\(curr.code))",
                    value: today.formattedCost(currency: curr, usdToInrRate: rate),
                    subtext: "\(today.formattedDuration) • \(today.sessionCount) sessions today"
                )
                metricBox(
                    label: "All-Time Total (\(curr.code))",
                    value: tot.formattedCost(currency: curr, usdToInrRate: rate),
                    subtext: "\(tot.formattedDuration) • \(tot.sessionCount) sessions"
                )
                metricBox(
                    label: "Words Spoken & Pace",
                    value: tot.formattedWords,
                    subtext: "\(tot.formattedWPM) pace • \(tot.sessionCount) sessions"
                )
            }

            Divider().overlay(SvaramTheme.borderSubtle)

            Toggle(isOn: $appState.showDailyStatistics) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Show Today's Usage in Sidebar")
                        .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                        .foregroundStyle(SvaramTheme.textPrimary)
                    Text("Display live speech duration and cost in the sidebar, or show your active shortcut key instead.")
                        .font(SvaramTheme.fontSans(size: 11.5))
                        .foregroundStyle(SvaramTheme.textSecondary)
                }
            }
            .toggleStyle(.switch)
            .tint(SvaramTheme.accentPrimary)
        }
        .padding(20)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
        .id("usage_cost_estimator_section")
    }

    private var currencySelectorView: some View {
        HStack(spacing: 4) {
            ForEach(UsageCurrency.allCases) { curr in
                let isSelected = (appState.selectedCurrency == curr)
                Button {
                    appState.selectedCurrency = curr
                    if curr == .inr {
                        appState.refreshExchangeRate(force: false)
                    }
                } label: {
                    Text("\(curr.symbol) \(curr.code)")
                        .font(SvaramTheme.fontSans(size: 11, weight: isSelected ? .bold : .medium))
                        .foregroundStyle(isSelected ? SvaramTheme.accentOnFill : SvaramTheme.textSecondary)
                        .padding(.horizontal, 9)
                        .padding(.vertical, 4)
                        .background(
                            Capsule().fill(isSelected ? SvaramTheme.accentPrimary : SvaramTheme.surfaceRaisedBg)
                        )
                }
                .buttonStyle(.plain)
            }
        }
    }

    private func metricBox(label: String, value: String, subtext: String) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            Text(label)
                .font(SvaramTheme.fontSans(size: 11, weight: .medium))
                .foregroundStyle(SvaramTheme.textSecondary)
            Text(value)
                .font(SvaramTheme.fontMono(size: 19, weight: .bold))
                .foregroundStyle(SvaramTheme.textPrimary)
            Text(subtext)
                .font(SvaramTheme.fontSans(size: 11))
                .foregroundStyle(SvaramTheme.textMuted)
        }
        .padding(14)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
    }

    // MARK: - 4. History Retention Card
    private var historyRetentionCard: some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack {
                VStack(alignment: .leading, spacing: 2) {
                    Text("History Auto-Cleanup & Expiration")
                        .font(SvaramTheme.fontSans(size: 16, weight: .bold))
                        .foregroundStyle(SvaramTheme.textPrimary)
                    Text("Choose how long recorded prompts stay in your history before being automatically deleted.")
                        .font(SvaramTheme.fontSans(size: 12.5))
                        .foregroundStyle(SvaramTheme.textSecondary)
                }

                Spacer()

                if !appState.history.isEmpty {
                    Button {
                        appState.clearHistory()
                    } label: {
                        Text("Clear All (\(appState.history.count))")
                            .font(SvaramTheme.fontSans(size: 12, weight: .semibold))
                            .foregroundStyle(SvaramTheme.statusError)
                            .padding(.horizontal, 12)
                            .padding(.vertical, 6)
                            .background(SvaramTheme.statusError.opacity(0.12), in: Capsule())
                    }
                    .buttonStyle(.plain)
                }
            }

            FlowLayout(horizontalSpacing: 8, verticalSpacing: 8) {
                ForEach(HistoryRetentionOption.allCases) { option in
                    let isSelected = (appState.historyRetention == option)
                    Button {
                        appState.historyRetention = option
                    } label: {
                        HStack(spacing: 6) {
                            Image(systemName: "clock.badge.checkmark")
                                .font(.system(size: 12, weight: .semibold))
                            Text(option.displayName)
                                .font(SvaramTheme.fontSans(size: 13, weight: isSelected ? .semibold : .medium))
                        }
                        .foregroundStyle(isSelected ? SvaramTheme.accentOnFill : SvaramTheme.textPrimary)
                        .padding(.horizontal, 14)
                        .padding(.vertical, 7)
                        .background(
                            Capsule().fill(isSelected ? SvaramTheme.accentPrimary : SvaramTheme.surfaceRaisedBg)
                        )
                        .overlay(
                            Capsule().strokeBorder(isSelected ? Color.clear : SvaramTheme.borderSubtle, lineWidth: 1)
                        )
                    }
                    .buttonStyle(.plain)
                }
            }

            Text(appState.historyRetention.summaryDescription)
                .font(SvaramTheme.fontSans(size: 12))
                .foregroundStyle(SvaramTheme.textMuted)
        }
        .padding(20)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }
}
