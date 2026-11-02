import React from 'react';

interface DictationEventItem {
  id: string;
  mode: string;
  route_id: string | null;
  server_duration_seconds: number | null;
  billed_seconds: number | null;
  status: string;
  error_code: string | null;
  cost_micro_usd: number | null;
  server_timings_ms: Record<string, number> | null;
  created_at: string;
}

interface EventListProps {
  events: DictationEventItem[];
}

export function EventList({ events }: EventListProps) {
  return (
    <div className="overflow-x-auto rounded-2xl border border-neutral-800 bg-neutral-900 shadow-xl">
      <div className="p-4 border-b border-neutral-800 flex justify-between items-center">
        <h3 className="text-xs uppercase font-mono font-semibold text-neutral-300 tracking-wider">
          Dictation Events ({events.length})
        </h3>
        <span className="text-[10px] text-neutral-500 font-mono">No text stored by design</span>
      </div>

      <table className="w-full text-left border-collapse text-xs">
        <thead>
          <tr className="border-b border-neutral-800 bg-neutral-950/60 text-[10px] uppercase font-mono font-semibold text-neutral-400">
            <th className="py-2.5 px-4">Date</th>
            <th className="py-2.5 px-4">Mode</th>
            <th className="py-2.5 px-4">Duration</th>
            <th className="py-2.5 px-4">Status</th>
            <th className="py-2.5 px-4 text-right">Latency</th>
            <th className="py-2.5 px-4 text-right">Cost</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-neutral-800 font-mono">
          {events.length === 0 ? (
            <tr>
              <td colSpan={6} className="py-8 text-center text-neutral-500 font-sans text-xs">
                No dictations recorded for this user yet.
              </td>
            </tr>
          ) : (
            events.map((evt) => {
              const durSec = evt.server_duration_seconds ?? 0;
              const totalLatency = evt.server_timings_ms?.total;

              return (
                <tr key={evt.id} className="hover:bg-neutral-800/30 transition-colors">
                  <td className="py-2.5 px-4 text-neutral-400 text-[11px] whitespace-nowrap">
                    {new Date(evt.created_at).toLocaleString('en-GB', {
                      day: 'numeric',
                      month: 'short',
                      hour: '2-digit',
                      minute: '2-digit',
                    })}
                  </td>

                  <td className="py-2.5 px-4 font-sans text-neutral-200">
                    <span className="px-2 py-0.5 rounded-full text-[10px] bg-neutral-800 border border-neutral-700">
                      {evt.mode}
                    </span>
                  </td>

                  <td className="py-2.5 px-4 text-neutral-300 whitespace-nowrap">
                    {durSec}s ({evt.billed_seconds ?? 0}s billed)
                  </td>

                  <td className="py-2.5 px-4 whitespace-nowrap">
                    {evt.status === 'completed' ? (
                      <span className="text-emerald-400 text-[11px]">✓ OK</span>
                    ) : (
                      <span className="text-rose-400 text-[11px]">
                        ✗ {evt.error_code || 'error'}
                      </span>
                    )}
                  </td>

                  <td className="py-2.5 px-4 text-right text-neutral-400 whitespace-nowrap">
                    {totalLatency ? `${totalLatency} ms` : '—'}
                  </td>

                  <td className="py-2.5 px-4 text-right text-neutral-300 whitespace-nowrap">
                    {evt.cost_micro_usd ? `$${(evt.cost_micro_usd / 1000000).toFixed(4)}` : '—'}
                  </td>
                </tr>
              );
            })
          )}
        </tbody>
      </table>
    </div>
  );
}
