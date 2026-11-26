import React from 'react';
import Link from 'next/link';
import { requireAdminSession } from '@/lib/server/admin/guard';
import {
  fetchAdminEconomics,
  fetchAdminOverview,
  fetchAdminBudgetStatus,
  fetchAdminRouteCosts,
  fetchAdminTopUsers,
} from '@/lib/server/admin/queries';
import { StatTile } from '@/components/admin/charts/StatTile';
import { Sparkline } from '@/components/admin/charts/Sparkline';
import { BarChart } from '@/components/admin/charts/BarChart';

export const dynamic = 'force-dynamic';

function formatInr(paise: number): string {
  const inr = Math.round(paise / 100);
  return '₹' + inr.toLocaleString('en-IN');
}

function formatInrFromRupees(rupees: number): string {
  return '₹' + Math.round(rupees).toLocaleString('en-IN');
}

function formatUsd(microUsd: number): string {
  return '$' + (microUsd / 1_000_000).toFixed(2);
}

export default async function AdminEconomicsPage() {
  await requireAdminSession();

  // Fetch all economic reports in parallel
  const [dailyData, overview, budgetStatus, routeCosts, topUsers] = await Promise.all([
    fetchAdminEconomics().catch(() => []),
    fetchAdminOverview().catch(() => ({
      pending_approvals: 0,
      dictations_today: 0,
      errors_today: 0,
      error_rate_pct: 0,
      p50_latency_ms: 0,
      p95_latency_ms: 0,
      revenue_month_inr: 0,
      cost_month_usd: 0,
      budget_used_inr: 0,
      kill_switch_enabled: false,
    })),
    fetchAdminBudgetStatus().catch(() => ({
      month_key: 'current',
      trial_referral_cap_paise: 500000,
      trial_referral_committed_paise: 0,
      trial_referral_spent_paise: 0,
      fallback_cap_paise: 250000,
      fallback_committed_paise: 0,
      fallback_spent_paise: 0,
      trial_referral_pct: 0.0,
      fallback_pct: 0.0,
    })),
    fetchAdminRouteCosts().catch(() => []),
    fetchAdminTopUsers(20).catch(() => []),
  ]);

  // Aggregate 30-day stats
  const totalRevPaise = dailyData.reduce((acc, curr) => acc + curr.revenue_paise, 0);
  const totalCostMicroUsd = dailyData.reduce((acc, curr) => acc + curr.provider_cost_micro_usd, 0);
  const totalCostInr = (totalCostMicroUsd * 85.5) / 1_000_000;
  const overallMarginPct =
    totalRevPaise > 0
      ? Math.round(((totalRevPaise / 100 - totalCostInr) / (totalRevPaise / 100)) * 1000) / 10
      : 0;

  // Budget thresholds (Alert at 80%)
  const trialBudgetWarning = budgetStatus.trial_referral_pct >= 80;
  const fallbackBudgetWarning = budgetStatus.fallback_pct >= 80;
  const marginWarning = totalRevPaise > 0 && overallMarginPct < 70;

  // Chart data formatting (chronological order for charts)
  const chartPoints = [...dailyData].reverse();

  const barChartData = chartPoints.map((d) => ({
    label: d.day.slice(5), // MM-DD
    value: Math.round(d.revenue_paise / 100),
    secondaryValue: Math.round((d.provider_cost_micro_usd * 85.5) / 1_000_000),
    tooltip: `${d.day}: Rev ${formatInr(d.revenue_paise)}, Cost ₹${Math.round(
      (d.provider_cost_micro_usd * 85.5) / 1_000_000
    )}`,
  }));

  const marginTrendData = chartPoints.map((d) => ({
    label: d.day.slice(5),
    value: d.gross_margin_pct,
  }));

  return (
    <div className="space-y-8">
      {/* Page Header */}
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-stone-100">Economics & Unit Margins</h1>
        <p className="mt-1 text-sm text-stone-400">
          Tracking revenue reconciliation, provider compute costs, free-minute monthly caps, and per-minute gross margins.
        </p>
      </div>

      {/* Primary KPI Tiles */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <StatTile
          label="Revenue This Month (Net of GST)"
          value={formatInrFromRupees(overview.revenue_month_inr)}
          subtext={`30-day total: ${formatInr(totalRevPaise)}`}
          badge="Ledger Reconciled"
        />

        <StatTile
          label="Provider Cost This Month"
          value={`$${overview.cost_month_usd.toFixed(2)}`}
          subtext={`₹${Math.round(overview.cost_month_usd * 85.5).toLocaleString('en-IN')} @ ₹85.50/USD`}
        />

        <StatTile
          label="Gross Margin per Paid Minute"
          value={`${overallMarginPct}%`}
          subtext="Council Target: > 70%"
          warning={marginWarning}
          warningMessage={marginWarning ? 'Below 70% target floor' : undefined}
        />

        <StatTile
          label="Free-Minute Budget Used"
          value={formatInr(budgetStatus.trial_referral_spent_paise)}
          subtext={`${budgetStatus.trial_referral_pct}% of ₹5,000 monthly cap`}
          warning={trialBudgetWarning}
          warningMessage={trialBudgetWarning ? 'Budget crossed 80% threshold' : undefined}
        />
      </div>

      {/* Free-Minute Budget Caps Status */}
      <div className="rounded-xl border border-stone-800 bg-stone-900/40 p-6">
        <div className="flex items-center justify-between">
          <div>
            <h2 className="text-base font-semibold text-stone-200">Monthly Free-Minute Budget Status</h2>
            <p className="text-xs text-stone-400">
              Capped to prevent unmetered compute burn. IST Month: {budgetStatus.month_key}
            </p>
          </div>
          <span className="text-xs font-mono text-stone-400">Cap Rule: ₹5,000 + ₹2,500</span>
        </div>

        <div className="mt-6 grid grid-cols-1 gap-6 md:grid-cols-2">
          {/* Trial & Referral Cap */}
          <div className="space-y-2 rounded-lg border border-stone-800/80 bg-stone-900/60 p-4">
            <div className="flex justify-between text-xs">
              <span className="font-medium text-stone-300">Trial & Referral Cap</span>
              <span className="font-mono text-stone-400">
                {formatInr(budgetStatus.trial_referral_spent_paise + budgetStatus.trial_referral_committed_paise)} / {formatInr(budgetStatus.trial_referral_cap_paise)}
              </span>
            </div>
            <div className="h-2 w-full overflow-hidden rounded-full bg-stone-800">
              <div
                className={`h-full transition-all duration-300 ${
                  trialBudgetWarning ? 'bg-amber-500' : 'bg-emerald-500'
                }`}
                style={{ width: `${Math.min(100, budgetStatus.trial_referral_pct)}%` }}
              />
            </div>
            <div className="flex justify-between text-[11px] text-stone-500">
              <span>Spent: {formatInr(budgetStatus.trial_referral_spent_paise)}</span>
              <span>Committed: {formatInr(budgetStatus.trial_referral_committed_paise)}</span>
              <span>{budgetStatus.trial_referral_pct}% used</span>
            </div>
          </div>

          {/* 10-Minute Fallback Cap */}
          <div className="space-y-2 rounded-lg border border-stone-800/80 bg-stone-900/60 p-4">
            <div className="flex justify-between text-xs">
              <span className="font-medium text-stone-300">10-Minute Fallback Cap</span>
              <span className="font-mono text-stone-400">
                {formatInr(budgetStatus.fallback_spent_paise + budgetStatus.fallback_committed_paise)} / {formatInr(budgetStatus.fallback_cap_paise)}
              </span>
            </div>
            <div className="h-2 w-full overflow-hidden rounded-full bg-stone-800">
              <div
                className={`h-full transition-all duration-300 ${
                  fallbackBudgetWarning ? 'bg-amber-500' : 'bg-blue-500'
                }`}
                style={{ width: `${Math.min(100, budgetStatus.fallback_pct)}%` }}
              />
            </div>
            <div className="flex justify-between text-[11px] text-stone-500">
              <span>Spent: {formatInr(budgetStatus.fallback_spent_paise)}</span>
              <span>Committed: {formatInr(budgetStatus.fallback_committed_paise)}</span>
              <span>{budgetStatus.fallback_pct}% used</span>
            </div>
          </div>
        </div>
      </div>

      {/* Visual Trends Section */}
      <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
        {/* Daily Revenue & Provider Cost */}
        <div className="rounded-xl border border-stone-800 bg-stone-900/40 p-6">
          <div className="flex items-center justify-between">
            <div>
              <h2 className="text-base font-semibold text-stone-200">Daily Revenue vs Compute Cost</h2>
              <p className="text-xs text-stone-400">Last 30 days (INR equivalent)</p>
            </div>
            <div className="flex items-center gap-3 text-xs">
              <span className="flex items-center gap-1.5 text-stone-400">
                <span className="h-2.5 w-2.5 rounded-sm bg-blue-500" /> Revenue
              </span>
              <span className="flex items-center gap-1.5 text-stone-400">
                <span className="h-2.5 w-2.5 rounded-sm bg-red-500" /> Cost
              </span>
            </div>
          </div>

          <div className="mt-6">
            <BarChart
              data={barChartData}
              height={160}
              barColor="#3b82f6"
              secondaryBarColor="#ef4444"
              valueFormatter={(v) => `₹${v}`}
              accessibleTitle="Daily Revenue and Provider Cost over the past 30 days"
            />
          </div>
        </div>

        {/* Daily Gross Margin % Trend */}
        <div className="rounded-xl border border-stone-800 bg-stone-900/40 p-6">
          <div className="flex items-center justify-between">
            <div>
              <h2 className="text-base font-semibold text-stone-200">Gross Margin % Trend</h2>
              <p className="text-xs text-stone-400">Dotted line marks the 70% margin floor</p>
            </div>
            <span className="text-xs font-mono text-amber-400">Target Floor: 70%</span>
          </div>

          <div className="mt-6">
            <Sparkline
              data={marginTrendData}
              height={160}
              baselineValue={70}
              strokeColor="#10b981"
              fillColor="rgba(16, 185, 129, 0.08)"
              valueFormatter={(v) => `${v}%`}
              accessibleTitle="Daily Gross Margin percentage trend"
              accessibleDesc="Daily gross margin per paid minute compared to the 70% floor"
            />
          </div>
        </div>
      </div>

      {/* Cost per Route Table */}
      <div className="rounded-xl border border-stone-800 bg-stone-900/40 p-6">
        <h2 className="text-base font-semibold text-stone-200">Cost by Model Route</h2>
        <p className="text-xs text-stone-400">Efficiency and compute spend across configured backend routes</p>

        <div className="mt-4 overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead>
              <tr className="border-b border-stone-800 text-stone-400">
                <th className="pb-3 font-medium">Route ID</th>
                <th className="pb-3 font-medium text-right">Requests</th>
                <th className="pb-3 font-medium text-right">Billed Minutes</th>
                <th className="pb-3 font-medium text-right">Cost (USD)</th>
                <th className="pb-3 font-medium text-right">Cost (INR)</th>
                <th className="pb-3 font-medium text-right">Cost / Min</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-stone-800/60 font-mono text-stone-300">
              {routeCosts.length === 0 ? (
                <tr>
                  <td colSpan={6} className="py-4 text-center text-stone-500 font-sans">
                    No route usage recorded in the current period.
                  </td>
                </tr>
              ) : (
                routeCosts.map((rc) => {
                  const minutes = rc.billed_seconds / 60;
                  const costPerMinInr = minutes > 0 ? (rc.cost_inr / minutes).toFixed(2) : '0.00';
                  return (
                    <tr key={rc.route_id} className="hover:bg-stone-800/20">
                      <td className="py-3 font-sans font-medium text-stone-200">{rc.route_id}</td>
                      <td className="py-3 text-right">{rc.event_count.toLocaleString()}</td>
                      <td className="py-3 text-right">{minutes.toFixed(1)}</td>
                      <td className="py-3 text-right">{formatUsd(rc.cost_micro_usd)}</td>
                      <td className="py-3 text-right">₹{rc.cost_inr.toFixed(2)}</td>
                      <td className="py-3 text-right text-emerald-400">₹{costPerMinInr}</td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Top 20 Heaviest Users */}
      <div className="rounded-xl border border-stone-800 bg-stone-900/40 p-6">
        <h2 className="text-base font-semibold text-stone-200">Top 20 Heaviest Users</h2>
        <p className="text-xs text-stone-400">Ordered by total seconds dictated</p>

        <div className="mt-4 overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead>
              <tr className="border-b border-stone-800 text-stone-400">
                <th className="pb-3 font-medium">User</th>
                <th className="pb-3 font-medium text-right">Dictations</th>
                <th className="pb-3 font-medium text-right">Total Minutes</th>
                <th className="pb-3 font-medium text-right">Paid Balance</th>
                <th className="pb-3 font-medium text-right">Trial Balance</th>
                <th className="pb-3 font-medium text-right">Provider Cost</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-stone-800/60 font-mono text-stone-300">
              {topUsers.length === 0 ? (
                <tr>
                  <td colSpan={6} className="py-4 text-center text-stone-500 font-sans">
                    No user activity recorded yet.
                  </td>
                </tr>
              ) : (
                topUsers.map((u) => (
                  <tr key={u.user_id} className="hover:bg-stone-800/20">
                    <td className="py-3 font-sans">
                      <Link
                        href={`/admin/users/${u.user_id}`}
                        className="font-medium text-stone-200 hover:text-amber-400 transition-colors"
                      >
                        {u.full_name}
                      </Link>
                      <div className="text-[11px] text-stone-500 font-mono">{u.email}</div>
                    </td>
                    <td className="py-3 text-right">{u.dictation_count.toLocaleString()}</td>
                    <td className="py-3 text-right font-medium text-stone-100">{u.total_minutes}</td>
                    <td className="py-3 text-right">{(u.paid_seconds / 60).toFixed(1)}m</td>
                    <td className="py-3 text-right">{(u.trial_seconds / 60).toFixed(1)}m</td>
                    <td className="py-3 text-right text-stone-400">{formatUsd(u.cost_micro_usd)}</td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
