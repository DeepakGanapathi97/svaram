import SwiftUI

/// SectionHeader provides consistent typographic hierarchy for tab sections.
public struct SectionHeader: View {
    public let title: String
    public var subtitle: String?

    public init(title: String, subtitle: String? = nil) {
        self.title = title
        self.subtitle = subtitle
    }

    public var body: some View {
        VStack(alignment: .leading, spacing: 3) {
            Text(title)
                .font(.system(size: 15, weight: .bold))
                .foregroundStyle(SvaramTheme.textPrimary)

            if let subtitle = subtitle {
                Text(subtitle)
                    .font(.system(size: 12))
                    .foregroundStyle(SvaramTheme.textMuted)
            }
        }
    }
}
