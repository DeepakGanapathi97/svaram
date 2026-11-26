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

        // Apply AppKit selector to prevent taking focus from active foreground apps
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
        let width: CGFloat = 400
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
        positionAtBottomCenter(panel: panel, width: 400, height: 72)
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

// MARK: - SwiftUI Floating Pill View (Symmetric: Checkmark on Left, Waveform Center, Close on Right)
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
                    .padding(.horizontal, 14)
                    .padding(.vertical, 8)
                    .background(
                        Capsule()
                            .fill(SvaramTheme.pillBg)
                            .background(
                                Capsule()
                                    .fill(.ultraThinMaterial)
                            )
                    )
                    .overlay(
                        Capsule()
                            .strokeBorder(borderGradient, lineWidth: 1.2)
                    )
                    .shadow(color: Color.black.opacity(0.35), radius: 12, x: 0, y: 5)
                    .shadow(color: Color.black.opacity(0.15), radius: 3, x: 0, y: 1)
                    .transition(.scale(scale: 0.95).combined(with: .opacity))
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }

    private var borderGradient: LinearGradient {
        switch appState.pillState {
        case .resting:
            return LinearGradient(
                colors: [Color.white.opacity(0.12), Color.white.opacity(0.04)],
                startPoint: .topLeading,
                endPoint: .bottomTrailing
            )
        case .listeningPTT, .listeningLocked:
            return LinearGradient(
                colors: [SvaramTheme.accentAmber.opacity(0.45), Color.white.opacity(0.10)],
                startPoint: .top,
                endPoint: .bottom
            )
        case .processing:
            return LinearGradient(
                colors: [Color.white.opacity(0.35), Color.white.opacity(0.12)],
                startPoint: .leading,
                endPoint: .trailing
            )
        case .completed:
            return LinearGradient(
                colors: [SvaramTheme.statusSuccess.opacity(0.75), Color.white.opacity(0.12)],
                startPoint: .leading,
                endPoint: .trailing
            )
        case .error(let msg):
            let isNoSpeech = msg.contains("Didn't catch") || msg.contains("No speech")
            let tint = isNoSpeech ? SvaramTheme.statusWarning : SvaramTheme.statusError
            return LinearGradient(
                colors: [tint.opacity(0.8), Color.white.opacity(0.12)],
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

        case .processing(let msg):
            HStack(spacing: 8) {
                Text(cleanPreciseData(msg.isEmpty ? appState.selectedMode.processingStatusText : msg))
                    .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                    .foregroundStyle(Color.white)
                    .lineLimit(1)
                    .fixedSize(horizontal: true, vertical: false)

                closeButton
            }

        case .completed(let msg):
            HStack(spacing: 8) {
                let isNoSpeech = msg.contains("No speech") || msg.contains("Too short") || msg.contains("Didn't catch")
                Image(systemName: isNoSpeech ? "waveform.badge.exclamationmark" : "checkmark.circle.fill")
                    .foregroundStyle(isNoSpeech ? SvaramTheme.statusWarning : SvaramTheme.statusSuccess)
                    .font(.system(size: 15))

                Text(cleanPreciseData(msg.isEmpty ? appState.selectedMode.completedStatusText : msg))
                    .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                    .foregroundStyle(Color.white)
                    .lineLimit(1)
                    .fixedSize(horizontal: true, vertical: false)

                closeButton
            }

        case .error(let msg):
            let isNoSpeech = msg.contains("Didn't catch") || msg.contains("No speech")
            HStack(spacing: 8) {
                Image(systemName: isNoSpeech ? "waveform.badge.exclamationmark" : "exclamationmark.triangle.fill")
                    .foregroundStyle(isNoSpeech ? SvaramTheme.statusWarning : SvaramTheme.statusError)
                    .font(.system(size: 15))

                Text(cleanPreciseData(msg.isEmpty ? "Couldn't finish" : msg))
                    .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                    .foregroundStyle(Color.white)
                    .lineLimit(1)
                    .fixedSize(horizontal: true, vertical: false)

                closeButton
            }
        }
    }

    private func cleanPreciseData(_ text: String) -> String {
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

    private var listeningPillView: some View {
        HStack(spacing: 12) {
            // Left: Done / Finish Speaking Button (finishes recording & pastes)
            Button {
                appState.finishVoiceSession()
            } label: {
                Image(systemName: "checkmark.circle.fill")
                    .font(.system(size: 16, weight: .semibold))
                    .foregroundStyle(Color.white)
            }
            .buttonStyle(.plain)
            .help("Finish speaking and paste")

            // Center: 14 Live Audio Waveform Bars (center Resonant Amber bar per UDS)
            HStack(alignment: .center, spacing: 2.5) {
                ForEach(Array(audioService.waveformLevels.prefix(14).enumerated()), id: \.offset) { idx, level in
                    RoundedRectangle(cornerRadius: 1.5)
                        .fill(idx == 6 || idx == 7 ? SvaramTheme.accentAmber : Color.white.opacity(0.92))
                        .frame(width: 3, height: max(4, level * 20))
                        .animation(.linear(duration: 0.04), value: level)
                }
            }
            .frame(height: 20)
            .padding(.horizontal, 2)

            // Right: Close / Dismiss Button (immediately closes pill)
            closeButton
        }
    }

    private var closeButton: some View {
        Button {
            appState.cancelVoiceSession()
        } label: {
            Image(systemName: "xmark.circle.fill")
                .font(.system(size: 15, weight: .medium))
                .foregroundStyle(Color.white.opacity(0.78))
        }
        .buttonStyle(.plain)
        .help("Cancel recording (Esc)")
    }
}
