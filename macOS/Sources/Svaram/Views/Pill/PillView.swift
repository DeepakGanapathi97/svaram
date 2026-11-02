// macOS/Sources/Svaram/Views/Pill/PillView.swift
// Content presentation for the Svaram floating pill adhering strictly to UI/UX §5 (< 250 lines).

import SwiftUI
import AppKit

public struct StatusPillView: View {
    @ObservedObject var appState: AppState
    @ObservedObject var audioService: AudioCaptureService

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
    }

    public var body: some View {
        ZStack {
            if appState.pillState != .resting {
                pillContent(for: appState.pillState)
                    .padding(.horizontal, 14)
                    .padding(.vertical, 9)
                    .background(
                        Capsule()
                            .fill(SvaramTheme.pillBg.opacity(0.96))
                    )
                    .overlay(
                        Capsule()
                            .strokeBorder(borderGradient(for: appState.pillState), lineWidth: 1.5)
                    )
                    .transition(.scale(scale: 0.95).combined(with: .opacity))
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }

    private func borderGradient(for state: PillIndicatorState) -> LinearGradient {
        let active = (state == .resting) ? appState.lastActivePillState : state
        switch active {
        case .resting:
            return LinearGradient(
                colors: [Color.white.opacity(0.18), Color.white.opacity(0.08)],
                startPoint: .topLeading,
                endPoint: .bottomTrailing
            )
        case .listeningPTT, .listeningLocked:
            return LinearGradient(
                colors: [SvaramTheme.accentFill, SvaramTheme.accentSecondary],
                startPoint: .leading,
                endPoint: .trailing
            )
        case .processing:
            return LinearGradient(
                colors: [SvaramTheme.accentFill, SvaramTheme.accentSecondary.opacity(0.7)],
                startPoint: .leading,
                endPoint: .trailing
            )
        case .completed:
            return LinearGradient(
                colors: [SvaramTheme.statusSuccess, SvaramTheme.statusSuccess.opacity(0.7)],
                startPoint: .leading,
                endPoint: .trailing
            )
        case .error:
            return LinearGradient(
                colors: [SvaramTheme.statusError, SvaramTheme.statusWarning],
                startPoint: .leading,
                endPoint: .trailing
            )
        }
    }

    @ViewBuilder
    private func pillContent(for state: PillIndicatorState) -> some View {
        let active = (state == .resting) ? appState.lastActivePillState : state
        switch active {
        case .resting, .listeningPTT, .listeningLocked:
            listeningPillView

        case .processing(let msg):
            processingPillView(message: msg)

        case .completed(let msg):
            completedPillView(message: msg)

        case .error(let msg):
            errorPillView(message: msg)
        }
    }

    // MARK: - Listening State

    private var listeningPillView: some View {
        HStack(spacing: 10) {
            // Pulsing Amber Indicator & Label
            HStack(spacing: 6) {
                Circle()
                    .fill(SvaramTheme.accentFill)
                    .frame(width: 7, height: 7)

                Text("Listening")
                    .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                if audioService.recordingDuration > 0.5 {
                    Text(formattedDuration(audioService.recordingDuration))
                        .font(SvaramTheme.fontMono(size: 11, weight: .regular))
                        .foregroundStyle(SvaramTheme.textMuted)
                }
            }

            // 14 Live Audio Waveform Bars
            LiveWaveformView(audioService: audioService)

            // Finish checkmark button (✓)
            Button {
                appState.finishVoiceSession()
            } label: {
                Image(systemName: "checkmark.circle.fill")
                    .font(.system(size: 16))
                    .foregroundStyle(SvaramTheme.accentFill)
            }
            .buttonStyle(.plain)
            .help("Finish speaking and insert text")

            // Cancel button (✕)
            closeButton
        }
    }

    // MARK: - Processing State

    private func processingPillView(message: String) -> some View {
        HStack(spacing: 10) {
            // Animated Waveform
            AnimatedWaveformView()

            Text(message.isEmpty ? "Writing…" : message)
                .font(SvaramTheme.fontSans(size: 12.5, weight: .medium))
                .foregroundStyle(SvaramTheme.textPrimary)
                .lineLimit(1)

            Spacer(minLength: 4)

            closeButton
        }
    }

    // MARK: - Completed State

    private func completedPillView(message: String) -> some View {
        HStack(spacing: 8) {
            Image(systemName: "checkmark.circle.fill")
                .foregroundStyle(SvaramTheme.statusSuccess)
                .font(.system(size: 15))

            Text(message.isEmpty ? "Pasted" : message)
                .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                .foregroundStyle(SvaramTheme.textPrimary)
                .lineLimit(1)

            Spacer(minLength: 4)

            closeButton
        }
    }

    // MARK: - Error State with Retry / Top-up Affordance (MAC-06)

    private func errorPillView(message: String) -> some View {
        let isOutOfMinutes = message.contains("Out of minutes") || message.contains("Top up")

        return HStack(spacing: 8) {
            Image(systemName: isOutOfMinutes ? "creditcard.fill" : "exclamationmark.triangle.fill")
                .foregroundStyle(SvaramTheme.statusWarning)
                .font(.system(size: 14))

            Button {
                if isOutOfMinutes {
                    appState.openTopUp()
                    appState.cancelVoiceSession()
                }
            } label: {
                Text(message.isEmpty ? "Couldn't finish" : message)
                    .font(SvaramTheme.fontSans(size: 12.5, weight: .medium))
                    .foregroundStyle(SvaramTheme.textPrimary)
                    .lineLimit(1)
            }
            .buttonStyle(.plain)

            Spacer(minLength: 4)

            if isOutOfMinutes {
                Button("Top up") {
                    appState.openTopUp()
                    appState.cancelVoiceSession()
                }
                .font(SvaramTheme.fontSans(size: 11, weight: .semibold))
                .foregroundStyle(SvaramTheme.accentOnFill)
                .padding(.horizontal, 8)
                .padding(.vertical, 3.5)
                .background(SvaramTheme.accentFill, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                .buttonStyle(.plain)
            } else {
                Button("Retry") {
                    appState.retryLastFailedVoiceSession()
                }
                .font(SvaramTheme.fontSans(size: 11, weight: .semibold))
                .foregroundStyle(SvaramTheme.accentOnFill)
                .padding(.horizontal, 8)
                .padding(.vertical, 3.5)
                .background(SvaramTheme.accentFill, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                .buttonStyle(.plain)
            }

            closeButton
        }
    }

    private var closeButton: some View {
        Button {
            appState.cancelVoiceSession()
        } label: {
            Image(systemName: "xmark.circle.fill")
                .font(.system(size: 15))
                .foregroundStyle(SvaramTheme.textMuted)
        }
        .buttonStyle(.plain)
        .help("Dismiss floating pill (Esc)")
    }

    private func formattedDuration(_ duration: TimeInterval) -> String {
        let total = Int(duration)
        let mins = total / 60
        let secs = total % 60
        return String(format: "%d:%02d", mins, secs)
    }
}
