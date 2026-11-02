import SwiftUI

/// WaveformMark displays the warm amber waveform-bars brand mark.
/// Replaces the sparkle logo per UI/UX §3.
public struct WaveformMark: View {
    public var size: CGFloat
    public var isLive: Bool
    public var color: Color

    public init(size: CGFloat = 16, isLive: Bool = false, color: Color = SvaramTheme.accentFill) {
        self.size = size
        self.isLive = isLive
        self.color = color
    }

    public var body: some View {
        HStack(alignment: .center, spacing: size * 0.16) {
            bar(heightRatio: 0.45)
            bar(heightRatio: 0.85)
            bar(heightRatio: 1.0)
            bar(heightRatio: 0.65)
            bar(heightRatio: 0.35)
        }
        .frame(width: size, height: size)
        .accessibilityLabel(Text("Svaram brand mark"))
    }

    @ViewBuilder
    private func bar(heightRatio: CGFloat) -> some View {
        RoundedRectangle(cornerRadius: size * 0.1)
            .fill(color)
            .frame(width: max(1.5, size * 0.12), height: size * heightRatio)
    }
}
