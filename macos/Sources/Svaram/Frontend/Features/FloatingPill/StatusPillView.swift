import SwiftUI
import SvaramModels
import SvaramAudio
import SvaramState
import SvaramDesign
import SvaramComponents

/// Obsidian audio-reactive floating pill view rendered inside `NonActivatingStatusPanel`.
public struct StatusPillView: View {
    public enum ListeningPillSlot: String, Equatable, Sendable {
        case cancelLeft
        case audioIndicatorCenter
        case doneRight
    }

    /// Canonical horizontal element order for listening state: Cancel (X) left, audio indicator center, Done (✓) right.
    public static let listeningSlotOrder: [ListeningPillSlot] = [
        .cancelLeft,
        .audioIndicatorCenter,
        .doneRight
    ]

    public static let closeIconSize: CGFloat = 10
    private static let doneIconSize: CGFloat = 10
    private static let actionButtonSize: CGFloat = 20

    @ObservedObject var appState: AppState
    @ObservedObject var audioService: AudioCaptureService

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
    }

    private var currentPeakLevel: CGFloat {
        audioService.waveformLevels.max() ?? 0.12
    }

    private var isListeningState: Bool {
        switch appState.pillState {
        case .listeningPTT, .listeningLocked:
            return true
        default:
            return false
        }
    }

    public var body: some View {
        ZStack {
            if appState.pillState != .resting {
                pillContent
                    .padding(.horizontal, isListeningState ? 6 : SvaramTokens.spaceMd)
                    .padding(.vertical, 6)
                    .frame(minWidth: 112, minHeight: 32)
                    .fixedSize()
                    .background(
                        Capsule()
                            .fill(SvaramTokens.hudBg.opacity(0.96))
                    )
                    .padding(1)
                    .background(
                        Capsule()
                            .fill(stateBorderColor)
                    )
                    .clipShape(Capsule())
                    .compositingGroup()
                    .preferredColorScheme(.dark)
                    .shadow(color: Color.black.opacity(0.28), radius: 8, x: 0, y: 4)
                    .transition(.scale(scale: 0.96).combined(with: .opacity))
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }

    /// The rim stays neutral in every state; the content carries the one status signal.
    private var stateBorderColor: Color {
        SvaramTokens.hudBorderStrong
    }

    @ViewBuilder
    private var pillContent: some View {
        switch appState.pillState {
        case .resting:
            EmptyView()

        case .listeningPTT, .listeningLocked:
            listeningPillView

        case .processing(let msg):
            HStack(spacing: SvaramTokens.spaceSm) {
                SvaramPillSpinner()
                Text(Self.displayLabel(msg.isEmpty ? appState.selectedMode.processingStatusText : msg))
                    .font(SvaramFonts.control)
                    .foregroundStyle(SvaramTokens.hudText)
                    .lineLimit(1)
                    .fixedSize(horizontal: true, vertical: false)
                closeButton
            }

        case .completed(let msg):
            let isNoSpeech = msg.contains("No speech") || msg.contains("Too short") || msg.contains("Didn't catch")
            HStack(spacing: SvaramTokens.spaceSm) {
                SvaramIcon(isNoSpeech ? .waveform : .check, size: 12, lineWidth: 2.0)
                    .foregroundStyle(isNoSpeech ? SvaramTokens.hudTextMuted : SvaramTokens.hudSuccess)
                Text(Self.displayLabel(msg.isEmpty ? appState.selectedMode.completedStatusText : msg))
                    .font(SvaramFonts.control)
                    .foregroundStyle(SvaramTokens.hudText)
                    .lineLimit(1)
                    .fixedSize(horizontal: true, vertical: false)
                closeButton
            }

        case .error(let msg):
            HStack(spacing: SvaramTokens.spaceSm) {
                SvaramIcon(.alert, size: 12, lineWidth: 2.0)
                    .foregroundStyle(SvaramTokens.hudError)
                Text(Self.displayLabel(msg.isEmpty ? "Connection unavailable" : msg))
                    .font(SvaramFonts.control)
                    .foregroundStyle(SvaramTokens.hudText)
                    .lineLimit(1)
                    .fixedSize(horizontal: true, vertical: false)
                if appState.canRetryLastDictation {
                    retryButton
                }
                closeButton
            }
        }
    }

    private var listeningPillView: some View {
        let isCapturing = audioService.isRecording && currentPeakLevel > 0.14
        return HStack(spacing: SvaramTokens.spaceMd) {
            ForEach(Self.listeningSlotOrder, id: \.self) { slot in
                switch slot {
                case .cancelLeft:
                    closeButton
                case .audioIndicatorCenter:
                    audioDetectionIndicator(isCapturing: isCapturing)
                case .doneRight:
                    doneButton
                }
            }
        }
    }

    private func audioDetectionIndicator(isCapturing: Bool) -> some View {
        HStack(spacing: SvaramTokens.spaceSm) {
            Circle()
                .fill(SvaramTokens.accentBase)
                .frame(width: 6, height: 6)

            AcousticLiveBarsView(
                levels: audioService.waveformLevels,
                isActive: audioService.isRecording ? isCapturing : false,
                barCount: 6,
                barWidth: 3,
                barSpacing: 3,
                maxHeight: 16,
                restingHeight: 4,
                highlightIndex: 4
            )
        }
    }

    private var doneButton: some View {
        Button {
            appState.finishVoiceSession()
        } label: {
            SvaramIcon(.check, size: Self.doneIconSize, lineWidth: 2.2)
                .foregroundStyle(SvaramTokens.textOnAccent)
                .frame(width: Self.actionButtonSize, height: Self.actionButtonSize)
                .background(Circle().fill(SvaramTokens.hudLive))
        }
        .buttonStyle(.svaram(.circle, tone: .hud))
        .help("Finish speaking and paste")
        .accessibilityLabel("Finish speaking and paste")
    }

    private var closeButton: some View {
        Button {
            appState.cancelVoiceSession()
        } label: {
            SvaramIcon(.close, size: Self.closeIconSize, lineWidth: 2.2)
                .foregroundStyle(SvaramTokens.hudText)
                .frame(width: Self.actionButtonSize, height: Self.actionButtonSize)
                .background(Circle().fill(SvaramTokens.hudControl))
                .overlay(Circle().strokeBorder(SvaramTokens.hudBorderStrong, lineWidth: 1))
        }
        .buttonStyle(.svaram(.circle, tone: .hud))
        .help("Cancel")
        .accessibilityLabel("Cancel dictation")
    }

    private var retryButton: some View {
        Button {
            appState.retryLastFailedDictation()
        } label: {
            HStack(spacing: 4) {
                SvaramIcon(.retry, size: 12, lineWidth: 2.0)
                Text("Retry")
                    .font(SvaramFonts.controlStrong)
            }
            .foregroundStyle(SvaramTokens.hudText)
            .padding(.horizontal, SvaramTokens.spaceSm)
            .frame(height: Self.actionButtonSize)
            .background(Capsule().fill(SvaramTokens.hudControl))
            .overlay(Capsule().strokeBorder(SvaramTokens.hudBorderStrong, lineWidth: 1))
        }
        .buttonStyle(.svaram(.rounded(Self.actionButtonSize / 2), tone: .hud))
        .help("Send the same recording again")
    }

    /// Normalizes any status string for the pill: drops leading emoji or symbol glyphs and
    /// trailing exclamation marks or ellipses so the label stays a calm, plain statement.
    public static func displayLabel(_ text: String) -> String {
        var clean = text.trimmingCharacters(in: .whitespacesAndNewlines)
        while let first = clean.unicodeScalars.first,
              first.properties.isEmojiPresentation
                || first.properties.isEmoji && first.value > 0x2000 && !first.properties.isAlphabetic
                || first.value == 0xFE0F {
            clean = String(clean.unicodeScalars.dropFirst()).trimmingCharacters(in: .whitespaces)
        }
        while true {
            if clean.hasSuffix("...") {
                clean = String(clean.dropLast(3))
            } else if clean.hasSuffix("…") || clean.hasSuffix("!") {
                clean = String(clean.dropLast())
            } else {
                break
            }
            clean = clean.trimmingCharacters(in: .whitespaces)
        }
        return clean
    }
}

private struct SvaramPillSpinner: View {
    var body: some View {
        TimelineView(.animation(minimumInterval: 1.0 / 30.0)) { timeline in
            let angle = (timeline.date.timeIntervalSinceReferenceDate.truncatingRemainder(dividingBy: 0.9) / 0.9) * 360.0
            Circle()
                .trim(from: 0.08, to: 0.78)
                .stroke(
                    SvaramTokens.hudText,
                    style: StrokeStyle(lineWidth: 1.75, lineCap: .round)
                )
                .frame(width: 12, height: 12)
                .rotationEffect(.degrees(angle))
        }
    }
}
