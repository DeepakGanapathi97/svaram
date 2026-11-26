import SwiftUI
import AppKit

/// Left navigation sidebar for Svaram's Hub window using UDS v2.0.0 semantic tokens.
public struct HubSidebarView: View {
    @ObservedObject var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            brandHeader
                .padding(.horizontal, 22)
                .padding(.top, 26)
                .padding(.bottom, 22)

            navigationItems
                .padding(.horizontal, 14)

            Spacer()

            if appState.showDailyStatistics {
                sidebarUsageCard
                    .padding(.horizontal, 14)
                    .padding(.bottom, 16)
                    .transition(.opacity.combined(with: .scale(scale: 0.98)))
            } else {
                sidebarShortcutFooter
                    .padding(.horizontal, 14)
                    .padding(.bottom, 16)
                    .transition(.opacity.combined(with: .scale(scale: 0.98)))
            }
        }
        .frame(width: 248)
        .background(SvaramTheme.surfaceBg)
    }

    private var brandHeader: some View {
        HStack(spacing: 11) {
            appIconView
            Text("Svaram")
                .font(SvaramTheme.fontDisplay(size: 24, weight: .bold))
                .foregroundStyle(SvaramTheme.textPrimary)
        }
    }

    private var appIconView: some View {
        ZStack {
            RoundedRectangle(cornerRadius: 9, style: .continuous)
                .fill(SvaramTheme.pillBg)
                .frame(width: 32, height: 32)
                .overlay(
                    RoundedRectangle(cornerRadius: 9, style: .continuous)
                        .strokeBorder(SvaramTheme.borderStrong.opacity(0.6), lineWidth: 1)
                )

            SvaramWaveformLogo(barColor: .white, centerAccent: SvaramTheme.accentAmber)
        }
    }

    private var navigationItems: some View {
        VStack(alignment: .leading, spacing: 6) {
            ForEach(HubTab.allCases, id: \.self) { tab in
                let isSelected = (appState.selectedTab == tab)
                Button {
                    appState.selectedTab = tab
                } label: {
                    HStack(spacing: 12) {
                        Image(systemName: tab.icon)
                            .font(.system(size: 14.5, weight: isSelected ? .semibold : .regular))
                            .frame(width: 22)
                            .foregroundStyle(isSelected ? SvaramTheme.accentOnFill : SvaramTheme.textSecondary)

                        Text(tab.rawValue)
                            .font(SvaramTheme.fontSans(size: 13.5, weight: isSelected ? .semibold : .medium))
                            .foregroundStyle(isSelected ? SvaramTheme.accentOnFill : SvaramTheme.textSecondary)

                        Spacer()
                    }
                    .padding(.horizontal, 14)
                    .padding(.vertical, 10)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTheme.controlRadius, style: .continuous)
                            .fill(isSelected ? SvaramTheme.accentPrimary : Color.clear)
                    )
                    .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
            }
        }
    }

    private var sidebarUsageCard: some View {
        let usage = appState.todayUsage
        let curr = appState.selectedCurrency
        let rate = appState.usdToInrRate

        return Button {
            appState.navigateToUsageSettings()
        } label: {
            VStack(alignment: .leading, spacing: 7) {
                HStack(spacing: 5) {
                    Image(systemName: "waveform.circle.fill")
                        .font(.system(size: 11.5, weight: .semibold))
                        .foregroundStyle(SvaramTheme.accentPrimary)

                    Text("Today's Speech")
                        .font(SvaramTheme.fontSans(size: 11.5, weight: .bold))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    Spacer()

                    Text("Today • \(curr.symbol)")
                        .font(SvaramTheme.fontSans(size: 9.5, weight: .bold))
                        .foregroundStyle(SvaramTheme.textSecondary)
                        .padding(.horizontal, 5)
                        .padding(.vertical, 1.5)
                        .background(SvaramTheme.surfaceBg, in: Capsule())
                }

                HStack(alignment: .firstTextBaseline, spacing: 4) {
                    Text(usage.formattedCost(currency: curr, usdToInrRate: rate))
                        .font(SvaramTheme.fontMono(size: 18, weight: .bold))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    Text("est.")
                        .font(SvaramTheme.fontSans(size: 10.5, weight: .medium))
                        .foregroundStyle(SvaramTheme.textMuted)

                    Spacer()

                    Text(usage.formattedDuration)
                        .font(SvaramTheme.fontMono(size: 11.5, weight: .semibold))
                        .foregroundStyle(SvaramTheme.accentPrimary)
                }

                HStack(spacing: 6) {
                    HStack(spacing: 3.5) {
                        Image(systemName: "text.quote")
                            .font(.system(size: 9.5, weight: .semibold))
                            .foregroundStyle(SvaramTheme.accentPrimary)
                        Text(usage.formattedWords)
                            .font(SvaramTheme.fontSans(size: 11, weight: .semibold))
                            .foregroundStyle(SvaramTheme.textPrimary)
                    }

                    Spacer()

                    HStack(spacing: 3) {
                        Image(systemName: "gauge.with.needle.fill")
                            .font(.system(size: 8.5))
                        Text(usage.formattedWPM)
                            .font(SvaramTheme.fontMono(size: 10, weight: .bold))
                    }
                    .foregroundStyle(SvaramTheme.statusSuccess)
                    .padding(.horizontal, 6)
                    .padding(.vertical, 2)
                    .background(SvaramTheme.statusSuccess.opacity(0.14), in: Capsule())
                }
            }
            .padding(11)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(
                RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                    .fill(SvaramTheme.surfaceRaisedBg)
            )
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                    .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
            )
        }
        .buttonStyle(.plain)
        .help("Live speech stats for today: \(usage.preciseWordsFormatted), \(usage.formattedWPM), \(usage.formattedDuration), estimated \(usage.formattedCost(currency: curr, usdToInrRate: rate)).")
    }

    private var sidebarShortcutFooter: some View {
        Button {
            appState.navigateToShortcutSettings()
        } label: {
            VStack(alignment: .leading, spacing: 8) {
                HStack(spacing: 6) {
                    Image(systemName: "mic.fill")
                        .font(.system(size: 11, weight: .semibold))
                        .foregroundStyle(SvaramTheme.accentPrimary)

                    Text("Quick Dictation")
                        .font(SvaramTheme.fontSans(size: 11.5, weight: .bold))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    Spacer()

                    Image(systemName: "gearshape")
                        .font(.system(size: 10))
                        .foregroundStyle(SvaramTheme.textMuted)
                }

                HStack(spacing: 5) {
                    Text("Press")
                        .font(SvaramTheme.fontSans(size: 11))
                        .foregroundStyle(SvaramTheme.textSecondary)

                    Text(appState.selectedHotkey.displayName)
                        .font(SvaramTheme.fontMono(size: 10.5, weight: .semibold))
                        .foregroundStyle(SvaramTheme.textPrimary)
                        .padding(.horizontal, 6)
                        .padding(.vertical, 2)
                        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: 5))
                        .overlay(
                            RoundedRectangle(cornerRadius: 5)
                                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
                        )

                    Text("to speak")
                        .font(SvaramTheme.fontSans(size: 11))
                        .foregroundStyle(SvaramTheme.textSecondary)
                }
            }
            .padding(11)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(
                RoundedRectangle(cornerRadius: SvaramTheme.controlRadius, style: .continuous)
                    .fill(SvaramTheme.surfaceRaisedBg)
            )
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTheme.controlRadius, style: .continuous)
                    .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
            )
        }
        .buttonStyle(.plain)
    }
}
