import React from 'react';
import {
  fetchAdminReliability,
  fetchAdminSlowDictations,
  fetchAdminErrorsBreakdown,
} from '../../../../lib/server/admin/queries';
import { LatencyTable } from '../../../../components/admin/LatencyTable';

export const dynamic = 'force-dynamic';

export default async function AdminReliabilityPage() {
  const [reliabilityGroups, slowDictations, errorBreakdown] = await Promise.all([
    fetchAdminReliability(),
    fetchAdminSlowDictations(25),
    fetchAdminErrorsBreakdown(7),
  ]);

  // Aggregate high-level KPIs
  const totalEvents = reliabilityGroups.reduce((acc, g) => acc + Number(g.total_events), 0);
  const totalErrors = reliabilityGroups.reduce((acc, g) => acc + Number(g.error_count), 0);
  const aggregateErrorRate = totalEvents > 0 ? (totalErrors / totalEvents) * 100 : 0;

  // Compute weighted average / max p50 & p95
  const maxP50 = reliabilityGroups.reduce(
    (max, g) => Math.max(max, Number(g.client_p50_ms || g.p50_latency_ms || 0)),
    0
  );
  const maxP95 = reliabilityGroups.reduce(
    (max, g) => Math.max(max, Number(g.client_p95_ms || g.p95_latency_ms || 0)),
    0
  );

  const isNfrExceeded = maxP50 > 1500 || maxP95 > 3000;

  return (
    <div className="space-y-8">
      {/* Top Banner / Breadcrumb */}
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-zinc-100">
          Reliability & Latency Monitoring
        </h1>
        <p className="text-sm text-zinc-400 mt-1">
          Tracking NFR-01 latency budgets, client stage timings, and error rates across all platforms
        </p>
      </div>

      {/* KPI Cards Grid */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        {/* NFR-01 Target Compliance */}
        <div className="bg-zinc-900 border border-zinc-800 rounded-xl p-5 shadow-sm">
          <div className="text-xs font-medium text-zinc-400 uppercase tracking-wider">
            NFR-01 Compliance
          </div>
          <div className="mt-2 flex items-baseline gap-2">
            <span
              className={`text-2xl font-bold font-mono ${
                isNfrExceeded ? 'text-rose-400' : 'text-emerald-400'
              }`}
            >
              {isNfrExceeded ? 'NON-COMPLIANT' : 'COMPLIANT'}
            </span>
          </div>
          <div className="mt-1 text-xs text-zinc-500">
            Target: p50 ≤ 1.5s, p95 ≤ 3.0s
          </div>
        </div>

        {/* 7-Day Error Rate */}
        <div className="bg-zinc-900 border border-zinc-800 rounded-xl p-5 shadow-sm">
          <div className="text-xs font-medium text-zinc-400 uppercase tracking-wider">
            7-Day Error Rate
          </div>
          <div className="mt-2 flex items-baseline gap-2">
            <span
              className={`text-2xl font-bold font-mono ${
                aggregateErrorRate > 2.0 ? 'text-rose-400' : 'text-zinc-100'
              }`}
            >
              {aggregateErrorRate.toFixed(2)}%
            </span>
            <span className="text-xs text-zinc-500 font-mono">
              ({totalErrors} / {totalEvents.toLocaleString()})
            </span>
          </div>
          <div className="mt-1 text-xs text-zinc-500">
            Target: &lt; 1.0% failure rate
          </div>
        </div>

        {/* Maximum p50 Latency */}
        <div className="bg-zinc-900 border border-zinc-800 rounded-xl p-5 shadow-sm">
          <div className="text-xs font-medium text-zinc-400 uppercase tracking-wider">
            Max P50 Latency
          </div>
          <div className="mt-2 flex items-baseline gap-2">
            <span
              className={`text-2xl font-bold font-mono ${
                maxP50 > 1500 ? 'text-rose-400' : maxP50 > 1200 ? 'text-amber-400' : 'text-zinc-100'
              }`}
            >
              {maxP50 > 0 ? `${Math.round(maxP50)} ms` : '--'}
            </span>
          </div>
          <div className="mt-1 text-xs text-zinc-500">
            Target floor: ≤ 1,500 ms
          </div>
        </div>

        {/* Maximum p95 Latency */}
        <div className="bg-zinc-900 border border-zinc-800 rounded-xl p-5 shadow-sm">
          <div className="text-xs font-medium text-zinc-400 uppercase tracking-wider">
            Max P95 Latency
          </div>
          <div className="mt-2 flex items-baseline gap-2">
            <span
              className={`text-2xl font-bold font-mono ${
                maxP95 > 3000 ? 'text-rose-400' : maxP95 > 2400 ? 'text-amber-400' : 'text-zinc-100'
              }`}
            >
              {maxP95 > 0 ? `${Math.round(maxP95)} ms` : '--'}
            </span>
          </div>
          <div className="mt-1 text-xs text-zinc-500">
            Target ceiling: ≤ 3,000 ms
          </div>
        </div>
      </div>

      {/* Main Latency Matrix, Error Breakdown, and Slow Dictation Inspection */}
      <LatencyTable
        groups={reliabilityGroups}
        slowEvents={slowDictations}
        errors={errorBreakdown}
      />
    </div>
  );
}
