import SwiftUI

/// SvaramCard provides a standardized surface container with token-based border, background, and radius.
public struct SvaramCard<Content: View>: View {
    public var padding: CGFloat
    public var content: () -> Content

    public init(padding: CGFloat = 16, @ViewBuilder content: @escaping () -> Content) {
        self.padding = padding
        self.content = content
    }

    public var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            content()
        }
        .padding(padding)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }
}
