import React from 'react';
import Link from 'next/link';
import {
  AdminReliabilityGroup,
  AdminSlowDictation,
  AdminErrorBreakdownItem,
} from '../../lib/server/admin/queries';

interface LatencyTableProps {
  groups: AdminReliabilityGroup[];
  slowEvents: AdminSlowDictation[];
  errors: AdminErrorBreakdownItem[];
}

export function LatencyTable({ groups, slowEvents, errors }: LatencyTableProps) {
  const NFR_P50_TARGET_MS = 1500;
  const NFR_P95_TARGET_MS = 3000;

  function getLatencyBadge(valueMs: number, targetMs: number) {
    if (!valueMs || valueMs <= 0) {
      return (
        <span className="text-zinc-500 font-mono text-xs">--</span>
      );
    }

    const isExceeded = valueMs > targetMs;
    const isNearBudget = valueMs > targetMs * 0.8 && !isExceeded;

    const colorClass = isExceeded
      ? 'bg-rose-950/60 text-rose-300 border-rose-800/80 font-bold'
      : isNearBudget
      ? 'bg-amber-950/50 text-amber-300 border-amber-800/60'
      : 'bg-emerald-950/50 text-emerald-300 border-emerald-800/60';

    return (
      <span
        className={`inline-flex items-center px-2 py-0.5 rounded text-xs font-mono border ${colorClass}`}
        title={`Target: ≤ ${targetMs} ms`}
      >
        {Math.round(valueMs)} ms
      </span>
    );
  }

  return (
    <div className="space-y-8">
      {/* 1. Main NFR-01 Latency Matrix Table */}
      <div className="bg-zinc-900 border border-zinc-800 rounded-xl overflow-hidden shadow-sm">
        <div className="px-6 py-4 border-b border-zinc-800 flex flex-wrap items-center justify-between gap-4">
          <div>
            <h2 className="text-base font-semibold text-zinc-100">
              NFR-01 Target Tracking: Latency by Platform & Route
            </h2>
            <p className="text-xs text-zinc-400 mt-0.5">
              Target: Stop key to text inserted p50 ≤ 1.5 s, p95 ≤ 3.0 s (all stacks)
            </p>
          </div>
          <div className="flex items-center gap-3 text-xs text-zinc-400">
            <span className="flex items-center gap-1.5">
              <span className="w-2.5 h-2.5 rounded-full bg-emerald-400 inline-block" /> Within Target
            </span>
            <span className="flex items-center gap-1.5">
              <span className="w-2.5 h-2.5 rounded-full bg-amber-400 inline-block" /> Near Budget (&gt;80%)
            </span>
            <span className="flex items-center gap-1.5">
              <span className="w-2.5 h-2.5 rounded-full bg-rose-400 inline-block" /> Exceeds Target (Red)
            </span>
          </div>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm border-collapse">
            <thead>
              <tr className="bg-zinc-950/60 text-zinc-400 text-xs uppercase tracking-wider border-b border-zinc-800">
                <th className="px-4 py-3">Platform</th>
                <th className="px-4 py-3">Route</th>
                <th className="px-4 py-3">Client Ver</th>
                <th className="px-4 py-3 text-right">Events</th>
                <th className="px-4 py-3 text-right">Errors</th>
                <th className="px-4 py-3 text-center">Server p50</th>
                <th className="px-4 py-3 text-center">Server p95</th>
                <th className="px-4 py-3 text-center">Client Inserted p50</th>
                <th className="px-4 py-3 text-center">Client Inserted p95</th>
                <th className="px-4 py-3 text-center">NFR-01 Status</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-zinc-800/80 text-zinc-200">
              {groups.length === 0 ? (
                <tr>
                  <td colSpan={10} className="px-4 py-8 text-center text-zinc-500">
                    No dictation telemetry recorded in this time window.
                  </td>
                </tr>
              ) : (
                groups.map((g, idx) => {
                  const errorRate = g.total_events > 0 ? (g.error_count / g.total_events) * 100 : 0;
                  const effectiveP50 = g.client_p50_ms && g.client_p50_ms > 0 ? g.client_p50_ms : g.p50_latency_ms;
                  const effectiveP95 = g.client_p95_ms && g.client_p95_ms > 0 ? g.client_p95_ms : g.p95_latency_ms;
                  const isRed = effectiveP50 > NFR_P50_TARGET_MS || effectiveP95 > NFR_P95_TARGET_MS;

                  return (
                    <tr
                      key={`${g.platform}-${g.route_id}-${g.client_version}-${idx}`}
                      className="hover:bg-zinc-800/40 transition-colors"
                    >
                      <td className="px-4 py-3 font-medium text-zinc-100 flex items-center gap-2">
                        <span>{g.platform}</span>
                      </td>
                      <td className="px-4 py-3 text-zinc-300 font-mono text-xs">
                        {g.route_id}
                      </td>
                      <td className="px-4 py-3 text-zinc-400 font-mono text-xs">
                        {g.client_version}
                      </td>
                      <td className="px-4 py-3 text-right font-mono text-zinc-200">
                        {g.total_events.toLocaleString()}
                      </td>
                      <td className="px-4 py-3 text-right font-mono">
                        <span className={errorRate > 2 ? 'text-rose-400 font-semibold' : 'text-zinc-400'}>
                          {g.error_count} ({errorRate.toFixed(1)}%)
                        </span>
                      </td>
                      <td className="px-4 py-3 text-center">
                        {getLatencyBadge(g.p50_latency_ms, NFR_P50_TARGET_MS)}
                      </td>
                      <td className="px-4 py-3 text-center">
                        {getLatencyBadge(g.p95_latency_ms, NFR_P95_TARGET_MS)}
                      </td>
                      <td className="px-4 py-3 text-center">
                        {getLatencyBadge(g.client_p50_ms || 0, NFR_P50_TARGET_MS)}
                      </td>
                      <td className="px-4 py-3 text-center">
                        {getLatencyBadge(g.client_p95_ms || 0, NFR_P95_TARGET_MS)}
                      </td>
                      <td className="px-4 py-3 text-center">
                        {isRed ? (
                          <span className="inline-flex items-center px-2 py-0.5 rounded text-xs font-semibold bg-rose-950/80 text-rose-300 border border-rose-800">
                            Exceeds Target
                          </span>
                        ) : (
                          <span className="inline-flex items-center px-2 py-0.5 rounded text-xs font-semibold bg-emerald-950/70 text-emerald-300 border border-emerald-800">
                            Compliant
                          </span>
                        )}
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* 2. Error Code Frequency Breakdown */}
      <div className="bg-zinc-900 border border-zinc-800 rounded-xl overflow-hidden shadow-sm">
        <div className="px-6 py-4 border-b border-zinc-800">
          <h2 className="text-base font-semibold text-zinc-100">
            Error Distribution & Exceptions (Past 7 Days)
          </h2>
          <p className="text-xs text-zinc-400 mt-0.5">
            Breakdown of error codes and reversal reasons across platforms
          </p>
        </div>

        <div className="p-6">
          {errors.length === 0 ? (
            <p className="text-sm text-zinc-500 text-center py-4">No error events recorded.</p>
          ) : (
            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
              {errors.map((err, i) => (
                <div
                  key={`${err.error_code}-${err.platform}-${i}`}
                  className="bg-zinc-950/70 border border-zinc-800/80 rounded-lg p-4"
                >
                  <div className="flex items-center justify-between">
                    <span className="text-xs font-semibold font-mono text-rose-400">
                      {err.error_code}
                    </span>
                    <span className="text-xs text-zinc-500">{err.platform}</span>
                  </div>
                  <div className="mt-2 text-2xl font-bold font-mono text-zinc-100">
                    {err.occurrences}
                  </div>
                  <div className="mt-1 text-xs text-zinc-500">
                    occurrences reported
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>
      </div>

      {/* 3. Recent Slow / Failed Requests with Vercel Logs Link */}
      <div className="bg-zinc-900 border border-zinc-800 rounded-xl overflow-hidden shadow-sm">
        <div className="px-6 py-4 border-b border-zinc-800 flex items-center justify-between">
          <div>
            <h2 className="text-base font-semibold text-zinc-100">
              Slow Requests & Diagnostic Inspect (&gt;1.5 s or Failed)
            </h2>
            <p className="text-xs text-zinc-400 mt-0.5">
              Click any Request ID to open the matching Vercel runtime logs for root-cause inspection
            </p>
          </div>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm border-collapse">
            <thead>
              <tr className="bg-zinc-950/60 text-zinc-400 text-xs uppercase tracking-wider border-b border-zinc-800">
                <th className="px-4 py-3">Time</th>
                <th className="px-4 py-3">Request ID (Vercel Log Link)</th>
                <th className="px-4 py-3">Platform</th>
                <th className="px-4 py-3">Route</th>
                <th className="px-4 py-3 text-center">Server (ms)</th>
                <th className="px-4 py-3 text-center">Client Inserted</th>
                <th className="px-4 py-3 text-center">Status</th>
                <th className="px-4 py-3">Network</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-zinc-800/80 text-zinc-200">
              {slowEvents.length === 0 ? (
                <tr>
                  <td colSpan={8} className="px-4 py-8 text-center text-zinc-500">
                    No slow or failed requests recorded.
                  </td>
                </tr>
              ) : (
                slowEvents.map((event) => {
                  const vercelLogUrl = `https://vercel.com/svaram/svaram-web/logs?q=${encodeURIComponent(
                    event.id
                  )}`;

                  return (
                    <tr key={event.id} className="hover:bg-zinc-800/40 transition-colors">
                      <td className="px-4 py-3 text-xs text-zinc-400 whitespace-nowrap">
                        {new Date(event.created_at).toLocaleTimeString('en-IN', {
                          hour: '2-digit',
                          minute: '2-digit',
                          second: '2-digit',
                        })}
                      </td>
                      <td className="px-4 py-3 font-mono text-xs">
                        <a
                          href={vercelLogUrl}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="text-sky-400 hover:text-sky-300 underline inline-flex items-center gap-1"
                          title="Open Vercel runtime logs for this request ID"
                        >
                          <span>{event.id.slice(0, 8)}…{event.id.slice(-4)}</span>
                          <svg
                            className="w-3 h-3 opacity-70"
                            fill="none"
                            stroke="currentColor"
                            viewBox="0 0 24 24"
                          >
                            <path
                              strokeLinecap="round"
                              strokeLinejoin="round"
                              strokeWidth={2}
                              d="M10 6H6a2 2 0 00-2 2v10a2 2 0 002 2h10a2 2 0 002-2v-4M14 4h6m0 0v6m0-6L10 14"
                            />
                          </svg>
                        </a>
                      </td>
                      <td className="px-4 py-3 text-xs text-zinc-300">
                        {event.platform} <span className="text-zinc-500">{event.client_version}</span>
                      </td>
                      <td className="px-4 py-3 font-mono text-xs text-zinc-400">
                        {event.route_id}
                      </td>
                      <td className="px-4 py-3 text-center">
                        {getLatencyBadge(event.server_total_ms, NFR_P50_TARGET_MS)}
                      </td>
                      <td className="px-4 py-3 text-center">
                        {getLatencyBadge(event.client_inserted_ms, NFR_P50_TARGET_MS)}
                      </td>
                      <td className="px-4 py-3 text-center">
                        <span
                          className={`inline-flex px-2 py-0.5 rounded text-xs font-mono font-medium ${
                            event.status === 'ok'
                              ? 'bg-emerald-950/60 text-emerald-300 border border-emerald-800/60'
                              : 'bg-rose-950/60 text-rose-300 border border-rose-800/60'
                          }`}
                        >
                          {event.error_code || event.status}
                        </span>
                      </td>
                      <td className="px-4 py-3 text-xs text-zinc-400">
                        {event.network_type || 'unknown'}
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
