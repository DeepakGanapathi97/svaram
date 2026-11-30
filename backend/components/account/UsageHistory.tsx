import React from 'react';

export interface LedgerItem {
  id: string;
  kind: string;
  bucket: string;
  seconds_delta: number;
  created_at: string;
  metadata?: Record<string, unknown>;
}

interface UsageHistoryProps {
  entries: LedgerItem[];
}

export function UsageHistory({ entries }: UsageHistoryProps) {
  function getKindBadge(kind: string) {
    switch (kind) {
      case 'usage':
        return (
          <span className="px-2 py-0.5 rounded text-[11px] font-medium bg-zinc-800 text-zinc-300">
            Dictation
          </span>
        );
      case 'topup':
        return (
          <span className="px-2 py-0.5 rounded text-[11px] font-medium bg-emerald-950/60 text-emerald-300 border border-emerald-800/60">
            Top-up
          </span>
        );
      case 'referral_grant':
        return (
          <span className="px-2 py-0.5 rounded text-[11px] font-medium bg-indigo-950/60 text-indigo-300 border border-indigo-800/60">
            Referral Reward
          </span>
        );
      case 'trial_grant':
        return (
          <span className="px-2 py-0.5 rounded text-[11px] font-medium bg-sky-950/60 text-sky-300 border border-sky-800/60">
            Trial Grant
          </span>
        );
      case 'founding_credit':
        return (
          <span className="px-2 py-0.5 rounded text-[11px] font-medium bg-amber-950/60 text-amber-300 border border-amber-800/60">
            Founding Credit
          </span>
        );
      case 'refund':
        return (
          <span className="px-2 py-0.5 rounded text-[11px] font-medium bg-rose-950/60 text-rose-300 border border-rose-800/60">
            Refund
          </span>
        );
      default:
        return (
          <span className="px-2 py-0.5 rounded text-[11px] font-medium bg-zinc-800 text-zinc-400">
            {kind}
          </span>
        );
    }
  }

  function getCategoryLabel(entry: LedgerItem): string {
    if (entry.kind !== 'usage') {
      return '--';
    }
    const meta = entry.metadata;
    if (!meta) return 'General';
    const cat =
      (meta.category as string) ||
      ((meta.app_context as Record<string, unknown>)?.category as string) ||
      'General';
    return cat.charAt(0).toUpperCase() + cat.slice(1);
  }

  return (
    <div className="bg-zinc-900 border border-zinc-800 rounded-2xl overflow-hidden shadow-sm">
      <div className="px-6 py-4 border-b border-zinc-800 flex items-center justify-between">
        <div>
          <h2 className="text-base font-semibold text-zinc-100">
            Recent Wallet Activity
          </h2>
          <p className="text-xs text-zinc-400 mt-0.5">
            Privacy-preserving activity log (no audio or text is ever logged)
          </p>
        </div>
      </div>

      <div className="overflow-x-auto">
        <table className="w-full text-left text-sm border-collapse">
          <thead>
            <tr className="bg-zinc-950/60 text-zinc-400 text-xs uppercase tracking-wider border-b border-zinc-800">
              <th className="px-6 py-3">Date & Time</th>
              <th className="px-6 py-3">Activity</th>
              <th className="px-6 py-3">App Category</th>
              <th className="px-6 py-3 text-right">Minutes</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-zinc-800/80 text-zinc-200">
            {entries.length === 0 ? (
              <tr>
                <td colSpan={4} className="px-6 py-8 text-center text-zinc-500 text-xs">
                  No activity recorded yet. Start dictating to see your minutes history!
                </td>
              </tr>
            ) : (
              entries.map((entry) => {
                const deltaMins = Math.round(Math.abs(entry.seconds_delta) / 60);
                const isPositive = entry.seconds_delta > 0;

                return (
                  <tr key={entry.id} className="hover:bg-zinc-800/30 transition-colors">
                    <td className="px-6 py-3 text-xs text-zinc-400 font-mono whitespace-nowrap">
                      {new Date(entry.created_at).toLocaleDateString('en-IN', {
                        month: 'short',
                        day: 'numeric',
                        hour: '2-digit',
                        minute: '2-digit',
                      })}
                    </td>
                    <td className="px-6 py-3">{getKindBadge(entry.kind)}</td>
                    <td className="px-6 py-3 text-xs text-zinc-400">
                      {getCategoryLabel(entry)}
                    </td>
                    <td className="px-6 py-3 text-right font-mono text-xs">
                      <span
                        className={
                          isPositive
                            ? 'text-emerald-400 font-semibold'
                            : 'text-zinc-300'
                        }
                      >
                        {isPositive ? `+${deltaMins}` : `-${deltaMins}`} mins
                      </span>
                    </td>
                  </tr>
                );
              })
            )}
          </tbody>
        </table>
      </div>
    </div>
  );
}
