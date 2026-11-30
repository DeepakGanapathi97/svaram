import React from 'react';
import {
  INR_PER_USD,
  SPEND_CEILING_USD_MICROS,
  listProfiles,
  loadUsage,
  monthSpendUsdMicros,
  openFeedbackCount,
} from '@/lib/server/admin/pilot-data';
import { inrFromUsdMicros } from '@/lib/server/admin/pilot-stats';
import { setUserStatusAction } from '@/lib/server/admin/pilot-actions';
import { OverviewView } from '@/components/pilot-admin/views';

export const dynamic = 'force-dynamic';

export default async function OverviewPage() {
  const [profiles, usage, spend, openFeedback] = await Promise.all([
    listProfiles(),
    loadUsage(30),
    monthSpendUsdMicros(),
    openFeedbackCount(),
  ]);
  const t = usage.totals;
  return (
    <OverviewView
      approve={setUserStatusAction}
      data={{
        pending: profiles.filter((p) => p.status === 'pending_approval'),
        approvedCount: profiles.filter((p) => p.status === 'approved').length,
        activeUsers7: t.activeUsers7,
        today: t.today,
        dictations: t.dictations,
        failures: t.failures,
        medianMs: t.medianMs,
        spendInr: inrFromUsdMicros(spend, INR_PER_USD),
        ceilingInr: inrFromUsdMicros(SPEND_CEILING_USD_MICROS, INR_PER_USD),
        openFeedback,
        daily: usage.daily,
      }}
    />
  );
}
