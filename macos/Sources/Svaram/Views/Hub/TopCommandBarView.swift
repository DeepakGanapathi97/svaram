import SwiftUI

/// Unified top command header replacing the legacy left sidebar navigation.
public struct TopCommandBarView: View {
    @ObservedObject public var appState: AppState
    @ObservedObject public var audioService: AudioCaptureService

    private let primaryTabs: [HubTab] = [.record, .history, .dictionaries, .settings]

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
    }

    public var body: some View {
        HStack(spacing: 12) {
            // Reserve space cleanly for macOS fullSizeContentView window traffic lights
            Spacer()
                .frame(width: 64)

            Divider()
                .frame(height: 16)
                .overlay(SvaramTokens.borderSubtle)

            // Brand Identity
            Button {
                appState.selectedTab = .record
            } label: {
                HStack(spacing: 9) {
                    SvaramBrandMark(size: 27)
                    Text("Svaram")
                        .font(SvaramFonts.sans(15, weight: .bold))
                        .foregroundStyle(SvaramTokens.textPrimary)
                }
            }
            .buttonStyle(.plain)

            Spacer(minLength: 10)

            // Centered 4-Tab Segmented Command Switcher
            HStack(spacing: 4) {
                ForEach(primaryTabs) { tab in
                    let isSelected = (appState.selectedTab == tab)
                    Button {
                        appState.selectedTab = tab
                    } label: {
                        HStack(spacing: 6) {
                            if isSelected {
                                Capsule()
                                    .fill(SvaramTokens.accentPrimary)
                                    .frame(width: 3, height: 12)
                            } else {
                                SvaramIcon(.named(tab.svaramIconName), size: 13.5, lineWidth: 1.85)
                                    .foregroundStyle(SvaramTokens.textSecondary)
                            }

                            Text(tab.topBarTitle)
                                .font(SvaramFonts.sans(12, weight: isSelected ? .semibold : .medium))
                                .foregroundStyle(isSelected ? SvaramTokens.textPrimary : SvaramTokens.textSecondary)
                        }
                        .padding(.horizontal, 12)
                        .padding(.vertical, 6)
                        .background(
                            RoundedRectangle(cornerRadius: 8, style: .continuous)
                                .fill(isSelected ? SvaramTokens.bgSurface : Color.clear)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: 8, style: .continuous)
                                .strokeBorder(isSelected ? SvaramTokens.borderStrong : Color.clear, lineWidth: 0.9)
                        )
                    }
                    .buttonStyle(.plain)
                }
            }
            .padding(4)
            .background(
                RoundedRectangle(cornerRadius: 11, style: .continuous)
                    .fill(SvaramTokens.bgCanvas)
            )
            .overlay(
                RoundedRectangle(cornerRadius: 11, style: .continuous)
                    .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
            )

            Spacer(minLength: 10)

            // Right Telemetry & Help Cluster
            HStack(spacing: 8) {
                if audioService.isRecording {
                    Button {
                        appState.finishVoiceSession()
                    } label: {
                        HStack(spacing: 5) {
                            Circle()
                                .fill(SvaramTokens.accentAmber)
                                .frame(width: 6, height: 6)
                            Text("Finish & Paste")
                                .font(SvaramFonts.sans(11.5, weight: .semibold))
                        }
                        .foregroundStyle(SvaramTokens.textOnAccent)
                        .padding(.horizontal, 10)
                        .padding(.vertical, 5.5)
                        .background(
                            RoundedRectangle(cornerRadius: 8, style: .continuous)
                                .fill(SvaramTokens.accentAmber)
                        )
                    }
                    .buttonStyle(.plain)
                } else {
                    Button {
                        appState.navigateToShortcutSettings()
                    } label: {
                        HStack(spacing: 6) {
                            let isInvalidKey: Bool = {
                                if case .invalid = appState.apiKeyVerificationState { return true }
                                return false
                            }()
                            Circle()
                                .fill(isInvalidKey ? SvaramTokens.statusError : SvaramTokens.statusSuccess)
                                .frame(width: 6, height: 6)
                            HotkeyChipLabel(appState.selectedHotkey, compact: true)
                                .font(SvaramFonts.mono(11, weight: .medium))
                                .foregroundStyle(SvaramTokens.textSecondary)
                        }
                        .padding(.horizontal, 9)
                        .padding(.vertical, 5.5)
                        .background(
                            RoundedRectangle(cornerRadius: 8, style: .continuous)
                                .fill(SvaramTokens.bgSurfaceSubtle)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: 8, style: .continuous)
                                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                        )
                    }
                    .buttonStyle(.plain)
                    .help("Configure hands-free shortcut key")
                }

                if appState.showDailyStatistics {
                    let today = appState.todayUsage
                    let costStr = today.formattedCost(currency: appState.selectedCurrency, usdToInrRate: appState.usdToInrRate)
                    let wpmStr = today.wordsPerMinute > 0 ? "\(today.wordsPerMinute) WPM" : "-- WPM"
                    Button {
                        appState.navigateToUsageSettings()
                    } label: {
                        Text("\(costStr) · \(wpmStr)")
                            .font(SvaramFonts.mono(11, weight: .medium))
                            .foregroundStyle(SvaramTokens.textPrimary)
                            .padding(.horizontal, 9)
                            .padding(.vertical, 5.5)
                            .background(
                                RoundedRectangle(cornerRadius: 8, style: .continuous)
                                    .fill(SvaramTokens.bgSurfaceSubtle)
                            )
                            .overlay(
                                RoundedRectangle(cornerRadius: 8, style: .continuous)
                                    .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                            )
                    }
                    .buttonStyle(.plain)
                    .help("View usage & billing breakdown in Preferences")
                }

                let isHelpSelected = (appState.selectedTab == .howItWorks)
                Button {
                    appState.selectedTab = isHelpSelected ? .record : .howItWorks
                } label: {
                    SvaramIcon(.help, size: 14.5, lineWidth: 1.85)
                        .foregroundStyle(isHelpSelected ? SvaramTokens.accentAmberInk : SvaramTokens.textSecondary)
                        .frame(width: 28, height: 28)
                        .background(
                            RoundedRectangle(cornerRadius: 8, style: .continuous)
                                .fill(isHelpSelected ? SvaramTokens.accentAmberWash : SvaramTokens.bgSurface)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: 8, style: .continuous)
                                .strokeBorder(isHelpSelected ? SvaramTokens.accentAmber : SvaramTokens.borderSubtle, lineWidth: 1)
                        )
                }
                .buttonStyle(.plain)
                .help("How Svaram Works")
            }
        }
        .padding(.trailing, 16)
        .frame(height: 54)
        .background(SvaramTokens.bgSurface)
        .overlay(alignment: .bottom) {
            Rectangle()
                .fill(SvaramTokens.borderSubtle)
                .frame(height: 1)
        }
    }
}
