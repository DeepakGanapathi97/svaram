import SwiftUI
import SvaramModels
import SvaramAudio
import SvaramState
import SvaramDesign
import SvaramComponents

/// Unified top command bar with Svaram wordmark, segmented tab switcher, and live telemetry controls.
public struct TopCommandBarView: View {
    @ObservedObject public var appState: AppState
    @ObservedObject public var audioService: AudioCaptureService

    private let primaryTabs: [HubTab] = [.studio, .transcripts, .vocabulary, .preferences]

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
    }

    public var body: some View {
        HStack(spacing: SvaramTokens.spaceMd) {
            // Reserve space cleanly for macOS fullSizeContentView window traffic lights
            Spacer()
                .frame(width: 68)

            // Brand Identity
            Button {
                appState.selectedTab = .studio
            } label: {
                HStack(spacing: SvaramTokens.spaceSm) {
                    SvaramBrandMark(size: 28)
                    Text("Svaram")
                        .font(SvaramFonts.sectionTitle)
                        .foregroundStyle(SvaramTokens.textPrimary)
                }
            }
            .buttonStyle(.svaram(.text))

            Spacer(minLength: SvaramTokens.spaceSm)

            // Centered 4-Tab Segmented Command Switcher
            HStack(spacing: SvaramTokens.spaceXs) {
                ForEach(primaryTabs) { tab in
                    let isSelected = (appState.selectedTab == tab)
                    Button {
                        appState.selectedTab = tab
                    } label: {
                        HStack(spacing: SvaramTokens.spaceSm) {
                            SvaramIcon(.named(tab.svaramIconName), size: 14)
                                .foregroundStyle(isSelected ? SvaramTokens.accentPrimary : SvaramTokens.textSecondary)

                            Text(tab.topBarTitle)
                                .font(isSelected ? SvaramFonts.controlStrong : SvaramFonts.control)
                                .foregroundStyle(isSelected ? SvaramTokens.textPrimary : SvaramTokens.textSecondary)
                        }
                        .padding(.horizontal, SvaramTokens.spaceMd)
                        .frame(height: 32)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .fill(isSelected ? SvaramTokens.bgSurface : Color.clear)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .strokeBorder(isSelected ? SvaramTokens.borderStrong : Color.clear, lineWidth: 1)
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

            Spacer(minLength: SvaramTokens.spaceSm)

            // Right Telemetry & Help Cluster
            HStack(spacing: SvaramTokens.spaceSm) {
                if audioService.isRecording {
                    Button {
                        appState.finishVoiceSession()
                    } label: {
                        HStack(spacing: SvaramTokens.spaceXs) {
                            Circle()
                                .fill(SvaramTokens.textOnAccent)
                                .frame(width: 6, height: 6)
                            Text("Finish and Paste")
                                .font(SvaramFonts.controlStrong)
                        }
                        .foregroundStyle(SvaramTokens.textOnAccent)
                        .padding(.horizontal, SvaramTokens.spaceMd)
                        .frame(height: 32)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .fill(SvaramTokens.accentAmber)
                        )
                    }
                    .buttonStyle(.svaram)
                } else {
                    Button {
                        appState.navigateToShortcutSettings()
                    } label: {
                        HStack(spacing: SvaramTokens.spaceSm) {
                            let isInvalidKey: Bool = {
                                if case .invalid = appState.apiKeyVerificationState { return true }
                                return false
                            }()
                            Circle()
                                .fill(isInvalidKey ? SvaramTokens.statusError : SvaramTokens.statusSuccess)
                                .frame(width: 6, height: 6)
                            HotkeyChipLabel(appState.selectedHotkey, compact: true)
                                .font(SvaramFonts.monoMetaStrong)
                                .foregroundStyle(SvaramTokens.textSecondary)
                        }
                        .padding(.horizontal, SvaramTokens.spaceMd)
                        .frame(height: 32)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .fill(SvaramTokens.bgSurfaceSubtle)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                        )
                    }
                    .buttonStyle(.svaram)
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
                            .font(SvaramFonts.monoMetaStrong)
                            .foregroundStyle(SvaramTokens.textPrimary)
                            .padding(.horizontal, SvaramTokens.spaceMd)
                            .frame(height: 32)
                            .background(
                                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                    .fill(SvaramTokens.bgSurfaceSubtle)
                            )
                            .overlay(
                                RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                    .strokeBorder(SvaramTokens.borderSubtle, lineWidth: 1)
                            )
                    }
                    .buttonStyle(.svaram)
                    .help("View usage & billing breakdown in Preferences")
                }

                let isHelpSelected = (appState.selectedTab == .guide)
                Button {
                    appState.selectedTab = isHelpSelected ? .studio : .guide
                } label: {
                    SvaramIcon(.help, size: 16)
                        .foregroundStyle(isHelpSelected ? SvaramTokens.accentAmberInk : SvaramTokens.textSecondary)
                        .frame(width: 32, height: 32)
                        .background(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .fill(isHelpSelected ? SvaramTokens.accentAmberWash : SvaramTokens.bgSurfaceSubtle)
                        )
                        .overlay(
                            RoundedRectangle(cornerRadius: SvaramTokens.compactRadius, style: .continuous)
                                .strokeBorder(isHelpSelected ? SvaramTokens.accentPrimary.opacity(0.45) : SvaramTokens.borderSubtle, lineWidth: 1)
                        )
                }
                .buttonStyle(.svaram)
                .help("How Svaram Works")
            }
        }
        .padding(.trailing, SvaramTokens.spaceLg)
        .frame(height: 56)
        .background(SvaramTokens.bgSurface)
        .overlay(alignment: .bottom) {
            Rectangle()
                .fill(SvaramTokens.borderSubtle)
                .frame(height: 1)
        }
    }
}
