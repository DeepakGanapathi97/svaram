import SwiftUI

/// Renders Svaram's canonical 5-bar obsidian and amber acoustic squircle mark cleanly in vector form.
public struct SvaramBrandMark: View {
    public var size: CGFloat
    public var showBorder: Bool

    public init(size: CGFloat = 28, showBorder: Bool = true) {
        self.size = size
        self.showBorder = showBorder
    }

    public var body: some View {
        let corner = size * (191.0 / 850.0)
        ZStack {
            RoundedRectangle(cornerRadius: corner, style: .continuous)
                .fill(
                    LinearGradient(
                        colors: [
                            Color(red: 0.1059, green: 0.1137, blue: 0.1412),
                            Color(red: 0.0510, green: 0.0549, blue: 0.0667)
                        ],
                        startPoint: .top,
                        endPoint: .bottom
                    )
                )

            if showBorder {
                RoundedRectangle(cornerRadius: corner, style: .continuous)
                    .strokeBorder(Color.white.opacity(0.13), lineWidth: max(0.75, size * 0.02))
            }

            HStack(alignment: .center, spacing: size * 0.042) {
                barView(heightRatio: 0.22, isAmber: false)
                barView(heightRatio: 0.42, isAmber: false)
                barView(heightRatio: 0.56, isAmber: false)
                barView(heightRatio: 0.38, isAmber: true)
                barView(heightRatio: 0.20, isAmber: false)
            }
        }
        .frame(width: size, height: size)
    }

    private func barView(heightRatio: CGFloat, isAmber: Bool) -> some View {
        let barW = max(1.8, size * 0.077)
        let barH = max(3.0, size * heightRatio)
        return Capsule()
            .fill(
                LinearGradient(
                    colors: isAmber
                        ? [SvaramTokens.accentAmberBright, SvaramTokens.accentAmber, SvaramTokens.accentPrimary]
                        : [Color(red: 0.9804, green: 0.9804, blue: 0.9804), Color(red: 0.8824, green: 0.8863, blue: 0.9020)],
                    startPoint: .top,
                    endPoint: .bottom
                )
            )
            .frame(width: barW, height: barH)
    }
}

public extension SvaramIconName {
    static func named(_ rawValue: String, fallback: SvaramIconName = .waveform) -> SvaramIconName {
        SvaramIconName(rawValue: rawValue) ?? fallback
    }
}

/// Renders HotkeyOption labels cleanly without OS color emojis on any platform.
public struct HotkeyChipLabel: View {
    public let hotkey: HotkeyOption
    public var compact: Bool

    public init(_ hotkey: HotkeyOption, compact: Bool = false) {
        self.hotkey = hotkey
        self.compact = compact
    }

    public var body: some View {
        HStack(spacing: 5) {
            if hotkey == .fnGlobe {
                SvaramIcon(.globe, size: compact ? 11.5 : 13, lineWidth: 1.75)
                Text(compact ? "Fn" : "Fn / Globe")
            } else if hotkey == .rightOption {
                Text(compact ? "⌥ Right" : "Right Option (⌥ Right)")
            } else {
                Text(compact ? "⌥ Left" : "Left Option (⌥ Left)")
            }
        }
    }
}
