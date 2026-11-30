import React from 'react';
import { fetchAdminRoutingOverview } from '../../../../lib/server/admin/queries';
import { KillSwitchControl } from '../../../../components/admin/KillSwitchControl';
import { RouteEditor } from '../../../../components/admin/RouteEditor';
import { PriceTable } from '../../../../components/admin/PriceTable';

export const dynamic = 'force-dynamic';

export default async function AdminRoutingPage() {
  const routingData = await fetchAdminRoutingOverview();

  const killSwitchFlag = routingData.flags?.kill_switch;
  const routes = routingData.routes || [];
  const prices = routingData.prices || [];

  return (
    <div className="space-y-8">
      {/* Page Header */}
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-zinc-100">
          Routing, Model Kill Switch & Pricing
        </h1>
        <p className="text-sm text-zinc-400 mt-1">
          Manage AI model pipelines, global kill switches, minimum client versions, and token costs
        </p>
      </div>

      {/* Global Kill Switch */}
      <KillSwitchControl initialFlag={killSwitchFlag} />

      {/* Active Model Routes */}
      <RouteEditor routes={routes} />

      {/* Provider Token Pricing (Append-Only) */}
      <PriceTable prices={prices} />
    </div>
  );
}
