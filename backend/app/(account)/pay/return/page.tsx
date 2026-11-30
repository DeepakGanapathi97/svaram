'use client';

import React, { useEffect, useState } from 'react';
import { useSearchParams } from 'next/navigation';
import Link from 'next/link';

interface TopupStatus {
  topup_id: string;
  order_id: string;
  status: string;
  amount_paise: number;
  seconds_to_credit: number;
  minutes: number;
  paid_at?: string;
}

function PayReturnContent() {
  const searchParams = useSearchParams();
  const topupId = searchParams?.get('topup_id') || searchParams?.get('order_id');

  const [topup, setTopup] = useState<TopupStatus | null>(null);
  const [loading, setLoading] = useState(true);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  useEffect(() => {
    if (!topupId) {
      setErrorMsg('No topup reference found in payment return link.');
      setLoading(false);
      return;
    }

    let attempts = 0;
    const maxAttempts = 10;
    let timerId: NodeJS.Timeout;

    const checkStatus = async () => {
      try {
        attempts++;
        const res = await fetch(`/api/v1/topups/${topupId}`);
        if (!res.ok) {
          throw new Error('Could not fetch payment status.');
        }

        const data = (await res.json()) as TopupStatus;
        setTopup(data);

        if (data.status === 'paid' || data.status === 'failed') {
          setLoading(false);
          return;
        }

        if (attempts < maxAttempts) {
          timerId = setTimeout(checkStatus, 1500);
        } else {
          setLoading(false);
        }
      } catch (err: unknown) {
        if (attempts >= maxAttempts) {
          setErrorMsg((err as Error).message || 'Unable to verify payment status.');
          setLoading(false);
        } else {
          timerId = setTimeout(checkStatus, 1500);
        }
      }
    };

    checkStatus();

    return () => {
      if (timerId) clearTimeout(timerId);
    };
  }, [topupId]);

  const isPaid = topup?.status === 'paid';
  const isFailed = topup?.status === 'failed';

  return (
    <div className="min-h-screen bg-zinc-950 text-zinc-100 flex flex-col justify-center items-center px-4 py-12">
      <div className="w-full max-w-md bg-zinc-900 border border-zinc-800 rounded-2xl p-6 sm:p-8 text-center shadow-xl">
        <Link href="/" className="inline-block text-lg font-bold tracking-tight text-white mb-6">
          Svaram
        </Link>

        {loading ? (
          <div>
            <div className="w-12 h-12 border-3 border-emerald-500 border-t-transparent rounded-full animate-spin mx-auto mb-4" />
            <h1 className="text-xl font-bold text-zinc-100 mb-2">
              Adding Minutes to Your Wallet…
            </h1>
            <p className="text-xs text-zinc-400">
              Confirming transaction with payment gateway. This typically takes 2–5 seconds.
            </p>
          </div>
        ) : isPaid ? (
          <div>
            <div className="w-14 h-14 bg-emerald-950/70 border border-emerald-700/80 rounded-full flex items-center justify-center mx-auto mb-4">
              <svg
                className="w-8 h-8 text-emerald-400"
                fill="none"
                stroke="currentColor"
                viewBox="0 0 24 24"
              >
                <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2.5} d="M5 13l4 4L19 7" />
              </svg>
            </div>
            <h1 className="text-2xl font-bold text-zinc-100 mb-2">
              Payment Confirmed!
            </h1>
            <p className="text-sm text-zinc-300 mb-6">
              <span className="font-bold text-emerald-400 font-mono text-base">
                +{topup?.minutes} minutes
              </span>{' '}
              have been credited to your prepaid wallet.
            </p>

            <div className="space-y-3">
              <a
                href="svaram://open"
                className="block w-full py-3 bg-emerald-600 hover:bg-emerald-500 text-white font-semibold rounded-xl text-sm transition-all shadow-md"
              >
                Open Svaram App
              </a>
              <Link
                href="/account"
                className="block w-full py-2.5 bg-zinc-800 hover:bg-zinc-700 text-zinc-200 font-medium rounded-xl text-xs transition-colors"
              >
                Go to Account
              </Link>
            </div>
          </div>
        ) : isFailed ? (
          <div>
            <div className="w-14 h-14 bg-rose-950/70 border border-rose-700/80 rounded-full flex items-center justify-center mx-auto mb-4">
              <svg
                className="w-8 h-8 text-rose-400"
                fill="none"
                stroke="currentColor"
                viewBox="0 0 24 24"
              >
                <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M6 18L18 6M6 6l12 12" />
              </svg>
            </div>
            <h1 className="text-2xl font-bold text-zinc-100 mb-2">
              Payment Unsuccessful
            </h1>
            <p className="text-xs text-zinc-400 mb-6">
              The transaction was cancelled or declined by your bank. Your wallet was not charged.
            </p>
            <Link
              href="/account/topup"
              className="inline-block px-6 py-2.5 bg-zinc-800 hover:bg-zinc-700 text-zinc-200 font-medium rounded-xl text-sm transition-colors"
            >
              Try Again
            </Link>
          </div>
        ) : (
          <div>
            <div className="w-12 h-12 bg-amber-950/70 border border-amber-700/80 rounded-full flex items-center justify-center mx-auto mb-4">
              <svg className="w-6 h-6 text-amber-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M12 8v4l3 3m6-3a9 9 0 11-18 0 9 9 0 0118 0z" />
              </svg>
            </div>
            <h1 className="text-xl font-bold text-zinc-100 mb-2">
              Payment Processing
            </h1>
            <p className="text-xs text-zinc-400 mb-6">
              Your payment is being confirmed with the bank. Your minutes will reflect automatically in your wallet within a few minutes.
            </p>
            <Link
              href="/account"
              className="inline-block px-6 py-2.5 bg-zinc-800 hover:bg-zinc-700 text-zinc-200 font-medium rounded-xl text-sm transition-colors"
            >
              View Account
            </Link>
          </div>
        )}
      </div>
    </div>
  );
}

export default function PayReturnPage() {
  return (
    <React.Suspense fallback={<div className="p-8 text-center text-sm text-zinc-400">Verifying payment…</div>}>
      <PayReturnContent />
    </React.Suspense>
  );
}
