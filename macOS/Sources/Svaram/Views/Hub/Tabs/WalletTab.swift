// macOS/Sources/Svaram/Views/Hub/Tabs/WalletTab.swift
// Native prepaid wallet tab displaying minutes remaining, top-up packs, and usage breakdown (< 300 lines).

import SwiftUI

public struct WalletTab: View {
    @ObservedObject var appState: AppState
    @ObservedObject var walletStore: WalletStore

    public init(appState: AppState) {
        self.appState = appState
        self.walletStore = appState.walletStore
    }

    public var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                headerView

                if walletStore.isLowBalance {
                    lowBalanceBanner
                }

                balanceOverviewCard

                topUpPacksSection

                usageSummarySection

                accountAndBillingFooter
            }
            .padding(28)
        }
        .background(SvaramTheme.canvasBg)
    }

    // MARK: - Header

    private var headerView: some View {
        HStack(alignment: .firstTextBaseline) {
            VStack(alignment: .leading, spacing: 4) {
                Text("Wallet & Balance")
                    .font(.system(size: 28, weight: .regular))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Text("Prepaid speech minutes for fast, accurate dictation. ₹1 = 60 seconds.")
                    .font(SvaramTheme.fontSans(size: 13))
                    .foregroundStyle(SvaramTheme.textSecondary)
            }

            Spacer()

            Button {
                Task { await walletStore.fetchBalance() }
            } label: {
                HStack(spacing: 5) {
                    if walletStore.isLoading {
                        ProgressView().controlSize(.small)
                    } else {
                        Image(systemName: "arrow.clockwise")
                            .font(.system(size: 11, weight: .semibold))
                    }
                    Text("Refresh")
                        .font(SvaramTheme.fontSans(size: 11.5, weight: .medium))
                }
                .foregroundStyle(SvaramTheme.textSecondary)
                .padding(.horizontal, 10)
                .padding(.vertical, 5)
                .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                .overlay(
                    RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
                        .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
                )
            }
            .buttonStyle(.plain)
            .disabled(walletStore.isLoading)
        }
    }

    // MARK: - Low Balance Banner

    private var lowBalanceBanner: some View {
        HStack(spacing: 12) {
            Image(systemName: "exclamationmark.circle.fill")
                .font(.system(size: 16))
                .foregroundStyle(SvaramTheme.statusWarning)

            VStack(alignment: .leading, spacing: 2) {
                Text("Low balance")
                    .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Text("You have under 30 minutes remaining. Top up to keep dictating uninterrupted.")
                    .font(SvaramTheme.fontSans(size: 11.5))
                    .foregroundStyle(SvaramTheme.textSecondary)
            }

            Spacer()

            Button("Top up now") {
                appState.openTopUp()
            }
            .font(SvaramTheme.fontSans(size: 12, weight: .semibold))
            .foregroundStyle(SvaramTheme.accentOnFill)
            .padding(.horizontal, 12)
            .padding(.vertical, 6)
            .background(SvaramTheme.accentFill, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
            .buttonStyle(.plain)
        }
        .padding(14)
        .background(SvaramTheme.statusWarning.opacity(0.12), in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(SvaramTheme.statusWarning.opacity(0.3), lineWidth: 1)
        )
    }

    // MARK: - Balance Overview Card

    private var balanceOverviewCard: some View {
        VStack(alignment: .leading, spacing: 16) {
            HStack(alignment: .firstTextBaseline, spacing: 8) {
                Text("\(walletStore.totalMinutesRemaining)")
                    .font(SvaramTheme.fontSerif(size: 44))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Text("minutes remaining")
                    .font(SvaramTheme.fontSans(size: 16, weight: .medium))
                    .foregroundStyle(SvaramTheme.textSecondary)

                Spacer()

                Button("Top up Minutes") {
                    appState.openTopUp()
                }
                .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                .foregroundStyle(SvaramTheme.accentOnFill)
                .padding(.horizontal, 16)
                .padding(.vertical, 8)
                .background(SvaramTheme.accentFill, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
                .buttonStyle(.plain)
            }

            Text("₹\(walletStore.totalMinutesRemaining) equivalent value (₹1 = 60s speech)")
                .font(SvaramTheme.fontSans(size: 12))
                .foregroundStyle(SvaramTheme.textMuted)

            Divider()
                .background(SvaramTheme.borderSubtle)

            HStack(spacing: 24) {
                balanceSplitCol(title: "PAID BALANCE", value: "\(walletStore.paidMinutesRemaining) min")

                Rectangle()
                    .fill(SvaramTheme.borderSubtle)
                    .frame(width: 1, height: 28)

                balanceSplitCol(title: "TRIAL BALANCE", value: "\(walletStore.trialMinutesRemaining) min")

                if let expiry = walletStore.trialExpiresAt {
                    Rectangle()
                        .fill(SvaramTheme.borderSubtle)
                        .frame(width: 1, height: 28)

                    balanceSplitCol(title: "TRIAL EXPIRY", value: formattedDate(expiry))
                }

                Spacer()
            }
        }
        .padding(20)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    private func balanceSplitCol(title: String, value: String) -> some View {
        VStack(alignment: .leading, spacing: 3) {
            Text(title)
                .font(SvaramTheme.fontMono(size: 10, weight: .semibold))
                .foregroundStyle(SvaramTheme.textMuted)
            Text(value)
                .font(SvaramTheme.fontSans(size: 15, weight: .semibold))
                .foregroundStyle(SvaramTheme.textPrimary)
        }
    }

    // MARK: - Top-up Packs Section

    private var topUpPacksSection: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("Top-up Packs")
                .font(SvaramTheme.fontSans(size: 15, weight: .semibold))
                .foregroundStyle(SvaramTheme.textPrimary)

            HStack(spacing: 12) {
                packCard(
                    minutes: 110,
                    price: "₹100",
                    bonus: "+10% bonus",
                    badge: "Most Popular",
                    isHighlighted: true
                )

                packCard(
                    minutes: 287,
                    price: "₹250",
                    bonus: "+15% bonus",
                    badge: nil,
                    isHighlighted: false
                )

                packCard(
                    minutes: 600,
                    price: "₹500",
                    bonus: "+20% bonus",
                    badge: "Best Value",
                    isHighlighted: false
                )
            }
        }
    }

    private func packCard(minutes: Int, price: String, bonus: String, badge: String?, isHighlighted: Bool) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack {
                Text(price)
                    .font(SvaramTheme.fontSans(size: 18, weight: .bold))
                    .foregroundStyle(SvaramTheme.textPrimary)
                Spacer()
                if let b = badge {
                    Text(b)
                        .font(SvaramTheme.fontSans(size: 9.5, weight: .bold))
                        .foregroundStyle(SvaramTheme.accentText)
                        .padding(.horizontal, 6)
                        .padding(.vertical, 2.5)
                        .background(SvaramTheme.accentSubtle, in: Capsule())
                }
            }

            VStack(alignment: .leading, spacing: 2) {
                HStack(alignment: .firstTextBaseline, spacing: 4) {
                    Text("\(minutes)")
                        .font(SvaramTheme.fontSerif(size: 26))
                        .foregroundStyle(SvaramTheme.textPrimary)
                    Text("minutes")
                        .font(SvaramTheme.fontSans(size: 12, weight: .medium))
                        .foregroundStyle(SvaramTheme.textSecondary)
                }
                Text("\(bonus) · incl. GST")
                    .font(SvaramTheme.fontSans(size: 11))
                    .foregroundStyle(SvaramTheme.textMuted)
            }

            Button {
                appState.openTopUp()
            } label: {
                Text("Top up \(price)")
                    .font(SvaramTheme.fontSans(size: 11.5, weight: .semibold))
                    .foregroundStyle(isHighlighted ? SvaramTheme.accentOnFill : SvaramTheme.textPrimary)
                    .frame(maxWidth: .infinity)
                    .padding(.vertical, 6)
                    .background(
                        isHighlighted ? SvaramTheme.accentFill : SvaramTheme.surfaceRaisedBg,
                        in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
                    )
                    .overlay(
                        RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
                            .strokeBorder(isHighlighted ? Color.clear : SvaramTheme.borderSubtle, lineWidth: 1)
                    )
            }
            .buttonStyle(.plain)
        }
        .padding(16)
        .frame(maxWidth: .infinity)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(isHighlighted ? SvaramTheme.accentBorder : SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    // MARK: - Usage Summary Section

    private var usageSummarySection: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("Recent Usage")
                .font(SvaramTheme.fontSans(size: 15, weight: .semibold))
                .foregroundStyle(SvaramTheme.textPrimary)

            HStack(spacing: 12) {
                usageStatCard(
                    title: "TODAY",
                    value: walletStore.todayUsage.formattedDuration,
                    subtitle: "\(walletStore.todayUsage.totalWords) words · \(walletStore.todayUsage.sessionCount) dictations"
                )

                usageStatCard(
                    title: "PAST 24 HOURS",
                    value: walletStore.rolling24HourUsage.formattedDuration,
                    subtitle: "\(walletStore.rolling24HourUsage.polishedCount) polished"
                )

                usageStatCard(
                    title: "TOTAL ALL-TIME",
                    value: "\(walletStore.usageHistory.count)",
                    subtitle: "completed voice sessions"
                )
            }
        }
    }

    private func usageStatCard(title: String, value: String, subtitle: String) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            Text(title)
                .font(SvaramTheme.fontMono(size: 10, weight: .semibold))
                .foregroundStyle(SvaramTheme.textMuted)

            Text(value)
                .font(SvaramTheme.fontSans(size: 20, weight: .bold))
                .foregroundStyle(SvaramTheme.textPrimary)

            Text(subtitle)
                .font(SvaramTheme.fontSans(size: 11))
                .foregroundStyle(SvaramTheme.textSecondary)
        }
        .padding(14)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    // MARK: - Account & Billing Footer

    private var accountAndBillingFooter: some View {
        HStack {
            VStack(alignment: .leading, spacing: 3) {
                Text("Need tax invoices or custom packs?")
                    .font(SvaramTheme.fontSans(size: 13, weight: .semibold))
                    .foregroundStyle(SvaramTheme.textPrimary)

                Text("Manage your billing profile, download GST receipts, or check payment history at svaram.in/account.")
                    .font(SvaramTheme.fontSans(size: 11.5))
                    .foregroundStyle(SvaramTheme.textMuted)
            }

            Spacer()

            Button("Open Account & Billing") {
                appState.openAccount()
            }
            .font(SvaramTheme.fontSans(size: 12, weight: .medium))
            .foregroundStyle(SvaramTheme.textPrimary)
            .padding(.horizontal, 12)
            .padding(.vertical, 7)
            .background(SvaramTheme.surfaceRaisedBg, in: RoundedRectangle(cornerRadius: SvaramTheme.controlRadius))
            .overlay(
                RoundedRectangle(cornerRadius: SvaramTheme.controlRadius)
                    .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
            )
            .buttonStyle(.plain)
        }
        .padding(16)
        .background(SvaramTheme.surfaceBg, in: RoundedRectangle(cornerRadius: SvaramTheme.cardRadius))
        .overlay(
            RoundedRectangle(cornerRadius: SvaramTheme.cardRadius)
                .strokeBorder(SvaramTheme.borderSubtle, lineWidth: 1)
        )
    }

    private func formattedDate(_ date: Date) -> String {
        let formatter = DateFormatter()
        formatter.dateStyle = .medium
        formatter.timeStyle = .none
        return formatter.string(from: date)
    }
}
