import React from 'react';
import { Metadata } from 'next';
import { fetchAdminUserList } from '@/lib/server/admin/queries';
import { UserTable } from '@/components/admin/UserTable';
import { Users } from 'lucide-react';

export const metadata: Metadata = {
  title: 'Users · Svaram Admin',
};

export const dynamic = 'force-dynamic';

interface UsersPageProps {
  searchParams: Promise<{
    search?: string;
    status?: string;
  }>;
}

export default async function UsersPage(props: UsersPageProps) {
  const searchParams = await props.searchParams;
  const users = await fetchAdminUserList({
    search: searchParams.search,
    status: searchParams.status,
    limit: 50,
  });

  return (
    <div className="space-y-8 max-w-7xl mx-auto">
      {/* Top Header */}
      <div className="flex items-center justify-between">
        <div>
          <div className="flex items-center gap-2">
            <Users className="w-5 h-5 text-amber-400" />
            <h1 className="text-2xl font-serif text-white tracking-tight">User Management</h1>
          </div>
          <p className="mt-1 text-xs text-neutral-400">
            View profiles, manage approvals, and adjust wallet balances.
          </p>
        </div>
      </div>

      {/* Users Table */}
      <UserTable users={users} />
    </div>
  );
}
