import React from 'react';
import { requireAdminSession } from '@/lib/server/admin/guard';
import { createClient } from '@/lib/supabase/server';
import AdminDashboard from '@/components/AdminDashboard';

export const dynamic = 'force-dynamic';

export default async function HomePage() {
  const session = await requireAdminSession();
  const supabase = await createClient();
  const { data: { user } } = await supabase.auth.getUser();

  return (
    <AdminDashboard
      initialAdminUser={{
        id: session.adminId,
        email: session.email,
        name: user?.user_metadata?.full_name || user?.user_metadata?.name || session.email.split('@')[0],
        avatarUrl: user?.user_metadata?.avatar_url || user?.user_metadata?.picture,
      }}
    />
  );
}
