import SwiftUI

/// StatusBadge provides a small indicator tag with a status dot and label.
public struct StatusBadge: View {
    public let text: String
    public var dotColor: Color

    public init(text: String, dotColor: Color = SvaramTheme.statusLive) {
        self.text = text
        self.dotColor = dotColor
    }

    public var body: some View {
        HStack(spacing: 5) {
            Circle()
                .fill(dotColor)
                .frame(width: 6, height: 6)

            Text(text)
                .font(.system(size: 11, weight: .semibold))
                .foregroundStyle(SvaramTheme.textSecondary)
        }
        .padding(.horizontal, 7)
        .padding(.vertical, 3)
        .background(SvaramTheme.surfaceRaisedBg, in: Capsule())
        .overlay(
            Capsule().strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }
}
