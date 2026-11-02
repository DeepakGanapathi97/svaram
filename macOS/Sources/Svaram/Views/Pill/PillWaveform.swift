// macOS/Sources/Svaram/Views/Pill/PillWaveform.swift
// Live and animated waveform visualizers for the Svaram floating pill (UI/UX §5).

import SwiftUI
import AppKit

/// 14 live audio bars representing real-time microphone amplitude while listening.
public struct LiveWaveformView: View {
    @ObservedObject var audioService: AudioCaptureService

    public init(audioService: AudioCaptureService) {
        self.audioService = audioService
    }

    public var body: some View {
        HStack(alignment: .center, spacing: 2.5) {
            ForEach(Array(audioService.waveformLevels.prefix(14).enumerated()), id: \.offset) { _, level in
                RoundedRectangle(cornerRadius: 1.5)
                    .fill(
                        LinearGradient(
                            colors: [SvaramTheme.accentFill, SvaramTheme.accentSecondary],
                            startPoint: .bottom,
                            endPoint: .top
                        )
                    )
                    .frame(width: 2.5, height: max(4, level * 20))
                    .animation(.linear(duration: 0.04), value: level)
            }
        }
        .frame(height: 20)
    }
}

/// 6 animated bars providing a smooth motion wave while the server processes audio.
public struct AnimatedWaveformView: View {
    public init() {}

    public var body: some View {
        TimelineView(.animation(minimumInterval: 1.0 / 60.0)) { timeline in
            let time = timeline.date.timeIntervalSinceReferenceDate
            HStack(alignment: .center, spacing: 3) {
                ForEach(0..<6, id: \.self) { index in
                    let phase = Double(index) * 0.75
                    let sine = sin(time * 5.5 + phase)
                    let normalized = (sine + 1.0) / 2.0
                    let height = CGFloat(5.0 + normalized * 14.0)

                    RoundedRectangle(cornerRadius: 1.5)
                        .fill(
                            LinearGradient(
                                colors: [SvaramTheme.accentFill, SvaramTheme.accentSecondary],
                                startPoint: .bottom,
                                endPoint: .top
                            )
                        )
                        .frame(width: 2.5, height: height)
                }
            }
            .frame(height: 20)
        }
    }
}
