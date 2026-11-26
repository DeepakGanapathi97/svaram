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

    private func setupPanel() {
        let width: CGFloat = 360
        let height: CGFloat = 72
        let rect = NSRect(x: 0, y: 0, width: width, height: height)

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

        positionAtBottomCenter(panel: panel, width: width, height: height)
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
        positionAtBottomCenter(panel: panel, width: 360, height: 72)
    }

    private func positionAtBottomCenter(panel: NSPanel, width: CGFloat, height: CGFloat) {
        let mouseLocation = NSEvent.mouseLocation
        let screen = NSScreen.screens.first(where: { NSMouseInRect(mouseLocation, $0.frame, false) })
            ?? NSScreen.main
            ?? NSScreen.screens.first

        guard let targetScreen = screen else { return }
        let visibleFrame = targetScreen.visibleFrame
        let x = visibleFrame.midX - (width / 2.0)
        let y = visibleFrame.minY + 44.0
        panel.setFrame(NSRect(x: x, y: y, width: width, height: height), display: true)
    }
}

// MARK: - Obsidian Audio-Reactive Floating Pill View
public struct StatusPillView: View {
    @ObservedObject var appState: AppState
    @ObservedObject var audioService: AudioCaptureService

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
    }

    private var currentPeakLevel: CGFloat {
        audioService.waveformLevels.max() ?? 0.12
    }

    public var body: some View {
        ZStack {
            if appState.pillState != .resting {
                pillContent
                    .padding(.horizontal, 14)
                    .padding(.vertical, 9)
                    .frame(minWidth: 230, minHeight: 50)
                    .background(
                        Capsule()
                            .fill(SvaramTokens.bgObsidian.opacity(0.96))
                    )
                    .overlay(
                        Capsule()
                            .strokeBorder(stateBorderColor, lineWidth: borderWidth)
                    )
                    .shadow(color: Color.black.opacity(0.45), radius: 14, x: 0, y: 6)
                    .shadow(color: glowColor.opacity(0.22), radius: 8, x: 0, y: 0)
                    .transition(.scale(scale: 0.95).combined(with: .opacity))
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }

    private var borderWidth: CGFloat {
        switch appState.pillState {
        case .listeningPTT, .listeningLocked:
            return currentPeakLevel > 0.55 ? 1.6 : 1.2
        default:
            return 1.25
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
            let isNoSpeech = msg.contains("No speech") || msg.contains("Too short")
            return isNoSpeech ? SvaramTokens.accentPrimary : SvaramTokens.statusSuccessBright.opacity(0.85)
        case .error:
            return SvaramTokens.statusError.opacity(0.9)
        }
    }

    private var glowColor: Color {
        switch appState.pillState {
        case .listeningPTT, .listeningLocked:
            return currentPeakLevel > 0.45 ? SvaramTokens.accentAmber : .clear
        case .processing:
            return SvaramTokens.accentPrimary
        case .completed:
            return SvaramTokens.statusSuccessBright
        case .error:
            return SvaramTokens.statusError
        case .resting:
            return .clear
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
            HStack(spacing: 12) {
                Circle()
                    .fill(SvaramTokens.accentPrimary)
                    .frame(width: 7, height: 7)

                HStack(spacing: 8) {
                    ProgressView()
                        .controlSize(.small)
                        .tint(SvaramTokens.accentAmber)
                        .scaleEffect(0.78)

                    Text(cleanStatusLabel(msg.isEmpty ? appState.selectedMode.processingStatusText : msg))
                        .font(SvaramFonts.sans(12.5, weight: .medium))
                        .foregroundStyle(SvaramTokens.textOnObsidian)
                        .lineLimit(1)
                        .fixedSize(horizontal: true, vertical: false)
                }

                closeButton
            }

        case .completed(let msg):
            let isNoSpeech = msg.contains("No speech") || msg.contains("Too short")
            let textColor = isNoSpeech ? SvaramTokens.accentAmberBright : SvaramTokens.statusSuccessBright
            HStack(spacing: 10) {
                Circle()
                    .fill(textColor)
                    .frame(width: 7, height: 7)

                SvaramIcon(isNoSpeech ? .waveform : .check, size: 13.5, lineWidth: 2.2)
                    .foregroundStyle(textColor)

                Text(cleanStatusLabel(msg.isEmpty ? appState.selectedMode.completedStatusText : msg))
                    .font(SvaramFonts.sans(12.5, weight: .semibold))
                    .foregroundStyle(textColor)
                    .lineLimit(1)
                    .fixedSize(horizontal: true, vertical: false)

                closeButton
            }

        case .error(let msg):
            HStack(spacing: 10) {
                Circle()
                    .fill(SvaramTokens.statusErrorBright)
                    .frame(width: 7, height: 7)

                SvaramIcon(.alert, size: 13.5, lineWidth: 2.0)
                    .foregroundStyle(SvaramTokens.statusErrorBright)

                Text(cleanStatusLabel(msg.isEmpty ? "Set Gemini API Key" : msg))
                    .font(SvaramFonts.sans(12, weight: .medium))
                    .foregroundStyle(Color(red: 0.99, green: 0.72, blue: 0.72))
                    .lineLimit(1)
                    .fixedSize(horizontal: true, vertical: false)

                closeButton
            }
        }
    }

    private var listeningPillView: some View {
        let isCapturing = audioService.isRecording && currentPeakLevel > 0.14
        return HStack(spacing: 14) {
            Circle()
                .fill(SvaramTokens.accentAmber)
                .frame(width: 7, height: 7)

            AcousticLiveBarsView(
                levels: audioService.waveformLevels,
                isActive: audioService.isRecording ? isCapturing : false,
                barCount: 6,
                barWidth: 3.5,
                barSpacing: 4.0,
                maxHeight: 24,
                restingHeight: 5,
                highlightIndex: 4
            )

            HStack(spacing: 6) {
                Button {
                    appState.finishVoiceSession()
                } label: {
                    SvaramIcon(.check, size: 11.5, lineWidth: 2.4)
                        .foregroundStyle(SvaramTokens.textOnAccent)
                        .frame(width: 24, height: 24)
                        .background(Circle().fill(SvaramTokens.accentAmber))
                }
                .buttonStyle(.plain)
                .help("Finish speaking and paste")

                closeButton
            }
        }
    }

    private var closeButton: some View {
        Button {
            appState.cancelVoiceSession()
        } label: {
            SvaramIcon(.close, size: 10.5, lineWidth: 2.1)
                .foregroundStyle(SvaramTokens.textOnObsidianMuted)
                .frame(width: 24, height: 24)
                .background(Circle().fill(SvaramTokens.bgObsidianControl))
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
