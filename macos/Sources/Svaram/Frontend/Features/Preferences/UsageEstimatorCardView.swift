import SwiftUI
import SvaramModels
import SvaramState
import SvaramDesign
import SvaramComponents

/// Displays daily and cumulative usage cost, speech pace (WPM), currency selector, and top-bar telemetry toggle.
public struct UsageEstimatorCardView: View {
    @ObservedObject public var appState: AppState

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
                    HStack(spacing: SvaramTokens.spaceXs) {
                        ForEach(UsageCurrency.allCases) { option in
                            let isSel = (appState.selectedCurrency == option)
                            Button {
                                appState.selectedCurrency = option
                            } label: {
                                Text(option.displayName)
                                    .font(SvaramFonts.monoMetaStrong)
                                    .foregroundStyle(isSel ? SvaramTokens.textPrimary : SvaramTokens.textSecondary)
                                    .padding(.horizontal, SvaramTokens.spaceSm)
                                    .frame(height: 24)
                                    .background(
                                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                            .fill(isSel ? SvaramTokens.bgSurface : Color.clear)
                                    )
                                    .overlay(
                                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                            .strokeBorder(isSel ? SvaramTokens.borderStrong : Color.clear, lineWidth: 1)
                                    )
                            }
                            .buttonStyle(.svaram)
                        }
                    }
                    .padding(SvaramTokens.spaceXs)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                            .fill(SvaramTokens.bgCanvas)
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                            .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                    )

                    Button {
                        appState.resetUsage()
                    } label: {
                        Text("Reset")
                            .font(SvaramFonts.captionStrong)
                            .foregroundStyle(SvaramTokens.statusErrorInk)
                            .padding(.horizontal, SvaramTokens.spaceMd)
                            .frame(height: 32)
                            .background(
                                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                    .fill(SvaramTokens.statusErrorWash)
                            )
                            .overlay(
                                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                    .strokeBorder(SvaramTokens.statusError.opacity(0.22), lineWidth: 1)
                            )
                    }
                    .buttonStyle(.svaram)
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
                .font(SvaramFonts.captionStrong)
                .monospacedDigit()
                .foregroundStyle(SvaramTokens.statusSuccessInk)
                .padding(.horizontal, SvaramTokens.spaceMd)
                .padding(.vertical, SvaramTokens.spaceSm)
                .frame(maxWidth: .infinity, alignment: .leading)
                .background(
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .fill(SvaramTokens.statusSuccessWash.opacity(0.75))
                )
                .overlay(
                    RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                        .strokeBorder(SvaramTokens.statusSuccess.opacity(0.25), lineWidth: 1)
                )

            HStack(spacing: SvaramTokens.spaceLg) {
                Text("Show today's usage in the toolbar")
                    .font(SvaramFonts.control)
                    .foregroundStyle(SvaramTokens.textPrimary)
                Spacer(minLength: SvaramTokens.spaceLg)
                Toggle("Show today's usage in the toolbar", isOn: $appState.showDailyStatistics)
                    .labelsHidden()
                    .toggleStyle(.switch)
                    .controlSize(.small)
                    .tint(SvaramTokens.accentPrimary)
            }
        }
        .svaramPreferencesCard()
    }

    private func statTile(title: String, value: String, sub: String, isGreen: Bool) -> some View {
        VStack(alignment: .leading, spacing: SvaramTokens.spaceXs) {
            Text(title)
                .font(SvaramFonts.captionStrong)
                .foregroundStyle(SvaramTokens.textMuted)
            Text(value)
                .font(SvaramFonts.monoFigure)
                .foregroundStyle(isGreen ? SvaramTokens.statusSuccessInk : SvaramTokens.textPrimary)
            Text(sub)
                .font(SvaramFonts.monoMeta)
                .foregroundStyle(SvaramTokens.textMuted)
                .lineLimit(1)
        }
        .padding(SvaramTokens.spaceMd)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .fill(SvaramTokens.bgSurfaceSubtle)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTokens.controlRadius, style: .continuous)
                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
        )
    }
}
