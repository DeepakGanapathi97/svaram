import SwiftUI
import SvaramModels
import SvaramDesign

/// Live audio-reactive vertical capsule bars echoing Svaram's 5-bar waveform mark with amber resonance.
public struct AcousticLiveBarsView: View {
    public let levels: [CGFloat]
    public let isActive: Bool
    public var barCount: Int
    public var barWidth: CGFloat
    public var barSpacing: CGFloat
    public var maxHeight: CGFloat
    public var restingHeight: CGFloat
    public var highlightIndex: Int
    /// Draws neutral bars for light or dark document surfaces instead of the dark pill.
    public var onSurface: Bool

    public init(
        levels: [CGFloat],
        isActive: Bool,
        barCount: Int = 8,
        barWidth: CGFloat = 5,
        barSpacing: CGFloat = 6,
        maxHeight: CGFloat = 38,
        restingHeight: CGFloat = 6,
        highlightIndex: Int = 4,
        onSurface: Bool = false
    ) {
        self.onSurface = onSurface
        self.levels = levels
        self.isActive = isActive
        self.barCount = barCount
        self.barWidth = barWidth
        self.barSpacing = barSpacing
        self.maxHeight = maxHeight
        self.restingHeight = restingHeight
        self.highlightIndex = highlightIndex
    }

    private static let envelopeWeights: [CGFloat] = [0.56, 0.80, 0.96, 1.0, 0.88, 0.72, 0.90, 0.60]
    private static let restingDotHeights: [CGFloat] = [5, 5, 7, 9, 6, 7, 5, 5]

    public var body: some View {
        HStack(alignment: .center, spacing: barSpacing) {
            ForEach(0..<barCount, id: \.self) { index in
                let isAmber = (index == highlightIndex)
                let height = barHeight(for: index)
                Capsule()
                    .fill(barColor(isAmber: isAmber, isActive: isActive, index: index))
                    .frame(width: barWidth, height: height)
                    .animation(SvaramMotion.easeOut(SvaramMotion.fastDuration), value: height)
            }
        }
        .frame(height: maxHeight)
    }

    private func barHeight(for index: Int) -> CGFloat {
        guard isActive else {
            let dot = index < Self.restingDotHeights.count ? Self.restingDotHeights[index] : restingHeight
            return min(maxHeight, max(4, dot * (barWidth / 5.0)))
        }
        let sampleIdx = max(0, levels.count - barCount + index)
        let raw = sampleIdx < levels.count ? levels[sampleIdx] : 0.12
        let weight = Self.envelopeWeights[index % Self.envelopeWeights.count]
        let scaled = restingHeight + (raw * weight * (maxHeight - restingHeight))
        return min(maxHeight, max(restingHeight, scaled))
    }

    private func barColor(isAmber: Bool, isActive: Bool, index: Int) -> Color {
        if isAmber {
            return isActive ? SvaramTokens.accentBase : SvaramTokens.accentStrong
        }
        if onSurface {
            return isActive ? SvaramTokens.textSecondary : SvaramTokens.textMuted.opacity(0.5)
        }
        if !isActive {
            let edgeDistance = abs(index - (barCount / 2))
            if edgeDistance <= 1 {
                return SvaramTokens.hudTextMuted
            }
            return SvaramTokens.hudMuted
        }
        return SvaramTokens.hudText
    }
}
