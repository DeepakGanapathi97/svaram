import SwiftUI

/// Informational card explaining Direct Verbatim Transcription (0 rewrite tokens).
public struct DirectTranscriptCardView: View {
    public init() {}

    public var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 8) {
                Image(systemName: "waveform")
                    .font(.system(size: 15, weight: .semibold))
                    .foregroundStyle(SvaramTheme.accentPrimary)

                Text("Direct Verbatim Transcription")
                    .font(SvaramTheme.fontSans(size: 14, weight: .semibold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Spacer()

                HStack(spacing: 4) {
                    Image(systemName: "bolt.fill")
                        .font(.system(size: 10))
                    Text("Fastest • 0 Rewrite Tokens")
                        .font(SvaramTheme.fontSans(size: 11, weight: .semibold))
                }
                .foregroundStyle(SvaramTheme.statusSuccess)
                .padding(.horizontal, 10)
                .padding(.vertical, 3.5)
                .background(SvaramTheme.statusSuccess.opacity(0.14), in: Capsule())
            }

            Text("Transcribes your speech exactly as spoken with zero modifications or formatting adjustments for maximum speed.")
                .font(SvaramTheme.fontSans(size: 12.5))
                .foregroundStyle(SvaramTheme.textSecondary)
                .lineSpacing(3)

            HStack(spacing: 12) {
                Label("Single-pass Speech-to-Text only", systemImage: "checkmark.circle.fill")
                Label("No style rewriting prompts applied", systemImage: "checkmark.circle.fill")
                Label("Zero extra LLM latency", systemImage: "checkmark.circle.fill")
            }
            .font(SvaramTheme.fontSans(size: 11.5, weight: .medium))
            .foregroundStyle(SvaramTheme.accentPrimary)
        }
        .padding(SvaramTheme.spaceMd)
        .background(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .fill(SvaramTheme.surfaceRaisedBg)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }
}

/// Informational card summarizing Smart Contextual intent routing rules.
public struct SmartContextualGuidelinesCardView: View {
    public init() {}

    public var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 8) {
                Image(systemName: "sparkles")
                    .font(.system(size: 15, weight: .semibold))
                    .foregroundStyle(SvaramTheme.accentPrimary)

                Text("Smart Contextual Prompt Architecture")
                    .font(SvaramTheme.fontSans(size: 14, weight: .semibold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Spacer()

                HStack(spacing: 4) {
                    Image(systemName: "cpu")
                        .font(.system(size: 10))
                    Text("Intent-Adaptive")
                        .font(SvaramTheme.fontSans(size: 11, weight: .semibold))
                }
                .foregroundStyle(SvaramTheme.accentPrimary)
                .padding(.horizontal, 10)
                .padding(.vertical, 3.5)
                .background(SvaramTheme.accentSubtle, in: Capsule())
            }

            Text("Automatically understands your target app, window title, cursor selection, and spoken intent to shape paste-ready output across questions, agent directives, debug briefs, code reviews, specs, chat, and email. Password fields stay excluded.")
                .font(SvaramTheme.fontSans(size: 12.5))
                .foregroundStyle(SvaramTheme.textSecondary)
                .lineSpacing(3)

            HStack(spacing: 12) {
                Label("Context-aware routing", systemImage: "app.badge")
                Label("Domain prompt structure", systemImage: "list.bullet.rectangle")
                Label("100% Automatic", systemImage: "wand.and.stars")
            }
            .font(SvaramTheme.fontSans(size: 11.5, weight: .medium))
            .foregroundStyle(SvaramTheme.accentPrimary)
        }
        .padding(SvaramTheme.spaceMd)
        .background(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .fill(SvaramTheme.surfaceRaisedBg)
        )
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius, style: .continuous)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }
}
