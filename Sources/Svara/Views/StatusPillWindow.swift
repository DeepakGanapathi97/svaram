import SwiftUI
import AppKit

// MARK: - Non-Activating NSPanel (Replicates Wispr Flow's statusWindow + panel_activation.node)
public final class NonActivatingStatusPanel: NSPanel {
    public init(contentRect: NSRect) {
        super.init(
            contentRect: contentRect,
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false
        )

        self.isFloatingPanel = true
        self.level = .screenSaver
        self.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        self.isOpaque = false
        self.backgroundColor = .clear
        self.hasShadow = false
        self.hidesOnDeactivate = false
        self.isMovableByWindowBackground = true

        // Apply Objective-C selector discovered in Wispr Flow's panel_activation.node (ev_954d4bae...)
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
        let width: CGFloat = 480
        let height: CGFloat = 68
        let rect = NSRect(x: 0, y: 0, width: width, height: height)

        let panel = NonActivatingStatusPanel(contentRect: rect)
        let hostingView = NSHostingView(rootView: StatusPillView(appState: appState))
        hostingView.frame = rect
        panel.contentView = hostingView

        positionAtBottomCenter(panel: panel, width: width, height: height)
        self.panel = panel

        if appState.showFloatingPill {
            panel.orderFrontRegardless()
        }

        appState.onFloatingPillVisibilityChanged = { [weak self] visible in
            guard let self = self, let panel = self.panel else { return }
            if visible {
                self.reposition()
                panel.orderFrontRegardless()
            } else {
                panel.orderOut(nil)
            }
        }
    }

    public func reposition() {
        guard let panel = panel else { return }
        positionAtBottomCenter(panel: panel, width: 480, height: 68)
    }

    private func positionAtBottomCenter(panel: NSPanel, width: CGFloat, height: CGFloat) {
        let mouseLocation = NSEvent.mouseLocation
        let screen = NSScreen.screens.first(where: { NSMouseInRect(mouseLocation, $0.frame, false) })
            ?? NSScreen.main
            ?? NSScreen.screens.first

        guard let targetScreen = screen else { return }
        let visibleFrame = targetScreen.visibleFrame
        let x = visibleFrame.midX - (width / 2.0)
        let y = visibleFrame.minY + 14.0
        panel.setFrame(NSRect(x: x, y: y, width: width, height: height), display: true)
    }
}

// MARK: - SwiftUI Floating Pill View
public struct StatusPillView: View {
    @ObservedObject var appState: AppState
    @ObservedObject var audioService: AudioCaptureService

    public init(appState: AppState) {
        self.appState = appState
        self.audioService = appState.audioService
    }

    public var body: some View {
        ZStack {
            pillContent
                .padding(.horizontal, 14)
                .padding(.vertical, 8)
                .background(
                    Capsule()
                        .fill(Color(red: 0.09, green: 0.10, blue: 0.13).opacity(0.95))
                )
                .overlay(
                    Capsule()
                        .strokeBorder(borderGradient, lineWidth: isActiveState ? 1.6 : 1.0)
                )
                .shadow(color: Color.black.opacity(0.28), radius: 12, x: 0, y: 5)
                .scaleEffect(isActiveState ? 1.02 : (appState.isPillHovering ? 1.0 : 0.96))
                .animation(.spring(response: 0.28, dampingFraction: 0.78), value: appState.pillState)
                .animation(.easeInOut(duration: 0.18), value: appState.isPillHovering)
                .onHover { hovering in
                    appState.isPillHovering = hovering
                }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }

    private var isActiveState: Bool {
        switch appState.pillState {
        case .resting: return false
        default: return true
        }
    }

    private var borderGradient: LinearGradient {
        switch appState.pillState {
        case .resting:
            return LinearGradient(
                colors: [Color.white.opacity(0.22), Color.white.opacity(0.10)],
                startPoint: .topLeading,
                endPoint: .bottomTrailing
            )
        case .listeningPTT, .listeningLocked:
            return LinearGradient(
                colors: [Color(red: 0.26, green: 0.52, blue: 0.96), Color(red: 0.61, green: 0.32, blue: 0.88)],
                startPoint: .leading,
                endPoint: .trailing
            )
        case .processing:
            return LinearGradient(
                colors: [Color.blue, Color.purple, Color.pink],
                startPoint: .leading,
                endPoint: .trailing
            )
        case .completed:
            return LinearGradient(
                colors: [Color.green.opacity(0.85), Color.mint.opacity(0.65)],
                startPoint: .leading,
                endPoint: .trailing
            )
        case .error:
            return LinearGradient(
                colors: [Color.red.opacity(0.9), Color.orange.opacity(0.8)],
                startPoint: .leading,
                endPoint: .trailing
            )
        }
    }

    @ViewBuilder
    private var pillContent: some View {
        switch appState.pillState {
        case .resting:
            restingPillView

        case .listeningPTT:
            listeningPillView(isLocked: false)

        case .listeningLocked:
            listeningPillView(isLocked: true)

        case .processing(let detail):
            HStack(spacing: 10) {
                ProgressView()
                    .controlSize(.small)
                    .tint(.white)
                Image(systemName: "sparkles")
                    .foregroundStyle(Color(red: 0.45, green: 0.68, blue: 1.0))
                Text("Svara (\(detail))...")
                    .font(.system(size: 12, weight: .semibold, design: .rounded))
                    .foregroundStyle(.white)
            }

        case .completed(let message):
            HStack(spacing: 8) {
                Image(systemName: "checkmark.circle.fill")
                    .foregroundStyle(.green)
                    .font(.system(size: 14))
                Text(message)
                    .font(.system(size: 12, weight: .semibold, design: .rounded))
                    .foregroundStyle(.white)
                    .lineLimit(1)
            }

        case .error(let err):
            HStack(spacing: 8) {
                Image(systemName: "exclamationmark.triangle.fill")
                    .foregroundStyle(.orange)
                    .font(.system(size: 14))
                Text(err)
                    .font(.system(size: 11.5, weight: .medium, design: .rounded))
                    .foregroundStyle(.white)
                    .lineLimit(1)
                Button("Open Svara") {
                    appState.onOpenHubRequested?()
                }
                .buttonStyle(.borderedProminent)
                .controlSize(.mini)
            }
        }
    }

    private var restingPillView: some View {
        HStack(spacing: 10) {
            Button {
                appState.toggleVoiceSessionFromUI()
            } label: {
                HStack(spacing: 6) {
                    Circle()
                        .fill(appState.apiKey.isEmpty ? Color.orange : Color(red: 0.26, green: 0.52, blue: 0.96))
                        .frame(width: 7, height: 7)
                    Text("Svara • Hold \(appState.selectedHotkey.pillBadge)")
                        .font(.system(size: 11.5, weight: .semibold, design: .rounded))
                        .foregroundStyle(.white)
                }
            }
            .buttonStyle(.plain)

            Divider()
                .frame(height: 12)
                .overlay(Color.white.opacity(0.25))

            Button {
                cycleOutputMode()
            } label: {
                HStack(spacing: 4) {
                    Image(systemName: appState.selectedMode.iconName)
                        .font(.system(size: 10.5))
                        .foregroundStyle(Color(red: 0.45, green: 0.68, blue: 1.0))
                    Text(appState.selectedMode.shortLabel)
                        .font(.system(size: 11, weight: .medium, design: .rounded))
                        .foregroundStyle(.white.opacity(0.85))
                }
            }
            .buttonStyle(.plain)

            if appState.isPillHovering {
                Divider()
                    .frame(height: 12)
                    .overlay(Color.white.opacity(0.25))

                Button {
                    appState.onOpenHubRequested?()
                } label: {
                    Image(systemName: "macwindow")
                        .font(.system(size: 11))
                        .foregroundStyle(.white.opacity(0.8))
                }
                .buttonStyle(.plain)
            }
        }
    }

    private func listeningPillView(isLocked: Bool) -> some View {
        HStack(spacing: 10) {
            Button {
                appState.cancelVoiceSession()
            } label: {
                Image(systemName: "xmark.circle.fill")
                    .font(.system(size: 15))
                    .foregroundStyle(.white.opacity(0.75))
            }
            .buttonStyle(.plain)

            HStack(spacing: 4) {
                Image(systemName: appState.selectedMode.iconName)
                    .font(.system(size: 10.5))
                Text(appState.selectedMode.shortLabel)
                    .font(.system(size: 11, weight: .semibold, design: .rounded))
            }
            .foregroundStyle(Color(red: 0.55, green: 0.78, blue: 1.0))
            .padding(.horizontal, 7)
            .padding(.vertical, 3)
            .background(Color.blue.opacity(0.22), in: Capsule())

            HStack(alignment: .center, spacing: 2.5) {
                ForEach(Array(audioService.waveformLevels.enumerated()), id: \.offset) { _, level in
                    RoundedRectangle(cornerRadius: 1.5)
                        .fill(
                            LinearGradient(
                                colors: [Color(red: 0.45, green: 0.72, blue: 1.0), .white],
                                startPoint: .bottom,
                                endPoint: .top
                            )
                        )
                        .frame(width: 3, height: max(4, level * 22))
                        .animation(.linear(duration: 0.04), value: level)
                }
            }
            .frame(height: 22)

            Text(formatDuration(audioService.recordingDuration))
                .font(.system(size: 11, weight: .medium, design: .monospaced))
                .foregroundStyle(.white.opacity(0.8))

            Button {
                appState.finishVoiceSession()
            } label: {
                HStack(spacing: 4) {
                    Image(systemName: isLocked ? "stop.circle.fill" : "arrow.up.circle.fill")
                        .font(.system(size: 15))
                        .foregroundStyle(Color(red: 0.45, green: 0.72, blue: 1.0))
                    if isLocked {
                        Text("Done")
                            .font(.system(size: 11, weight: .semibold, design: .rounded))
                            .foregroundStyle(.white)
                    }
                }
            }
            .buttonStyle(.plain)
        }
    }

    private func cycleOutputMode() {
        let all = OutputMode.allCases
        if let idx = all.firstIndex(of: appState.selectedMode) {
            let nextIdx = (idx + 1) % all.count
            appState.selectedMode = all[nextIdx]
        }
    }

    private func formatDuration(_ seconds: TimeInterval) -> String {
        let total = Int(seconds)
        let mins = total / 60
        let secs = total % 60
        return String(format: "%d:%02d", mins, secs)
    }
}
