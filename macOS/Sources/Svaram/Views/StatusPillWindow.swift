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
        self.level = .statusBar
        self.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        self.isOpaque = false
        self.backgroundColor = .clear
        self.hasShadow = false
        self.hidesOnDeactivate = false
        self.isMovableByWindowBackground = false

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

        // Start hidden — ONLY show when the user presses Option / records!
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
        // 44 points above bottom of visible frame ensures elevation above Dock and bezel
        let y = visibleFrame.minY + 44.0
        panel.setFrame(NSRect(x: x, y: y, width: width, height: height), display: true)
    }
}

// MARK: - Production Abstract Wave Animation (Replaces all real-time background step disclosures)
public struct AbstractWaveformView: View {
    public init() {}

    public var body: some View {
        TimelineView(.animation(minimumInterval: 1.0 / 60.0)) { timeline in
            let time = timeline.date.timeIntervalSinceReferenceDate
            HStack(alignment: .center, spacing: 3) {
                ForEach(0..<6, id: \.self) { index in
                    let phase = Double(index) * 0.75
                    let sine = sin(time * 5.2 + phase)
                    let normalized = (sine + 1.0) / 2.0
                    let height = CGFloat(5.0 + normalized * 14.0)

                    RoundedRectangle(cornerRadius: 1.5)
                        .fill(
                            LinearGradient(
                                colors: [
                                    Color(red: 0.35, green: 0.65, blue: 1.0),
                                    Color(red: 0.62, green: 0.42, blue: 0.98)
                                ],
                                startPoint: .bottom,
                                endPoint: .top
                            )
                        )
                        .frame(width: 3, height: height)
                }
            }
            .frame(height: 20)
        }
    }
}

// MARK: - SwiftUI Floating Pill View (Shows ONLY "Svaram", Waveform, Done & Close — Never Model IDs)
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
                pillContent
                    .padding(.horizontal, 16)
                    .padding(.vertical, 10)
                    .background(
                        Capsule()
                            .fill(Color(red: 0.09, green: 0.10, blue: 0.13).opacity(0.96))
                    )
                    .overlay(
                        Capsule()
                            .strokeBorder(borderGradient, lineWidth: 1.5)
                    )
                    .transition(.scale(scale: 0.95).combined(with: .opacity))
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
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
                colors: [Color(red: 0.26, green: 0.52, blue: 0.96), Color(red: 0.55, green: 0.36, blue: 0.96)],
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
            EmptyView()

        case .listeningPTT, .listeningLocked:
            listeningPillView

        case .processing:
            processingPillView

        case .completed(let msg):
            // Fallback if completed state is triggered: brief clean indicator
            HStack(spacing: 9) {
                Image(systemName: "checkmark.circle.fill")
                    .foregroundStyle(.green)
                    .font(.system(size: 14))

                Text(msg.isEmpty ? "Done" : msg)
                    .font(.system(size: 13, weight: .semibold, design: .rounded))
                    .foregroundStyle(.white)

                closeButton
            }

        case .error(let msg):
            HStack(spacing: 9) {
                Image(systemName: "exclamationmark.triangle.fill")
                    .foregroundStyle(.orange)
                    .font(.system(size: 14))

                Text(msg.isEmpty ? "Processing failed" : msg)
                    .font(.system(size: 13, weight: .semibold, design: .rounded))
                    .foregroundStyle(.white)
                    .lineLimit(1)

                closeButton
            }
        }
    }

    private var processingPillView: some View {
        HStack(spacing: 11) {
            // Brand Dot + "Svaram"
            HStack(spacing: 6) {
                Circle()
                    .fill(Color(red: 0.35, green: 0.65, blue: 1.0))
                    .frame(width: 7, height: 7)
                Text("Svaram")
                    .font(.system(size: 13, weight: .semibold, design: .rounded))
                    .foregroundStyle(.white)
            }

            // Abstract Waveform Animation (Replaces real-time step descriptions)
            AbstractWaveformView()

            // Close / Cancel Button
            closeButton
        }
    }

    private var listeningPillView: some View {
        HStack(spacing: 11) {
            // Brand label: ONLY "Svaram"
            HStack(spacing: 6) {
                Circle()
                    .fill(Color(red: 0.35, green: 0.65, blue: 1.0))
                    .frame(width: 7, height: 7)
                Text("Svaram")
                    .font(.system(size: 13, weight: .semibold, design: .rounded))
                    .foregroundStyle(.white)
            }

            // Live Audio Waveform Bars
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
                        .frame(width: 3, height: max(4, level * 20))
                        .animation(.linear(duration: 0.04), value: level)
                }
            }
            .frame(height: 20)

            // Done / Stop Speaking Button (finishes recording & pastes)
            Button {
                appState.finishVoiceSession()
            } label: {
                Image(systemName: "checkmark.circle.fill")
                    .font(.system(size: 16))
                    .foregroundStyle(Color(red: 0.45, green: 0.78, blue: 1.0))
            }
            .buttonStyle(.plain)
            .help("Finish speaking and paste")

            // Close / Dismiss Button (immediately closes pill)
            closeButton
        }
    }

    private var closeButton: some View {
        Button {
            appState.cancelVoiceSession()
        } label: {
            Image(systemName: "xmark.circle.fill")
                .font(.system(size: 16))
                .foregroundStyle(.white.opacity(0.75))
        }
        .buttonStyle(.plain)
        .help("Close Svaram pill (Esc)")
    }
}
