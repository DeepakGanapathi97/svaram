import SwiftUI

/// Svaram 5-Bar Resonant Waveform Brand Mark.
public struct SvaramWaveformLogo: View {
    public var barColor: Color
    public var centerAccent: Color

    public init(
        barColor: Color = SvaramTheme.textPrimary.opacity(0.9),
        centerAccent: Color = SvaramTheme.accentAmber
    ) {
        self.barColor = barColor
        self.centerAccent = centerAccent
    }

    public var body: some View {
        HStack(spacing: 2) {
            RoundedRectangle(cornerRadius: 1)
                .fill(barColor.opacity(0.85))
                .frame(width: 2.2, height: 9)
            RoundedRectangle(cornerRadius: 1)
                .fill(barColor.opacity(0.95))
                .frame(width: 2.2, height: 15)
            RoundedRectangle(cornerRadius: 1)
                .fill(centerAccent)
                .frame(width: 2.2, height: 18)
            RoundedRectangle(cornerRadius: 1)
                .fill(barColor.opacity(0.95))
                .frame(width: 2.2, height: 12)
            RoundedRectangle(cornerRadius: 1)
                .fill(barColor.opacity(0.85))
                .frame(width: 2.2, height: 7)
        }
        .accessibilityLabel(Text("Svaram waveform mark"))
    }
}
