import React from 'react';
import { Metadata } from 'next';
import { notFound } from 'next/navigation';
import Link from 'next/link';
import { fetchAdminUserDetail } from '@/lib/server/admin/queries';
import { getDbClient } from '@/lib/server/db';
import { UserActions } from '@/components/admin/UserActions';
import { LedgerList } from '@/components/admin/LedgerList';
import { EventList } from '@/components/admin/EventList';
import { ArrowLeft, User, Shield, Wallet, Mic, UserCheck } from 'lucide-react';

export const metadata: Metadata = {
  title: 'User Detail · Svaram Admin',
};

export const dynamic = 'force-dynamic';

interface UserDetailPageProps {
  params: Promise<{
    id: string;
  }>;
}

export default async function UserDetailPage(props: UserDetailPageProps) {
  const params = await props.params;
  const detail = await fetchAdminUserDetail(params.id);
  if (!detail) {
    notFound();
  }

  const db = getDbClient();

  // Fetch last 50 ledger entries for user
  const { data: ledgerEntries } = await db
    .from('ledger_entries')
    .select('id, kind, bucket, seconds_delta, amount_paise, trial_balance_after, paid_balance_after, reason, created_at')
    .eq('user_id', params.id)
    .order('created_at', { ascending: false })
    .limit(50);

  // Fetch last 50 dictation events for user
  const { data: dictationEvents } = await db
    .from('dictation_events')
    .select('id, mode, route_id, server_duration_seconds, billed_seconds, status, error_code, cost_micro_usd, server_timings_ms, created_at')
    .eq('user_id', params.id)
    .order('created_at', { ascending: false })
    .limit(50);

  const { profile, wallet, metrics } = detail;
  const trialMins = Math.floor(wallet.trial_seconds / 60);
  const paidMins = Math.floor(wallet.paid_seconds / 60);

  return (
    <div className="space-y-8 max-w-6xl mx-auto">
      {/* Back Button */}
      <Link
        href="/admin/users"
        className="inline-flex items-center gap-1.5 text-xs text-neutral-400 hover:text-neutral-200 transition-colors"
      >
        <ArrowLeft className="w-3.5 h-3.5" />
        <span>Back to Users list</span>
      </Link>

      {/* User Header & Actions Card */}
      <div className="p-6 md:p-8 rounded-3xl bg-neutral-900 border border-neutral-800 shadow-xl space-y-6">
        <div className="flex flex-col md:flex-row md:items-center justify-between gap-4">
          <div className="flex items-center gap-4">
            <div className="w-14 h-14 rounded-2xl bg-neutral-800 border border-neutral-700 flex items-center justify-center text-neutral-300 font-bold text-lg overflow-hidden shrink-0">
              {profile.avatar_url ? (
                <img src={profile.avatar_url} alt="" className="w-full h-full object-cover" />
              ) : (
                <User className="w-6 h-6 text-neutral-400" />
              )}
            </div>
            <div>
              <div className="flex items-center gap-2.5">
                <h1 className="text-2xl font-serif text-white tracking-tight">
                  {profile.full_name || 'Anonymous User'}
                </h1>
                <span className="px-2.5 py-0.5 rounded-full text-xs font-semibold bg-neutral-800 text-neutral-300 border border-neutral-700 font-mono">
                  {profile.status}
                </span>
              </div>
              <p className="text-xs text-neutral-400 font-mono mt-0.5">{profile.email}</p>
            </div>
          </div>

          <div className="text-xs text-neutral-500 font-mono">
            Joined: {new Date(profile.created_at).toLocaleDateString('en-GB', {
              day: 'numeric',
              month: 'short',
              year: 'numeric',
            })}
          </div>
        </div>

        {/* Action Controls */}
        <div className="pt-4 border-t border-neutral-800">
          <UserActions userId={profile.id} status={profile.status} />
        </div>
      </div>

      {/* Metrics & Profile Detail Tiles */}
      <div className="grid grid-cols-1 md:grid-cols-3 gap-6">
        {/* Wallet Tile */}
        <div className="p-6 rounded-2xl bg-neutral-900 border border-neutral-800 shadow-lg">
          <div className="flex items-center gap-2 text-xs font-semibold text-neutral-400 uppercase font-mono tracking-wider mb-4">
            <Wallet className="w-4 h-4 text-amber-400" />
            <span>Prepaid Wallet</span>
          </div>

          <div className="space-y-3 font-mono">
            <div className="flex justify-between items-baseline">
              <span className="text-xs text-neutral-400 font-sans">Trial Balance:</span>
              <span className="text-lg font-bold text-amber-400">{trialMins} mins</span>
            </div>
            <div className="flex justify-between items-baseline">
              <span className="text-xs text-neutral-400 font-sans">Paid Balance:</span>
              <div className="text-right">
                <span className="text-lg font-bold text-emerald-400">{paidMins} mins</span>
                <span className="text-[11px] text-neutral-500 block font-normal">(₹{paidMins})</span>
              </div>
            </div>
            <div className="flex justify-between items-center text-xs pt-2 border-t border-neutral-800">
              <span className="text-neutral-500 font-sans">Status:</span>
              <span className="text-neutral-300">{wallet.status}</span>
            </div>
          </div>
        </div>

        {/* Usage Tile */}
        <div className="p-6 rounded-2xl bg-neutral-900 border border-neutral-800 shadow-lg">
          <div className="flex items-center gap-2 text-xs font-semibold text-neutral-400 uppercase font-mono tracking-wider mb-4">
            <Mic className="w-4 h-4 text-amber-400" />
            <span>Usage Stats</span>
          </div>

          <div className="space-y-3 font-mono">
            <div className="flex justify-between items-baseline">
              <span className="text-xs text-neutral-400 font-sans">Total Dictations:</span>
              <span className="text-lg font-bold text-neutral-100">{metrics.dictations_count}</span>
            </div>
            <div className="flex justify-between items-baseline">
              <span className="text-xs text-neutral-400 font-sans">Spoken Minutes:</span>
              <span className="text-lg font-bold text-neutral-100">{metrics.total_minutes_dictated}</span>
            </div>
            <div className="flex justify-between items-center text-xs pt-2 border-t border-neutral-800">
              <span className="text-neutral-500 font-sans">Platform:</span>
              <span className="text-neutral-300">{profile.platform || profile.platform_interest || '—'}</span>
            </div>
          </div>
        </div>

        {/* Referral & Growth Tile */}
        <div className="p-6 rounded-2xl bg-neutral-900 border border-neutral-800 shadow-lg">
          <div className="flex items-center gap-2 text-xs font-semibold text-neutral-400 uppercase font-mono tracking-wider mb-4">
            <UserCheck className="w-4 h-4 text-amber-400" />
            <span>Referrals</span>
          </div>

          <div className="space-y-3 font-mono">
            <div className="flex justify-between items-baseline">
              <span className="text-xs text-neutral-400 font-sans">Referral Code:</span>
              <span className="text-sm font-bold text-amber-400">{profile.referral_code || '—'}</span>
            </div>
            <div className="flex justify-between items-baseline">
              <span className="text-xs text-neutral-400 font-sans">Friends Invited:</span>
              <span className="text-lg font-bold text-neutral-100">{metrics.referrals_count}</span>
            </div>
            <div className="flex justify-between items-center text-xs pt-2 border-t border-neutral-800">
              <span className="text-neutral-500 font-sans">Referred By:</span>
              <span className="text-neutral-400 truncate max-w-[120px]">{profile.referred_by || 'Organic'}</span>
            </div>
          </div>
        </div>
      </div>

      {/* Ledger History List */}
      <LedgerList entries={ledgerEntries || []} />

      {/* Dictation Events List (No user text or audio) */}
      <EventList events={dictationEvents || []} />
    </div>
  );
}
