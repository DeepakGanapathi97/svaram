import SwiftUI
import AppKit

// MARK: - Non-Activating NSPanel
public final class NonActivatingStatusPanel: NSPanel {
    public init(contentRect: NSRect) {
        super.init(
            contentRect: contentRect,
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false
        )

        self.isFloatingPanel = true
        self.level = .statusBar
        self.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        self.isOpaque = false
        self.backgroundColor = .clear
        self.hasShadow = false
        self.hidesOnDeactivate = false
        self.isMovableByWindowBackground = false

        let selector = NSSelectorFromString("_setPreventsActivation:")
        if self.responds(to: selector) {
            self.perform(selector, with: NSNumber(value: true))
        }
    }

    public override var canBecomeKey: Bool { false }
    public override var canBecomeMain: Bool { false }
}

// MARK: - Floating Pill Controller
@MainActor
public final class StatusPillWindowController {
    private var panel: NonActivatingStatusPanel?
    private let appState: AppState

    public init(appState: AppState) {
        self.appState = appState
        setupPanel()
    }

    public static let panelSize = CGSize(width: 360, height: 58)
    public static let bottomOffset: CGFloat = 34

    private func setupPanel() {
        let size = Self.panelSize
        let rect = NSRect(origin: .zero, size: size)

        let panel = NonActivatingStatusPanel(contentRect: rect)
        panel.hasShadow = false
        panel.isOpaque = false
        panel.backgroundColor = .clear
        panel.invalidateShadow()

        let hostingView = NSHostingView(rootView: StatusPillView(appState: appState))
        hostingView.frame = rect
        hostingView.wantsLayer = true
        hostingView.layer?.backgroundColor = NSColor.clear.cgColor
        panel.contentView = hostingView

        positionAtBottomCenter(panel: panel, size: size)
        self.panel = panel
        panel.orderOut(nil)

        appState.onFloatingPillVisibilityChanged = { [weak self] visible in
            guard let self = self, let panel = self.panel else { return }
            if visible && self.appState.pillState != .resting {
                self.reposition()
                panel.alphaValue = 1.0
                panel.orderFrontRegardless()
            } else {
                panel.orderOut(nil)
            }
        }
    }

    public func reposition() {
        guard let panel = panel else { return }
        positionAtBottomCenter(panel: panel, size: Self.panelSize)
    }

    private func positionAtBottomCenter(panel: NSPanel, size: CGSize) {
        let mouseLocation = NSEvent.mouseLocation
        let screen = NSScreen.screens.first(where: { NSMouseInRect(mouseLocation, $0.frame, false) })
            ?? NSScreen.main
            ?? NSScreen.screens.first

        guard let targetScreen = screen else { return }
        let visibleFrame = targetScreen.visibleFrame
        let x = visibleFrame.midX - (size.width / 2.0)
        let y = visibleFrame.minY + Self.bottomOffset
        panel.setFrame(NSRect(x: x, y: y, width: size.width, height: size.height), display: true)
    }
}

// MARK: - Obsidian Audio-Reactive Floating Pill View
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

    public static let closeIconSize: CGFloat = 9.5
    private static let doneIconSize: CGFloat = 9.5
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
                    .padding(.horizontal, isListeningState ? 7 : 10)
                    .padding(.vertical, 5.5)
                    .frame(minWidth: 112, minHeight: 34)
                    .fixedSize()
                    .background(
                        Capsule()
                            .fill(SvaramTokens.bgObsidian.opacity(0.96))
                    )
                    .padding(borderWidth)
                    .background(
                        Capsule()
                            .fill(stateBorderColor)
                    )
                    .compositingGroup()
                    .preferredColorScheme(.dark)
                    .shadow(color: Color.black.opacity(0.36), radius: 8, x: 0, y: 3)
                    .transition(.scale(scale: 0.95).combined(with: .opacity))
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }

    private var borderWidth: CGFloat {
        switch appState.pillState {
        case .listeningPTT, .listeningLocked:
            return currentPeakLevel > 0.55 ? 1.4 : 1.1
        default:
            return 1.1
        }
    }

    private var stateBorderColor: Color {
        switch appState.pillState {
        case .resting:
            return SvaramTokens.borderObsidian
        case .listeningPTT, .listeningLocked:
            let intensity = Double(max(0.45, min(1.0, currentPeakLevel)))
            return SvaramTokens.accentAmber.opacity(intensity)
        case .processing:
            return SvaramTokens.accentPrimary
        case .completed(let msg):
            let isNoSpeech = msg.contains("No speech") || msg.contains("Too short") || msg.contains("Didn't catch")
            return isNoSpeech ? SvaramTokens.accentPrimary : SvaramTokens.statusSuccessBright.opacity(0.85)
        case .error:
            return SvaramTokens.statusError.opacity(0.9)
        }
    }

    @ViewBuilder
    private var pillContent: some View {
        switch appState.pillState {
        case .resting:
            EmptyView()

        case .listeningPTT, .listeningLocked:
            listeningPillView

        case .processing(let msg):
            HStack(spacing: 8) {
                Circle()
                    .fill(SvaramTokens.accentPrimary)
                    .frame(width: 6, height: 6)

                HStack(spacing: 6) {
                    ProgressView()
                        .controlSize(.small)
                        .tint(SvaramTokens.accentAmber)
                        .scaleEffect(0.68)

                    Text(cleanStatusLabel(msg.isEmpty ? appState.selectedMode.processingStatusText : msg))
                        .font(SvaramFonts.sans(11.5, weight: .medium))
                        .foregroundStyle(SvaramTokens.textOnObsidian)
                        .lineLimit(1)
                        .fixedSize(horizontal: true, vertical: false)
                }

                closeButton
            }

        case .completed(let msg):
            let isNoSpeech = msg.contains("No speech") || msg.contains("Too short") || msg.contains("Didn't catch")
            let textColor = isNoSpeech ? SvaramTokens.accentAmberBright : SvaramTokens.statusSuccessBright
            HStack(spacing: 7) {
                Circle()
                    .fill(textColor)
                    .frame(width: 6, height: 6)

                SvaramIcon(isNoSpeech ? .waveform : .check, size: 12, lineWidth: 2.2)
                    .foregroundStyle(textColor)

                Text(cleanStatusLabel(msg.isEmpty ? appState.selectedMode.completedStatusText : msg))
                    .font(SvaramFonts.sans(11.5, weight: .semibold))
                    .foregroundStyle(textColor)
                    .lineLimit(1)
                    .fixedSize(horizontal: true, vertical: false)

                closeButton
            }

        case .error(let msg):
            HStack(spacing: 7) {
                Circle()
                    .fill(SvaramTokens.statusErrorBright)
                    .frame(width: 6, height: 6)

                SvaramIcon(.alert, size: 12, lineWidth: 2.0)
                    .foregroundStyle(SvaramTokens.statusErrorBright)

                Text(cleanStatusLabel(msg.isEmpty ? "Connection unavailable" : msg))
                    .font(SvaramFonts.sans(11.5, weight: .medium))
                    .foregroundStyle(Color(red: 0.99, green: 0.72, blue: 0.72))
                    .lineLimit(1)
                    .fixedSize(horizontal: true, vertical: false)

                closeButton
            }
        }
    }

    private var listeningPillView: some View {
        let isCapturing = audioService.isRecording && currentPeakLevel > 0.14
        return HStack(spacing: 11) {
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
        HStack(spacing: 6) {
            Circle()
                .fill(SvaramTokens.accentAmber)
                .frame(width: 6, height: 6)

            AcousticLiveBarsView(
                levels: audioService.waveformLevels,
                isActive: audioService.isRecording ? isCapturing : false,
                barCount: 6,
                barWidth: 2.6,
                barSpacing: 2.8,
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
            SvaramIcon(.check, size: Self.doneIconSize, lineWidth: 2.3)
                .foregroundStyle(SvaramTokens.textOnAccent)
                .frame(width: Self.actionButtonSize, height: Self.actionButtonSize)
                .background(Circle().fill(SvaramTokens.accentAmber))
        }
        .buttonStyle(.plain)
        .help("Finish speaking and paste")
    }

    private var closeButton: some View {
        Button {
            appState.cancelVoiceSession()
        } label: {
            SvaramIcon(.close, size: Self.closeIconSize, lineWidth: 2.35)
                .foregroundStyle(SvaramTokens.textOnObsidian)
                .frame(width: Self.actionButtonSize, height: Self.actionButtonSize)
                .background(
                    Circle()
                        .fill(SvaramTokens.borderObsidianStrong)
                )
                .overlay(
                    Circle()
                        .strokeBorder(Color.white.opacity(0.24), lineWidth: 0.9)
                )
        }
        .buttonStyle(.plain)
        .help("Cancel recording (Esc)")
    }

    private func cleanStatusLabel(_ text: String) -> String {
        var clean = text.trimmingCharacters(in: .whitespacesAndNewlines)
        let prefixesToRemove = ["✨", "⚡", "📋", "💬", "✉️", "✓", "★", "☆", "✳️", "✻"]
        for prefix in prefixesToRemove {
            if clean.hasPrefix(prefix) {
                clean = clean.dropFirst(prefix.count).trimmingCharacters(in: .whitespaces)
            }
        }
        while clean.hasSuffix("...") {
            clean = String(clean.dropLast(3)).trimmingCharacters(in: .whitespaces)
        }
        while clean.hasSuffix("…") {
            clean = String(clean.dropLast()).trimmingCharacters(in: .whitespaces)
        }
        return clean
    }
}
