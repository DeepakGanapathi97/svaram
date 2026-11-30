'use client';

import React, { useState } from 'react';
import Link from 'next/link';
import { useRouter, useSearchParams } from 'next/navigation';
import { AdminUserListItem } from '@/lib/server/admin/queries';
import { Search, Filter, ChevronRight, User } from 'lucide-react';

interface UserTableProps {
  users: AdminUserListItem[];
}

export function UserTable({ users }: UserTableProps) {
  const router = useRouter();
  const searchParams = useSearchParams();

  const [searchTerm, setSearchTerm] = useState(searchParams.get('search') || '');
  const [statusFilter, setStatusFilter] = useState(searchParams.get('status') || '');

  function handleFilter(e: React.FormEvent) {
    e.preventDefault();
    const params = new URLSearchParams();
    if (searchTerm) params.set('search', searchTerm);
    if (statusFilter) params.set('status', statusFilter);
    router.push(`/admin/users?${params.toString()}`);
  }

  function getStatusBadge(status: string) {
    switch (status) {
      case 'approved':
      case 'active':
        return (
          <span className="px-2.5 py-0.5 rounded-full text-[11px] font-semibold bg-emerald-500/10 text-emerald-400 border border-emerald-500/20">
            Approved
          </span>
        );
      case 'pending_approval':
      case 'pending':
        return (
          <span className="px-2.5 py-0.5 rounded-full text-[11px] font-semibold bg-amber-500/10 text-amber-400 border border-amber-500/20">
            Pending Approval
          </span>
        );
      case 'suspended':
        return (
          <span className="px-2.5 py-0.5 rounded-full text-[11px] font-semibold bg-rose-500/10 text-rose-400 border border-rose-500/20">
            Suspended
          </span>
        );
      case 'rejected':
        return (
          <span className="px-2.5 py-0.5 rounded-full text-[11px] font-semibold bg-neutral-800 text-neutral-400 border border-neutral-700">
            Rejected
          </span>
        );
      default:
        return (
          <span className="px-2.5 py-0.5 rounded-full text-[11px] font-semibold bg-neutral-800 text-neutral-300">
            {status}
          </span>
        );
    }
  }

  return (
    <div className="space-y-6">
      {/* Search and Filters Bar */}
      <form onSubmit={handleFilter} className="flex flex-col sm:flex-row gap-3">
        <div className="relative flex-1">
          <Search className="w-4 h-4 text-neutral-400 absolute left-3.5 top-1/2 -translate-y-1/2 pointer-events-none" />
          <input
            type="text"
            placeholder="Search users by email or name..."
            value={searchTerm}
            onChange={(e) => setSearchTerm(e.target.value)}
            className="w-full pl-10 pr-4 py-2 bg-neutral-900 border border-neutral-800 rounded-xl text-xs text-neutral-200 placeholder:text-neutral-500 focus:outline-none focus:border-amber-500"
          />
        </div>

        <div className="flex gap-2">
          <select
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value)}
            className="px-3 py-2 bg-neutral-900 border border-neutral-800 rounded-xl text-xs text-neutral-300 focus:outline-none focus:border-amber-500"
          >
            <option value="">All Statuses</option>
            <option value="pending_approval">Pending Approval</option>
            <option value="approved">Approved</option>
            <option value="suspended">Suspended</option>
            <option value="rejected">Rejected</option>
          </select>

          <button
            type="submit"
            className="px-4 py-2 bg-neutral-800 hover:bg-neutral-700 text-neutral-200 text-xs font-semibold rounded-xl transition-colors"
          >
            Filter
          </button>
        </div>
      </form>

      {/* Users Table */}
      <div className="overflow-x-auto rounded-2xl border border-neutral-800 bg-neutral-900 shadow-xl">
        <table className="w-full text-left border-collapse">
          <thead>
            <tr className="border-b border-neutral-800 bg-neutral-950/60 text-[11px] uppercase tracking-wider text-neutral-400 font-semibold font-mono">
              <th className="py-3 px-4">User</th>
              <th className="py-3 px-4">Status</th>
              <th className="py-3 px-4">Platform</th>
              <th className="py-3 px-4 text-right">Trial</th>
              <th className="py-3 px-4 text-right">Paid</th>
              <th className="py-3 px-4">Joined</th>
              <th className="py-3 px-4 text-right">Action</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-neutral-800 text-xs">
            {users.length === 0 ? (
              <tr>
                <td colSpan={7} className="py-12 text-center text-neutral-500 text-sm">
                  No users found matching query
                </td>
              </tr>
            ) : (
              users.map((u) => {
                const trialMins = Math.floor(u.trial_seconds / 60);
                const paidMins = Math.floor(u.paid_seconds / 60);

                return (
                  <tr key={u.id} className="hover:bg-neutral-800/40 transition-colors">
                    <td className="py-3.5 px-4">
                      <div className="flex items-center gap-3">
                        <div className="w-8 h-8 rounded-full bg-neutral-800 border border-neutral-700 flex items-center justify-center text-neutral-300 font-semibold text-xs shrink-0 overflow-hidden">
                          {u.avatar_url ? (
                            <img src={u.avatar_url} alt="" className="w-full h-full object-cover" />
                          ) : (
                            <User className="w-4 h-4 text-neutral-400" />
                          )}
                        </div>
                        <div className="min-w-0">
                          <div className="font-medium text-neutral-200 truncate">
                            {u.full_name || 'Anonymous User'}
                          </div>
                          <div className="text-[11px] text-neutral-400 truncate font-mono">
                            {u.email}
                          </div>
                        </div>
                      </div>
                    </td>

                    <td className="py-3.5 px-4 whitespace-nowrap">
                      {getStatusBadge(u.status)}
                    </td>

                    <td className="py-3.5 px-4 whitespace-nowrap text-neutral-300">
                      <span className="font-mono text-[11px]">
                        {u.platform || u.platform_interest || '—'}
                      </span>
                    </td>

                    <td className="py-3.5 px-4 text-right font-mono font-medium text-amber-400 whitespace-nowrap">
                      {trialMins} min
                    </td>

                    <td className="py-3.5 px-4 text-right font-mono font-medium text-emerald-400 whitespace-nowrap">
                      {paidMins} min
                      <span className="text-[10px] text-neutral-500 block font-normal">
                        (₹{paidMins})
                      </span>
                    </td>

                    <td className="py-3.5 px-4 text-neutral-400 whitespace-nowrap text-[11px] font-mono">
                      {new Date(u.created_at).toLocaleDateString('en-GB', {
                        day: 'numeric',
                        month: 'short',
                        year: 'numeric',
                      })}
                    </td>

                    <td className="py-3.5 px-4 text-right whitespace-nowrap">
                      <Link
                        href={`/admin/users/${u.id}`}
                        className="inline-flex items-center gap-1 text-xs text-amber-400 hover:text-amber-300 font-medium px-2.5 py-1 rounded-lg hover:bg-amber-400/10 transition-colors"
                      >
                        <span>Manage</span>
                        <ChevronRight className="w-3.5 h-3.5" />
                      </Link>
                    </td>
                  </tr>
                );
              })
            )}
          </tbody>
        </table>
      </div>
    </div>
  );
}
