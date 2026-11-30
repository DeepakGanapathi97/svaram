import React from 'react';
import Link from 'next/link';
import { requireAdminSession } from '@/lib/server/admin/guard';
import {
  fetchAdminGrowth,
  fetchAdminReferralsSummary,
  fetchAdminFoundingCohort,
} from '@/lib/server/admin/queries';
import { StatTile } from '@/components/admin/charts/StatTile';
import { BarChart } from '@/components/admin/charts/BarChart';

export const dynamic = 'force-dynamic';

function formatDateIst(isoString: string): string {
  try {
    const d = new Date(isoString);
    return d.toLocaleDateString('en-IN', {
      timeZone: 'Asia/Kolkata',
      day: 'numeric',
      month: 'short',
      year: 'numeric',
    });
  } catch {
    return isoString;
  }
}

export default async function AdminGrowthPage() {
  await requireAdminSession();

  // Parallel data fetch
  const [growthWeeks, referralsSummary, foundingCohort] = await Promise.all([
    fetchAdminGrowth().catch(() => []),
    fetchAdminReferralsSummary().catch(() => ({
      total_referrals: 0,
      rewarded_referrals: 0,
      pending_referrals: 0,
      top_referrers: [],
    })),
    fetchAdminFoundingCohort(25).catch(() => []),
  ]);

  // Funnel calculations across all captured weeks
  const totalSignups = growthWeeks.reduce((acc, w) => acc + Number(w.signups), 0);
  const totalApprovals = growthWeeks.reduce((acc, w) => acc + Number(w.approvals), 0);
  const totalFirstDictations = growthWeeks.reduce((acc, w) => acc + Number(w.first_dictations), 0);
  const totalTopups = growthWeeks.reduce((acc, w) => acc + Number(w.topups), 0);
  const totalReferralsAwarded = growthWeeks.reduce((acc, w) => acc + Number(w.referrals_awarded), 0);

  // Conversion rates
  const approvalRate = totalSignups > 0 ? Math.round((totalApprovals / totalSignups) * 100) : 0;
  const activationRate = totalApprovals > 0 ? Math.round((totalFirstDictations / totalApprovals) * 100) : 0;
  const paidConversionRate =
    totalFirstDictations > 0 ? Math.round((totalTopups / totalFirstDictations) * 100) : 0;

  // Chart data for weekly growth (chronological)
  const chartWeeks = [...growthWeeks].reverse();
  const barChartData = chartWeeks.map((w) => ({
    label: w.week_start.slice(5), // MM-DD
    value: Number(w.signups),
    secondaryValue: Number(w.first_dictations),
    tooltip: `Week of ${w.week_start}: ${w.signups} signups, ${w.first_dictations} active dictations`,
  }));

  // Founding cohort metrics
  const foundingApprovedCount = foundingCohort.filter((u) => u.status === 'approved').length;
  const foundingCreditedCount = foundingCohort.filter((u) => u.founding_credit_granted).length;

  return (
    <div className="space-y-8">
      {/* Header */}
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-stone-100">Growth & Cohort Funnel</h1>
        <p className="mt-1 text-sm text-stone-400">
          Tracking acquisition, weekly cohort activation, referral loop economics, and the founding 25 user cohort.
        </p>
      </div>

      {/* Primary KPI Tiles */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-5">
        <StatTile
          label="Total Signups"
          value={totalSignups.toLocaleString()}
          subtext="New account registrations"
        />
        <StatTile
          label="Approvals"
          value={totalApprovals.toLocaleString()}
          subtext={`${approvalRate}% approval rate`}
        />
        <StatTile
          label="First Dictation"
          value={totalFirstDictations.toLocaleString()}
          subtext={`${activationRate}% of approved`}
        />
        <StatTile
          label="Paid Top-ups"
          value={totalTopups.toLocaleString()}
          subtext={`${paidConversionRate}% conversion`}
        />
        <StatTile
          label="Referrals Rewarded"
          value={referralsSummary.rewarded_referrals.toLocaleString()}
          subtext={`${referralsSummary.pending_referrals} pending first top-up`}
          badge="Virality"
        />
      </div>

      {/* Funnel Visual Stepper */}
      <div className="rounded-xl border border-stone-800 bg-stone-900/40 p-6">
        <h2 className="text-base font-semibold text-stone-200">Acquisition to Retention Funnel</h2>
        <p className="text-xs text-stone-400">Conversion stages from registration to paying advocate</p>

        <div className="mt-6 grid grid-cols-1 gap-4 sm:grid-cols-4">
          <div className="rounded-lg border border-stone-800/80 bg-stone-900/60 p-4">
            <div className="text-xs text-stone-400">Step 1: Signup</div>
            <div className="mt-1 text-xl font-bold text-stone-100">{totalSignups}</div>
            <div className="mt-2 text-[11px] text-stone-500">100% Top of Funnel</div>
          </div>

          <div className="rounded-lg border border-stone-800/80 bg-stone-900/60 p-4">
            <div className="text-xs text-stone-400">Step 2: Approved</div>
            <div className="mt-1 text-xl font-bold text-stone-100">{totalApprovals}</div>
            <div className="mt-2 text-[11px] text-emerald-400">{approvalRate}% conversion</div>
          </div>

          <div className="rounded-lg border border-stone-800/80 bg-stone-900/60 p-4">
            <div className="text-xs text-stone-400">Step 3: Dictated Voice</div>
            <div className="mt-1 text-xl font-bold text-stone-100">{totalFirstDictations}</div>
            <div className="mt-2 text-[11px] text-emerald-400">{activationRate}% activation</div>
          </div>

          <div className="rounded-lg border border-stone-800/80 bg-stone-900/60 p-4">
            <div className="text-xs text-stone-400">Step 4: Paid Top-up</div>
            <div className="mt-1 text-xl font-bold text-stone-100">{totalTopups}</div>
            <div className="mt-2 text-[11px] text-emerald-400">{paidConversionRate}% paying</div>
          </div>
        </div>
      </div>

      {/* Weekly Growth Trend */}
      <div className="rounded-xl border border-stone-800 bg-stone-900/40 p-6">
        <div className="flex items-center justify-between">
          <div>
            <h2 className="text-base font-semibold text-stone-200">Weekly Cohort Progression</h2>
            <p className="text-xs text-stone-400">Signups (blue) vs Active Dictations (red/accent)</p>
          </div>
          <div className="flex items-center gap-3 text-xs">
            <span className="flex items-center gap-1.5 text-stone-400">
              <span className="h-2.5 w-2.5 rounded-sm bg-blue-500" /> Signups
            </span>
            <span className="flex items-center gap-1.5 text-stone-400">
              <span className="h-2.5 w-2.5 rounded-sm bg-red-500" /> Dictations
            </span>
          </div>
        </div>

        <div className="mt-6">
          <BarChart
            data={barChartData}
            height={160}
            barColor="#3b82f6"
            secondaryBarColor="#ef4444"
            valueFormatter={(v) => v.toString()}
            accessibleTitle="Weekly signups and active dictations cohort chart"
          />
        </div>

        {/* Weekly Table */}
        <div className="mt-6 overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead>
              <tr className="border-b border-stone-800 text-stone-400">
                <th className="pb-3 font-medium">Week Start (IST)</th>
                <th className="pb-3 font-medium text-right">Signups</th>
                <th className="pb-3 font-medium text-right">Approvals</th>
                <th className="pb-3 font-medium text-right">Active Dictations</th>
                <th className="pb-3 font-medium text-right">Top-ups</th>
                <th className="pb-3 font-medium text-right">Referrals Rewarded</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-stone-800/60 font-mono text-stone-300">
              {growthWeeks.length === 0 ? (
                <tr>
                  <td colSpan={6} className="py-4 text-center text-stone-500 font-sans">
                    No weekly growth data recorded yet.
                  </td>
                </tr>
              ) : (
                growthWeeks.map((w) => (
                  <tr key={w.week_start} className="hover:bg-stone-800/20">
                    <td className="py-3 font-sans font-medium text-stone-200">{w.week_start}</td>
                    <td className="py-3 text-right">{w.signups}</td>
                    <td className="py-3 text-right">{w.approvals}</td>
                    <td className="py-3 text-right text-stone-100 font-bold">{w.first_dictations}</td>
                    <td className="py-3 text-right text-emerald-400">{w.topups}</td>
                    <td className="py-3 text-right text-amber-400">{w.referrals_awarded}</td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Referrals Leaderboard & Top Advocates */}
      <div className="rounded-xl border border-stone-800 bg-stone-900/40 p-6">
        <div className="flex items-center justify-between">
          <div>
            <h2 className="text-base font-semibold text-stone-200">Referral Loop Performance</h2>
            <p className="text-xs text-stone-400">
              100 bonus minutes granted to both parties upon the referred user&apos;s first paid top-up
            </p>
          </div>
          <span className="text-xs font-mono text-stone-400">
            Total: {referralsSummary.total_referrals} ({referralsSummary.rewarded_referrals} rewarded)
          </span>
        </div>

        <div className="mt-4 overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead>
              <tr className="border-b border-stone-800 text-stone-400">
                <th className="pb-3 font-medium">Advocate / Referrer</th>
                <th className="pb-3 font-medium">Referral Code</th>
                <th className="pb-3 font-medium text-right">Invites Signed Up</th>
                <th className="pb-3 font-medium text-right">Rewarded (Paid)</th>
                <th className="pb-3 font-medium text-right">Reward Minutes Earned</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-stone-800/60 font-mono text-stone-300">
              {referralsSummary.top_referrers.length === 0 ? (
                <tr>
                  <td colSpan={5} className="py-4 text-center text-stone-500 font-sans">
                    No referrals recorded yet.
                  </td>
                </tr>
              ) : (
                referralsSummary.top_referrers.map((r) => (
                  <tr key={r.referrer_id} className="hover:bg-stone-800/20">
                    <td className="py-3 font-sans">
                      <Link
                        href={`/admin/users/${r.referrer_id}`}
                        className="font-medium text-stone-200 hover:text-amber-400 transition-colors"
                      >
                        {r.full_name}
                      </Link>
                      <div className="text-[11px] text-stone-500 font-mono">{r.email}</div>
                    </td>
                    <td className="py-3 text-amber-400 font-bold">{r.referral_code}</td>
                    <td className="py-3 text-right">{r.total_referrals}</td>
                    <td className="py-3 text-right text-emerald-400 font-bold">{r.rewarded_referrals}</td>
                    <td className="py-3 text-right text-stone-200">
                      {(r.rewarded_referrals * 100).toLocaleString()} mins
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Founding 25 User Cohort Status */}
      <div className="rounded-xl border border-stone-800 bg-stone-900/40 p-6">
        <div className="flex items-center justify-between">
          <div>
            <h2 className="text-base font-semibold text-stone-200">Founding 25 Cohort Status</h2>
            <p className="text-xs text-stone-400">
              LCH-01 launch checklist requirement: 25 users approved and ₹100 founding credit loaded
            </p>
          </div>
          <div className="flex items-center gap-3 text-xs font-mono">
            <span className="text-emerald-400">Approved: {foundingApprovedCount}/25</span>
            <span className="text-amber-400">Credited: {foundingCreditedCount}/25</span>
          </div>
        </div>

        <div className="mt-4 overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead>
              <tr className="border-b border-stone-800 text-stone-400">
                <th className="pb-3 font-medium">Founding Member</th>
                <th className="pb-3 font-medium">Joined (IST)</th>
                <th className="pb-3 font-medium">Status</th>
                <th className="pb-3 font-medium text-center">₹100 Founding Credit</th>
                <th className="pb-3 font-medium text-right">Dictations</th>
                <th className="pb-3 font-medium text-right">Minutes</th>
                <th className="pb-3 font-medium text-right">Paid Balance</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-stone-800/60 font-mono text-stone-300">
              {foundingCohort.length === 0 ? (
                <tr>
                  <td colSpan={7} className="py-4 text-center text-stone-500 font-sans">
                    No users registered in the founding cohort yet.
                  </td>
                </tr>
              ) : (
                foundingCohort.map((u, idx) => (
                  <tr key={u.user_id} className="hover:bg-stone-800/20">
                    <td className="py-3 font-sans">
                      <div className="flex items-center gap-2">
                        <span className="text-stone-500 font-mono text-[10px]">#{idx + 1}</span>
                        <Link
                          href={`/admin/users/${u.user_id}`}
                          className="font-medium text-stone-200 hover:text-amber-400 transition-colors"
                        >
                          {u.full_name}
                        </Link>
                      </div>
                      <div className="text-[11px] text-stone-500 font-mono pl-5">{u.email}</div>
                    </td>
                    <td className="py-3 font-sans text-stone-400">{formatDateIst(u.created_at)}</td>
                    <td className="py-3">
                      <span
                        className={`inline-block rounded px-1.5 py-0.5 text-[10px] font-semibold uppercase ${
                          u.status === 'approved'
                            ? 'bg-emerald-950/60 text-emerald-300 border border-emerald-800/50'
                            : 'bg-amber-950/60 text-amber-300 border border-amber-800/50'
                        }`}
                      >
                        {u.status}
                      </span>
                    </td>
                    <td className="py-3 text-center">
                      {u.founding_credit_granted ? (
                        <span className="inline-flex items-center gap-1 text-[11px] text-emerald-400 font-medium">
                          <svg className="h-3 w-3" fill="currentColor" viewBox="0 0 20 20">
                            <path
                              fillRule="evenodd"
                              d="M16.707 5.293a1 1 0 010 1.414l-8 8a1 1 0 01-1.414 0l-4-4a1 1 0 011.414-1.414L8 12.586l7.293-7.293a1 1 0 011.414 0z"
                              clipRule="evenodd"
                            />
                          </svg>
                          Loaded
                        </span>
                      ) : (
                        <Link
                          href={`/admin/users/${u.user_id}`}
                          className="text-[11px] text-amber-400 hover:underline font-sans"
                        >
                          + Load ₹100
                        </Link>
                      )}
                    </td>
                    <td className="py-3 text-right">{u.dictation_count}</td>
                    <td className="py-3 text-right text-stone-100 font-medium">{u.total_minutes}m</td>
                    <td className="py-3 text-right">{(u.paid_seconds / 60).toFixed(1)}m</td>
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
