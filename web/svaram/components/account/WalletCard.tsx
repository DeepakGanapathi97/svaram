import React from 'react';
import Link from 'next/link';

interface WalletCardProps {
  totalMinutes: number;
  rupeesEquivalent: number;
  trialMinutes: number;
  paidMinutes: number;
  trialExpiresAt: string | null;
  walletStatus: string;
}

export function WalletCard({
  totalMinutes,
  rupeesEquivalent,
  trialMinutes,
  paidMinutes,
  trialExpiresAt,
  walletStatus,
}: WalletCardProps) {
  const isTrialActive = trialMinutes > 0 && trialExpiresAt && new Date(trialExpiresAt) > new Date();
  const trialExpiryFormatted = trialExpiresAt
    ? new Date(trialExpiresAt).toLocaleDateString('en-IN', {
        month: 'short',
        day: 'numeric',
        year: 'numeric',
      })
    : null;

  return (
    <div className="bg-zinc-900 border border-zinc-800 rounded-2xl p-6 sm:p-8 shadow-sm">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <div className="text-xs font-semibold uppercase tracking-wider text-zinc-400">
            Available Balance
          </div>
          <div className="mt-2 flex items-baseline gap-3">
            <span className="text-4xl sm:text-5xl font-extrabold font-mono text-zinc-100">
              {totalMinutes}
            </span>
            <span className="text-xl sm:text-2xl font-medium text-zinc-400">
              minutes
            </span>
          </div>
          <div className="mt-1 text-sm text-zinc-400 font-mono">
            ₹{rupeesEquivalent.toFixed(2)} prepaid value (₹1 = 1 minute)
          </div>
        </div>

        <Link
          href="/account/topup"
          className="px-6 py-2.5 bg-emerald-600 hover:bg-emerald-500 text-white font-semibold rounded-xl text-sm transition-all shadow-md inline-flex items-center gap-2"
        >
          <span>Top Up Minutes</span>
          <svg className="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
            <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M12 4v16m8-8H4" />
          </svg>
        </Link>
      </div>

      <div className="mt-6 pt-6 border-t border-zinc-800/80 grid grid-cols-1 sm:grid-cols-2 gap-4 text-xs">
        {/* Trial Status */}
        <div className="bg-zinc-950/60 border border-zinc-800/80 rounded-xl p-3.5">
          <div className="text-zinc-400 font-medium">Trial Minutes</div>
          <div className="mt-1 flex items-baseline justify-between">
            <span className="text-base font-bold font-mono text-zinc-200">
              {trialMinutes} mins
            </span>
            {isTrialActive ? (
              <span className="px-2 py-0.5 rounded text-[11px] font-medium bg-emerald-950/60 text-emerald-300 border border-emerald-800/60">
                Expires {trialExpiryFormatted}
              </span>
            ) : trialMinutes > 0 ? (
              <span className="px-2 py-0.5 rounded text-[11px] font-medium bg-zinc-800 text-zinc-400">
                Expired
              </span>
            ) : (
              <span className="text-zinc-500">None</span>
            )}
          </div>
        </div>

        {/* Paid Minutes */}
        <div className="bg-zinc-950/60 border border-zinc-800/80 rounded-xl p-3.5">
          <div className="text-zinc-400 font-medium">Purchased Minutes</div>
          <div className="mt-1 flex items-baseline justify-between">
            <span className="text-base font-bold font-mono text-zinc-200">
              {paidMinutes} mins
            </span>
            <span className="text-zinc-400">Never expires</span>
          </div>
        </div>
      </div>
    </div>
  );
}
