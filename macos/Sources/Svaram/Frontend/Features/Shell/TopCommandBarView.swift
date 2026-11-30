import SwiftUI
import SvaramModels
import SvaramAudio
import SvaramState
import SvaramDesign
import SvaramComponents

/// Top bar: brand on the left, the section tabs centered, and a quiet usage line plus help on the right.
///
/// The app window hosts the three parts as native toolbar items (so the window buttons line up with the
/// brand and double-clicking empty space zooms like any Mac app). This composed view is the same bar
/// for snapshot rendering, where there is no window toolbar.
public struct TopCommandBarView: View {
    @ObservedObject public var appState: AppState

    public static let height: CGFloat = 52

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        ZStack {
            HStack(spacing: SvaramTokens.spaceMd) {
                // Room for the window buttons
                Spacer().frame(width: 76)
                TopBarBrandView(appState: appState)
                Spacer(minLength: SvaramTokens.spaceLg)
                TopBarTrailingView(appState: appState)
            }
            TopBarTabsView(appState: appState)
        }
        .padding(.trailing, SvaramTokens.spaceLg)
        .frame(height: Self.height)
        .background(SvaramTokens.bgSurface)
        .overlay(alignment: .bottom) {
            Rectangle()
                .fill(SvaramTokens.borderHairline)
                .frame(height: 1)
        }
    }
}

public struct TopBarBrandView: View {
    @ObservedObject public var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        Button {
            appState.selectedTab = .studio
        } label: {
            HStack(spacing: SvaramTokens.spaceSm) {
                SvaramBrandMark(size: 24)
                Text("Svaram")
                    .font(SvaramFonts.sans(15, weight: .semibold))
                    .foregroundStyle(SvaramTokens.textPrimary)
            }
        }
        .buttonStyle(.svaram(.text))
        .help("Go to Studio")
    }
}

public struct TopBarTabsView: View {
    @ObservedObject public var appState: AppState

    private let primaryTabs: [HubTab] = [.studio, .transcripts, .vocabulary, .preferences]

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        HStack(spacing: 2) {
            ForEach(primaryTabs) { tab in
                let isSelected = (appState.selectedTab == tab)
                Button {
                    appState.selectedTab = tab
                } label: {
                    HStack(spacing: SvaramTokens.spaceSm) {
                        SvaramIcon(.named(tab.svaramIconName), size: SvaramTokens.iconSizeSmall)
                        // Reserve the bold width so the track does not shift when the selection changes.
                        ZStack {
                            Text(tab.topBarTitle).font(SvaramFonts.controlStrong).hidden()
                            Text(tab.topBarTitle)
                                .font(isSelected ? SvaramFonts.controlStrong : SvaramFonts.control)
                        }
                    }
                    .foregroundStyle(isSelected ? SvaramTokens.textPrimary : SvaramTokens.textSecondary)
                    .padding(.horizontal, SvaramTokens.spaceMd)
                    .frame(height: 28)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius - 2, style: .continuous)
                            .fill(isSelected ? SvaramTokens.bgSurface : Color.clear)
                            .shadow(color: isSelected ? Color.black.opacity(0.06) : .clear, radius: 1, y: 1)
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius - 2, style: .continuous)
                            .strokeBorder(isSelected ? SvaramTokens.borderHairline : Color.clear, lineWidth: 1)
                    )
                }
                .buttonStyle(.svaram(.rounded(SvaramTokens.compactRadius - 2)))
            }
        }
        .padding(2)
        .background(
            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                .fill(SvaramTokens.bgRaised)
        )
    }
}

public struct TopBarTrailingView: View {
    @ObservedObject public var appState: AppState

    public init(appState: AppState) {
        self.appState = appState
    }

    public var body: some View {
        HStack(spacing: SvaramTokens.spaceMd) {
            if appState.showDailyStatistics {
                let today = appState.todayUsage
                let costStr = today.formattedCost(currency: appState.selectedCurrency, usdToInrRate: appState.usdToInrRate)
                let pace = today.wordsPerMinute > 0 ? "\(today.wordsPerMinute) WPM" : "No dictations"
                Button {
                    appState.navigateToUsageSettings()
                } label: {
                    Text(today.wordsPerMinute > 0 ? "\(pace) · \(costStr) today" : "\(pace) today")
                        .font(SvaramFonts.caption.monospacedDigit())
                        .foregroundStyle(SvaramTokens.textMuted)
                        .padding(.horizontal, SvaramTokens.spaceXs)
                        .frame(height: 28)
                }
                .buttonStyle(.svaram(.text))
                .help("Usage and cost in Preferences")
            }

            let isHelpSelected = (appState.selectedTab == .guide)
            Button {
                appState.selectedTab = isHelpSelected ? .studio : .guide
            } label: {
                SvaramIcon(.help, size: SvaramTokens.iconSizeDefault)
                    .foregroundStyle(isHelpSelected ? SvaramTokens.textPrimary : SvaramTokens.textSecondary)
                    .frame(width: 28, height: 28)
                    .background(
                        RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                            .fill(isHelpSelected ? SvaramTokens.bgRaised : Color.clear)
                    )
            }
            .buttonStyle(.svaram)
            .help("Setup and help")
        }
    }
}
