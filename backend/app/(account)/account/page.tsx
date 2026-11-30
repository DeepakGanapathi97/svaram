import React from 'react';
import { redirect } from 'next/navigation';
import Link from 'next/link';
import { createClient } from '../../../lib/supabase/server';
import { getDbClient } from '../../../lib/server/db';
import { getServerEnv } from '../../../lib/server/env';
import { WalletCard } from '../../../components/account/WalletCard';
import { ReferralCard } from '../../../components/account/ReferralCard';
import { UsageHistory, LedgerItem } from '../../../components/account/UsageHistory';
import { DownloadBadges } from '../../../components/account/DownloadBadges';

export const dynamic = 'force-dynamic';

export default async function AccountPage() {
  const supabase = await createClient();
  const {
    data: { user },
  } = await supabase.auth.getUser();

  if (!user) {
    redirect('/login?next=/account');
  }

  const db = getDbClient();

  // Run independent database queries in parallel
  const [walletRes, profileRes, entriesRes, rewardsRes] = await Promise.all([
    db.from('wallets').select('*').eq('user_id', user.id).maybeSingle(),
    db.from('profiles').select('*').eq('id', user.id).maybeSingle(),
    db
      .from('ledger_entries')
      .select('id, kind, bucket, seconds_delta, created_at, metadata')
      .eq('user_id', user.id)
      .order('created_at', { ascending: false })
      .limit(10),
    db
      .from('ledger_entries')
      .select('seconds_delta')
      .eq('user_id', user.id)
      .eq('kind', 'referral_grant'),
  ]);

  const wallet = walletRes.data || {
    trial_seconds: 0,
    paid_seconds: 0,
    trial_expires_at: null,
    status: 'active',
  };

  const profile = profileRes.data || {
    referral_code: null,
  };

  const entries = (entriesRes.data as LedgerItem[]) || [];

  const totalSeconds = (wallet.trial_seconds || 0) + (wallet.paid_seconds || 0);
  const totalMinutes = Math.max(0, Math.round(totalSeconds / 60));
  const trialMinutes = Math.max(0, Math.round((wallet.trial_seconds || 0) / 60));
  const paidMinutes = Math.max(0, Math.round((wallet.paid_seconds || 0) / 60));
  const rupeesEquivalent = Math.max(0, totalSeconds / 60);

  const referralBonusSeconds = (rewardsRes.data || []).reduce(
    (acc, row) => acc + (row.seconds_delta || 0),
    0
  );
  const referralBonusMinutes = Math.round(referralBonusSeconds / 60);
  const referralsRewardedCount = (rewardsRes.data || []).length;

  const env = getServerEnv();
  const baseUrl = env.APP_BASE_URL || 'https://svaram.app';

  return (
    <div className="min-h-screen bg-zinc-950 text-zinc-100 py-12 px-4 sm:px-6 lg:px-8">
      <div className="max-w-4xl mx-auto space-y-8">
        {/* Navigation & Header */}
        <div className="flex flex-wrap items-center justify-between gap-4 pb-6 border-b border-zinc-800">
          <div>
            <Link href="/" className="text-xl font-bold tracking-tight text-white inline-block">
              Svaram
            </Link>
            <p className="text-xs text-zinc-400 mt-0.5">
              Signed in as <span className="font-mono text-zinc-200">{user.email}</span>
            </p>
          </div>

          <div className="flex items-center gap-3">
            <Link
              href="/download"
              className="text-xs text-zinc-400 hover:text-zinc-200 transition-colors"
            >
              Downloads
            </Link>
            <span className="text-zinc-700">·</span>
            <form action="/auth/signout" method="POST">
              <button
                type="submit"
                className="text-xs text-zinc-400 hover:text-zinc-200 transition-colors"
              >
                Sign Out
              </button>
            </form>
          </div>
        </div>

        {/* 1. Wallet Balance Card */}
        <WalletCard
          totalMinutes={totalMinutes}
          rupeesEquivalent={rupeesEquivalent}
          trialMinutes={trialMinutes}
          paidMinutes={paidMinutes}
          trialExpiresAt={wallet.trial_expires_at}
          walletStatus={wallet.status}
        />

        {/* 2. Referral Rewards Card */}
        <ReferralCard
          referralCode={profile.referral_code}
          referralsRewardedCount={referralsRewardedCount}
          referralBonusMinutes={referralBonusMinutes}
          baseUrl={baseUrl}
        />

        {/* 3. Recent Usage History */}
        <UsageHistory entries={entries} />

        {/* 4. Native App Downloads */}
        <DownloadBadges />
      </div>
    </div>
  );
}
