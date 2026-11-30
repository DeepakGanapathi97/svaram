import React from 'react';
import { Metadata } from 'next';
import { INR_PER_USD, listProfiles, loadUsage } from '@/lib/server/admin/pilot-data';
import { inrFromUsdMicros } from '@/lib/server/admin/pilot-stats';
import { deleteUserAction, setUserStatusAction } from '@/lib/server/admin/pilot-actions';
import { UsersView } from '@/components/pilot-admin/views';

export const metadata: Metadata = { title: 'Users · Svaram Admin' };
export const dynamic = 'force-dynamic';

export default async function UsersPage(props: { searchParams: Promise<{ search?: string; status?: string }> }) {
  const { search, status } = await props.searchParams;
  const [profiles, usage] = await Promise.all([listProfiles(search, status), loadUsage(30)]);
  const rows = profiles.map((p) => {
    const s = usage.users.get(p.id);
    return { ...p, stats: s ? { ...s, costInr: inrFromUsdMicros(s.costUsdMicros, INR_PER_USD) } : null };
  });
  return <UsersView rows={rows} search={search} status={status} setStatus={setUserStatusAction} remove={deleteUserAction} />;
}
