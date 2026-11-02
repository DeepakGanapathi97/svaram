import SwiftUI
import AppKit

/// HubSidebar provides the left navigation panel of the Svaram hub window.
/// Adheres to Svaram tokens, dark/light dynamic appearance, and Clean Code standards (< 400 lines).
public struct HubSidebar: View {
    @ObservedObject var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            // Brand Header: App Icon + Svaram Wordmark
            brandHeader
                .padding(.horizontal, 22)
                .padding(.top, 24)
                .padding(.bottom, 22)

            // Navigation Pill Items
            navigationItems
                .padding(.horizontal, 14)

            Spacer()

            // Daily Speech Usage Card or Minimal Status Footer (Bottom-Left)
            if appState.showDailyStatistics {
                sidebarUsageCard
                    .padding(.horizontal, 14)
                    .padding(.bottom, 16)
                    .transition(.opacity.combined(with: .scale(scale: 0.98)))
            } else {
                sidebarMinimalFooter
                    .padding(.horizontal, 14)
                    .padding(.bottom, 16)
                    .transition(.opacity.combined(with: .scale(scale: 0.98)))
            }
        }
        .frame(width: 248)
        .background(SvaramTheme.canvasBg)
    }

    private var brandHeader: some View {
        HStack(spacing: 11) {
            appIconView

            Text("Svaram")
                .font(.system(size: 24, weight: .bold, design: .rounded))
                .foregroundStyle(SvaramTheme.textPrimary)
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
                            .font(.system(size: 15, weight: isSelected ? .semibold : .regular))
                            .frame(width: 22)
                            .foregroundStyle(isSelected ? SvaramTheme.accentOnFill : SvaramTheme.textSecondary)

                        Text(tab.rawValue)
                            .font(.system(size: 13.5, weight: isSelected ? .semibold : .medium))
                            .foregroundStyle(isSelected ? SvaramTheme.accentOnFill : SvaramTheme.textSecondary)

                        Spacer()

                        if tab == .settings && appState.apiKey.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
                            Circle()
                                .fill(SvaramTheme.statusError)
                                .frame(width: 6, height: 6)
                        }
                    }
                    .padding(.horizontal, 14)
                    .padding(.vertical, 9.5)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
                            .fill(isSelected ? SvaramTheme.accentFill : Color.clear)
                    )
                }
                .buttonStyle(.plain)
                .accessibilityLabel(Text(tab.rawValue))
            }
        }
    }

    private var appIconView: some View {
        Group {
            if let img = NSImage(named: "AppIcon") ?? NSImage(named: NSImage.applicationIconName), img.isValid {
                Image(nsImage: img)
                    .resizable()
            } else if let path = Bundle.main.path(forResource: "AppIcon", ofType: "png") ?? Bundle.main.path(forResource: "AppIcon", ofType: "icns"),
                      let img = NSImage(contentsOfFile: path) {
                Image(nsImage: img)
                    .resizable()
            } else {
                RoundedRectangle(cornerRadius: 8, style: .continuous)
                    .fill(
                        LinearGradient(
                            colors: [Color(red: 0.11, green: 0.12, blue: 0.15), Color(red: 0.05, green: 0.05, blue: 0.07)],
                            startPoint: .topLeading,
                            endPoint: .bottomTrailing
                        )
                    )
                    .overlay(WaveformMark(size: 20))
            }
        }
        .aspectRatio(contentMode: .fit)
        .frame(width: 32, height: 32)
        .clipShape(RoundedRectangle(cornerRadius: 7.5, style: .continuous))
    }

    // Live Today Speech Usage Card
    private var sidebarUsageCard: some View {
        let usage = appState.todayUsage
        let curr = appState.selectedCurrency
        let rate = appState.usdToInrRate

        return Button {
            appState.selectedTab = .settings
        } label: {
            VStack(alignment: .leading, spacing: 8) {
                HStack(spacing: 6) {
                    Circle()
                        .fill(SvaramTheme.statusLive)
                        .frame(width: 7, height: 7)

                    Text("Today's Usage")
                        .font(.system(size: 11.5, weight: .bold))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    Spacer()
                }

                HStack(alignment: .firstTextBaseline, spacing: 4) {
                    Text(usage.formattedDuration)
                        .font(.system(size: 18, weight: .bold, design: .rounded))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    Text("recorded")
                        .font(.system(size: 10.5, weight: .medium))
                        .foregroundStyle(SvaramTheme.textMuted)

                    Spacer()

                    Text(usage.formattedCost(currency: curr, usdToInrRate: rate))
                        .font(.system(size: 14, weight: .bold, design: .rounded))
                        .foregroundStyle(SvaramTheme.accentText)
                }

                HStack(spacing: 0) {
                    HStack(spacing: 3) {
                        Image(systemName: "character.bubble")
                            .font(.system(size: 9))
                        Text("\(usage.totalWords) words")
                            .font(.system(size: 10, weight: .medium))
                    }
                    .foregroundStyle(SvaramTheme.textSecondary)

                    Spacer()

                    HStack(spacing: 3) {
                        Image(systemName: "sparkles")
                            .font(.system(size: 9))
                        Text("\(usage.polishedCount) polished")
                            .font(.system(size: 10, weight: .medium))
                    }
                    .foregroundStyle(SvaramTheme.textMuted)
                }
            }
            .padding(.horizontal, 13)
            .padding(.vertical, 11)
            .background(
                RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                    .fill(SvaramTheme.surfaceRaisedBg)
            )
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                    .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
            )
        }
        .buttonStyle(.plain)
    }

    private var sidebarMinimalFooter: some View {
        Button {
            appState.selectedTab = .settings
        } label: {
            HStack(spacing: 9) {
                Circle()
                    .fill(SvaramTheme.statusLive)
                    .frame(width: 7, height: 7)

                VStack(alignment: .leading, spacing: 1.5) {
                    Text("Svaram Ready")
                        .font(.system(size: 11, weight: .semibold))
                        .foregroundStyle(SvaramTheme.textPrimary)

                    Text(appState.selectedHotkey.displayName)
                        .font(.system(size: 10, weight: .medium, design: .rounded))
                        .foregroundStyle(SvaramTheme.textMuted)
                }

                Spacer()

                Image(systemName: "chevron.right")
                    .font(.system(size: 9.5, weight: .bold))
                    .foregroundStyle(SvaramTheme.textMuted)
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 9)
            .background(
                RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
                    .fill(SvaramTheme.surfaceRaisedBg)
            )
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
                    .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
            )
        }
        .buttonStyle(.plain)
    }
}
