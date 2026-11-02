import React from 'react';

interface LedgerEntryItem {
  id: number;
  kind: string;
  bucket: string;
  seconds_delta: number;
  amount_paise: number | null;
  trial_balance_after: number;
  paid_balance_after: number;
  reason: string | null;
  created_at: string;
}

interface LedgerListProps {
  entries: LedgerEntryItem[];
}

export function LedgerList({ entries }: LedgerListProps) {
  return (
    <div className="overflow-x-auto rounded-2xl border border-neutral-800 bg-neutral-900 shadow-xl">
      <div className="p-4 border-b border-neutral-800 flex justify-between items-center">
        <h3 className="text-xs uppercase font-mono font-semibold text-neutral-300 tracking-wider">
          Ledger History ({entries.length})
        </h3>
        <span className="text-[10px] text-neutral-500 font-mono">Append-only audit trail</span>
      </div>

      <table className="w-full text-left border-collapse text-xs">
        <thead>
          <tr className="border-b border-neutral-800 bg-neutral-950/60 text-[10px] uppercase font-mono font-semibold text-neutral-400">
            <th className="py-2.5 px-4">Date</th>
            <th className="py-2.5 px-4">Kind</th>
            <th className="py-2.5 px-4">Bucket</th>
            <th className="py-2.5 px-4 text-right">Change</th>
            <th className="py-2.5 px-4 text-right">Amount</th>
            <th className="py-2.5 px-4">Reason</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-neutral-800 font-mono">
          {entries.length === 0 ? (
            <tr>
              <td colSpan={6} className="py-8 text-center text-neutral-500 font-sans text-xs">
                No ledger transactions recorded yet.
              </td>
            </tr>
          ) : (
            entries.map((entry) => {
              const minsDelta = (entry.seconds_delta / 60).toFixed(1);
              const isPositive = entry.seconds_delta > 0;

              return (
                <tr key={entry.id} className="hover:bg-neutral-800/30 transition-colors">
                  <td className="py-2.5 px-4 text-neutral-400 text-[11px] whitespace-nowrap">
                    {new Date(entry.created_at).toLocaleString('en-GB', {
                      day: 'numeric',
                      month: 'short',
                      hour: '2-digit',
                      minute: '2-digit',
                    })}
                  </td>

                  <td className="py-2.5 px-4 font-sans text-neutral-200">
                    <span className="px-2 py-0.5 rounded-full text-[10px] bg-neutral-800 border border-neutral-700">
                      {entry.kind}
                    </span>
                  </td>

                  <td className="py-2.5 px-4 text-neutral-300">
                    {entry.bucket}
                  </td>

                  <td
                    className={`py-2.5 px-4 text-right font-medium whitespace-nowrap ${
                      isPositive ? 'text-emerald-400' : 'text-neutral-400'
                    }`}
                  >
                    {isPositive ? `+${minsDelta}` : minsDelta} min
                  </td>

                  <td className="py-2.5 px-4 text-right text-neutral-300 whitespace-nowrap">
                    {entry.amount_paise ? `₹${(entry.amount_paise / 100).toFixed(2)}` : '—'}
                  </td>

                  <td className="py-2.5 px-4 text-neutral-400 font-sans truncate max-w-xs" title={entry.reason || ''}>
                    {entry.reason || '—'}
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
