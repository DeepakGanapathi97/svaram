'use client';

import React, { useState } from 'react';

interface ReferralCardProps {
  referralCode: string | null;
  referralsRewardedCount: number;
  referralBonusMinutes: number;
  baseUrl: string;
}

export function ReferralCard({
  referralCode,
  referralsRewardedCount,
  referralBonusMinutes,
  baseUrl,
}: ReferralCardProps) {
  const [copied, setCopied] = useState(false);

  const referralLink = referralCode
    ? `${baseUrl}/?ref=${referralCode}`
    : `${baseUrl}/`;

  const handleCopy = () => {
    if (!referralLink) return;
    navigator.clipboard.writeText(referralLink);
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  };

  return (
    <div className="bg-zinc-900 border border-zinc-800 rounded-2xl p-6 sm:p-8 shadow-sm">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <div className="text-xs font-semibold uppercase tracking-wider text-zinc-400">
            Referral Program
          </div>
          <h2 className="text-lg font-bold text-zinc-100 mt-1">
            Give ₹20, Get ₹20 in Minutes
          </h2>
          <p className="text-xs text-zinc-400 mt-1 max-w-lg">
            Share Svaram with friends or colleagues. When they make their first top-up, you both receive 20 bonus minutes.
          </p>
        </div>

        <div className="text-right">
          <div className="text-2xl font-bold font-mono text-zinc-100">
            {referralsRewardedCount}
          </div>
          <div className="text-xs text-zinc-400">
            friends rewarded ({referralBonusMinutes} mins earned)
          </div>
        </div>
      </div>

      <div className="mt-6 flex flex-col sm:flex-row gap-2">
        <div className="flex-1 bg-zinc-950 border border-zinc-800 rounded-xl px-4 py-2.5 text-xs font-mono text-zinc-300 truncate select-all flex items-center">
          {referralLink}
        </div>
        <button
          type="button"
          onClick={handleCopy}
          className="px-5 py-2.5 bg-zinc-800 hover:bg-zinc-700 text-zinc-200 font-medium rounded-xl text-xs transition-colors flex items-center justify-center gap-2"
        >
          {copied ? (
            <>
              <svg className="w-3.5 h-3.5 text-emerald-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2.5} d="M5 13l4 4L19 7" />
              </svg>
              <span>Copied Link</span>
            </>
          ) : (
            <>
              <svg className="w-3.5 h-3.5 text-zinc-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M8 16H6a2 2 0 01-2-2V6a2 2 0 012-2h8a2 2 0 012 2v2m-6 12h8a2 2 0 002-2v-8a2 2 0 00-2-2h-8a2 2 0 00-2 2v8a2 2 0 002 2z" />
              </svg>
              <span>Copy Link</span>
            </>
          )}
        </button>
      </div>
    </div>
  );
}
