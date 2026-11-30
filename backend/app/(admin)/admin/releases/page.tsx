import React from 'react';
import { listReleases } from '@/lib/server/admin/pilot-data';
import { publishReleaseAction } from '@/lib/server/admin/pilot-actions';
import { ReleasesView } from '@/components/pilot-admin/views';

export const dynamic = 'force-dynamic';

export default async function ReleasesPage() {
  return <ReleasesView releases={await listReleases()} publish={publishReleaseAction} />;
}
