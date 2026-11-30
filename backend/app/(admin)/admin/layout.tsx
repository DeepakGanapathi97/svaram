import React from 'react';
import { requireAdminSession } from '@/lib/server/admin/guard';
import { AdminShell } from '@/components/pilot-admin/AdminShell';

export const dynamic = 'force-dynamic';

export default async function AdminLayout({ children }: { children: React.ReactNode }) {
  const session = await requireAdminSession();
  return <AdminShell email={session.email}>{children}</AdminShell>;
}
