'use client';

import React, { useState } from 'react';
import { useRouter, useSearchParams } from 'next/navigation';
import Link from 'next/link';

const PRESET_AMOUNTS = [
  { rupees: 10, minutes: 10 },
  { rupees: 50, minutes: 50 },
  { rupees: 100, minutes: 100, popular: true },
  { rupees: 200, minutes: 200 },
  { rupees: 500, minutes: 500 },
];

declare global {
  interface Window {
    Razorpay?: new (options: Record<string, unknown>) => { open: () => void };
  }
}

function TopupContent() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const initialRupees = Number(searchParams?.get('amount')) || 100;

  const [selectedRupees, setSelectedRupees] = useState<number>(initialRupees);
  const [customRupees, setCustomRupees] = useState<string>('');
  const [isCustom, setIsCustom] = useState<boolean>(false);
  const [loading, setLoading] = useState(false);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  const effectiveRupees = isCustom ? Number(customRupees) || 0 : selectedRupees;
  const minutesCredited = effectiveRupees; // ₹1 buys 1 minute (60 seconds)

  const handleSelectPreset = (rupees: number) => {
    setIsCustom(false);
    setSelectedRupees(rupees);
    setErrorMsg(null);
  };

  const handleCustomChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    setIsCustom(true);
    setCustomRupees(e.target.value);
    setErrorMsg(null);
  };

  const handleProceed = async () => {
    if (effectiveRupees < 10) {
      setErrorMsg('Minimum top-up is ₹10 (10 minutes).');
      return;
    }
    if (effectiveRupees > 10000) {
      setErrorMsg('Maximum top-up per transaction is ₹10,000.');
      return;
    }

    setLoading(true);
    setErrorMsg(null);

    try {
      const amountPaise = effectiveRupees * 100;
      const res = await fetch('/api/v1/topups', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ amount_paise: amountPaise }),
      });

      if (!res.ok) {
        const errorData = await res.json().catch(() => ({}));
        throw new Error(errorData.error || 'Failed to initiate payment.');
      }

      const data = await res.json();
      const { topup_id, order_id, razorpay_key_id } = data;

      // If Razorpay SDK is loaded, open checkout modal
      if (typeof window !== 'undefined' && window.Razorpay) {
        const rzp = new window.Razorpay({
          key: razorpay_key_id,
          amount: amountPaise,
          currency: 'INR',
          name: 'Svaram',
          description: `${minutesCredited} Voice-to-Text Minutes`,
          order_id: order_id,
          handler: function () {
            router.push(`/pay/return?topup_id=${topup_id}`);
          },
          theme: { color: '#09090b' },
        });
        rzp.open();
      } else {
        // Fallback / local test flow: redirect to return page
        router.push(`/pay/return?topup_id=${topup_id}`);
      }
    } catch (err: unknown) {
      setErrorMsg((err as Error).message || 'Payment initiation failed.');
      setLoading(false);
    }
  };

  return (
    <div className="min-h-screen bg-zinc-950 text-zinc-100 flex flex-col justify-center items-center px-4 py-12">
      <div className="w-full max-w-md bg-zinc-900 border border-zinc-800 rounded-2xl p-6 sm:p-8 shadow-xl">
        {/* Header */}
        <div className="text-center mb-8">
          <Link href="/" className="inline-block text-lg font-bold tracking-tight text-white mb-2">
            Svaram
          </Link>
          <h1 className="text-2xl font-bold tracking-tight text-zinc-100">
            Top Up Your Wallet
          </h1>
          <p className="text-xs text-zinc-400 mt-1">
            Prepaid balance for voice dictations · ₹1 buys 1 minute · Never expires
          </p>
        </div>

        {/* Preset Selector */}
        <div className="space-y-3 mb-6">
          <div className="text-xs font-semibold uppercase tracking-wider text-zinc-400">
            Select Amount
          </div>
          <div className="grid grid-cols-3 gap-2.5">
            {PRESET_AMOUNTS.map((preset) => {
              const active = !isCustom && selectedRupees === preset.rupees;
              return (
                <button
                  key={preset.rupees}
                  type="button"
                  onClick={() => handleSelectPreset(preset.rupees)}
                  className={`p-3 rounded-xl border text-center transition-all ${
                    active
                      ? 'bg-zinc-800 border-zinc-500 shadow-sm'
                      : 'bg-zinc-950/70 border-zinc-800 hover:border-zinc-700'
                  }`}
                >
                  <div className="text-sm font-bold text-zinc-100">
                    ₹{preset.rupees}
                  </div>
                  <div className="text-xs text-zinc-400 mt-0.5">
                    {preset.minutes} mins
                  </div>
                </button>
              );
            })}

            {/* Custom Amount Option */}
            <button
              type="button"
              onClick={() => setIsCustom(true)}
              className={`p-3 rounded-xl border text-center transition-all ${
                isCustom
                  ? 'bg-zinc-800 border-zinc-500 shadow-sm'
                  : 'bg-zinc-950/70 border-zinc-800 hover:border-zinc-700'
              }`}
            >
              <div className="text-sm font-bold text-zinc-100">Custom</div>
              <div className="text-xs text-zinc-400 mt-0.5">₹10 – ₹10k</div>
            </button>
          </div>
        </div>

        {/* Custom Input Field */}
        {isCustom && (
          <div className="mb-6">
            <label className="block text-xs font-medium text-zinc-400 mb-1.5">
              Enter Custom Amount (INR)
            </label>
            <div className="relative">
              <span className="absolute left-3.5 top-2.5 text-zinc-400 text-sm font-medium">
                ₹
              </span>
              <input
                type="number"
                min="10"
                max="10000"
                step="10"
                autoFocus
                value={customRupees}
                onChange={handleCustomChange}
                className="w-full bg-zinc-950 border border-zinc-700 rounded-xl pl-8 pr-4 py-2 text-sm text-zinc-100 focus:outline-none focus:border-zinc-500 font-mono"
                placeholder="e.g. 250"
              />
            </div>
          </div>
        )}

        {/* Summary Card */}
        <div className="bg-zinc-950/80 border border-zinc-800/80 rounded-xl p-4 mb-6">
          <div className="flex justify-between items-center text-xs text-zinc-400 mb-2">
            <span>Rate</span>
            <span>₹1 = 1 minute (60 seconds)</span>
          </div>
          <div className="flex justify-between items-center text-xs text-zinc-400 mb-2">
            <span>Includes GST</span>
            <span>18% inclusive</span>
          </div>
          <div className="border-t border-zinc-800/80 pt-2 flex justify-between items-center">
            <span className="text-sm font-medium text-zinc-200">Minutes Credited</span>
            <span className="text-lg font-bold font-mono text-emerald-400">
              {effectiveRupees > 0 ? `${minutesCredited} mins` : '--'}
            </span>
          </div>
        </div>

        {errorMsg && (
          <div className="mb-6 p-3 rounded-lg bg-rose-950/60 border border-rose-800 text-rose-300 text-xs">
            {errorMsg}
          </div>
        )}

        {/* Proceed Button */}
        <button
          type="button"
          onClick={handleProceed}
          disabled={loading || effectiveRupees < 10}
          className="w-full py-3 bg-emerald-600 hover:bg-emerald-500 disabled:opacity-50 text-white font-semibold rounded-xl text-sm transition-all shadow-md flex justify-center items-center gap-2"
        >
          {loading ? (
            <span>Initiating Checkout…</span>
          ) : (
            <span>Pay ₹{effectiveRupees} with UPI or Card</span>
          )}
        </button>

        <p className="text-center text-xs text-zinc-500 mt-4">
          Secured by Razorpay. UPI, NetBanking, and Cards supported.
        </p>
      </div>
    </div>
  );
}

export default function TopupPage() {
  return (
    <React.Suspense fallback={<div className="p-8 text-center text-sm text-zinc-400">Loading wallet…</div>}>
      <TopupContent />
    </React.Suspense>
  );
}
