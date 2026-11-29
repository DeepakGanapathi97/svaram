import SwiftUI
import SvaramModels
import SvaramState
import SvaramDesign
import SvaramComponents

/// Displays daily and cumulative usage cost, speech pace (WPM), currency selector, and top-bar telemetry toggle.
public struct UsageEstimatorCardView: View {
    @ObservedObject public var appState: AppState
    @StateObject private var confirmReset = PreferencesConfirmationModel()

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        let tot = appState.totalUsage
        let today = appState.todayUsage
        let curr = appState.selectedCurrency
        let rate = appState.usdToInrRate

        VStack(alignment: .leading, spacing: SvaramTokens.spaceMd) {
            HStack(alignment: .top) {
                VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
                    Text("Usage")
                        .font(SvaramFonts.cardTitle)
                        .foregroundStyle(SvaramTokens.textPrimary)

                    HStack(spacing: SvaramTokens.spaceSm) {
                        let regionPrefix = UsageCurrency.isDeviceInIndia ? "India (en_IN) · " : ""
                        Text(curr == .inr ? "\(regionPrefix)1 USD ≈ ₹\(String(format: "%.2f", rate)) INR" : "Estimated cost and speaking pace")
                            .font(SvaramFonts.sans(12, weight: .regular))
                            .monospacedDigit()
                            .foregroundStyle(SvaramTokens.textSecondary)

                        if curr == .inr {
                            Button {
                                appState.refreshExchangeRate(force: true)
                            } label: {
                                if appState.isFetchingExchangeRate {
                                    ProgressView()
                                        .controlSize(.mini)
                                        .scaleEffect(0.6)
                                } else {
                                    SvaramIcon(.refresh, size: 12)
                                        .foregroundStyle(SvaramTokens.textMuted)
                                }
                            }
                            .buttonStyle(.svaram(.text))
                            .disabled(appState.isFetchingExchangeRate)
                        }
                    }
                }

                Spacer()

                HStack(spacing: SvaramTokens.spaceSm) {
                    SvaramSegmentedTrack {
                        ForEach(UsageCurrency.allCases) { option in
                            Button {
                                appState.selectedCurrency = option
                            } label: {
                                SvaramSegmentLabel(option.code, isSelected: appState.selectedCurrency == option)
                            }
                            .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius - 2)))
                        }
                    }
                    .fixedSize()

                    Button {
                        confirmReset.isConfirming = true
                    } label: {
                        SvaramButtonLabel("Reset")
                    }
                    .buttonStyle(.svaram)
                    .help("Reset usage totals")
                }
            }

            HStack(spacing: SvaramTokens.spaceSm) {
                statTile(
                    title: "Today (\(curr.code))",
                    value: today.formattedCost(currency: curr, usdToInrRate: rate),
                    sub: "\(today.formattedDuration) · \(today.sessionCount) sessions",
                    isGreen: false
                )
                statTile(
                    title: "All-Time (\(curr.code))",
                    value: tot.formattedCost(currency: curr, usdToInrRate: rate),
                    sub: "\(tot.formattedDuration) · \(tot.sessionCount) sessions",
                    isGreen: false
                )
                statTile(
                    title: "Pace",
                    value: tot.formattedWPM,
                    sub: "\(tot.formattedWords)",
                    isGreen: true
                )
            }

            Text("Natural speech averages ~130 to 160 WPM, about 3× faster than typing")
                .font(SvaramFonts.caption)
                .foregroundStyle(SvaramTokens.textMuted)

            HStack(spacing: SvaramTokens.spaceLg) {
                Text("Show today's usage in the toolbar")
                    .font(SvaramFonts.control)
                    .foregroundStyle(SvaramTokens.textPrimary)
                Spacer(minLength: SvaramTokens.spaceLg)
                Toggle("Show today's usage in the toolbar", isOn: $appState.showDailyStatistics)
                    .labelsHidden()
                    .toggleStyle(.switch)
                    .controlSize(.small)
                    .tint(SvaramTokens.accentStrong)
            }
        }
        .svaramPreferencesCard()
        .confirmationDialog("Reset usage totals?", isPresented: $confirmReset.isConfirming) {
            Button("Reset Usage", role: .destructive) { appState.resetUsage() }
            Button("Cancel", role: .cancel) {}
        } message: {
            Text("Today and all-time cost and pace start again from zero. Transcripts are not affected.")
        }
    }

    private func statTile(title: String, value: String, sub: String, isGreen: Bool) -> some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
            Text(title)
                .font(SvaramFonts.captionStrong)
                .foregroundStyle(SvaramTokens.textMuted)
            Text(value)
                .font(SvaramFonts.figure)
                .foregroundStyle(SvaramTokens.textPrimary)
            Text(sub)
                .font(SvaramFonts.caption.monospacedDigit())
                .foregroundStyle(SvaramTokens.textMuted)
                .lineLimit(1)
        }
        .padding(SvaramTokens.spaceMd)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .fill(SvaramTokens.bgInset)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderHairline, lineWidth: 1)
        )
    }
}
