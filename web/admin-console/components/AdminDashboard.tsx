'use client';

import { useState, useEffect, useMemo, useCallback } from 'react';
import { createClient } from '@/lib/supabase/client';
import { AdminUserData, AdminAuditLog } from '@/lib/types';
import {
  Users,
  Clock,
  CheckCircle2,
  XCircle,
  Search,
  Filter,
  RefreshCw,
  LogOut,
  Sliders,
  Shield,
  Activity,
  Laptop,
  Smartphone,
  Globe,
  Plus,
  AlertTriangle,
  History,
  Check,
  ChevronRight,
  ExternalLink,
} from 'lucide-react';

interface Props {
  initialAdminUser: {
    id: string;
    email: string;
    name?: string;
    avatarUrl?: string;
  };
}

export default function AdminDashboard({ initialAdminUser }: Props) {
  const [users, setUsers] = useState<AdminUserData[]>([]);
  const [auditLogs, setAuditLogs] = useState<AdminAuditLog[]>([]);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [activeTab, setActiveTab] = useState<'users' | 'audit'>('users');
  const [statusFilter, setStatusFilter] = useState<'all' | 'pending_approval' | 'approved' | 'restricted'>('all');
  const [platformFilter, setPlatformFilter] = useState<string>('all');
  const [searchQuery, setSearchQuery] = useState('');
  const [actionPendingId, setActionPendingId] = useState<string | null>(null);

  // Quota Adjustment Modal State
  const [selectedUserForQuota, setSelectedUserForQuota] = useState<AdminUserData | null>(null);
  const [quotaToAdd, setQuotaToAdd] = useState<number>(10);
  const [quotaAdjusting, setQuotaAdjusting] = useState(false);

  const fetchUsers = useCallback(async () => {
    try {
      setRefreshing(true);
      const res = await fetch('/api/admin/users');
      if (res.ok) {
        const data = await res.json();
        setUsers(data.users || []);
      }
    } catch (err) {
      console.error('Failed to load users:', err);
    } finally {
      setRefreshing(false);
      setLoading(false);
    }
  }, []);

  const fetchAuditLogs = useCallback(async () => {
    try {
      const res = await fetch('/api/admin/audit-logs');
      if (res.ok) {
        const data = await res.json();
        setAuditLogs(data.logs || []);
      }
    } catch (err) {
      console.error('Failed to load audit logs:', err);
    }
  }, []);

  useEffect(() => {
    fetchUsers();
    fetchAuditLogs();
  }, [fetchUsers, fetchAuditLogs]);

  const handleSignOut = async () => {
    const supabase = createClient();
    await supabase.auth.signOut();
    window.location.href = '/login';
  };

  const handleApprove = async (userId: string) => {
    try {
      setActionPendingId(userId);
      const res = await fetch('/api/admin/approve', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ targetUserId: userId }),
      });

      if (res.ok) {
        // Optimistically update
        setUsers(prev => prev.map(u => u.id === userId ? { ...u, status: 'approved', approved_at: new Date().toISOString() } : u));
        fetchAuditLogs();
      }
    } catch (err) {
      console.error('Approve failed:', err);
    } finally {
      setActionPendingId(null);
    }
  };

  const handleReject = async (userId: string) => {
    try {
      setActionPendingId(userId);
      const res = await fetch('/api/admin/reject', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ targetUserId: userId }),
      });

      if (res.ok) {
        // Optimistically update
        setUsers(prev => prev.map(u => u.id === userId ? { ...u, status: 'restricted' } : u));
        fetchAuditLogs();
      }
    } catch (err) {
      console.error('Reject failed:', err);
    } finally {
      setActionPendingId(null);
    }
  };

  const handleAdjustQuotaSubmit = async () => {
    if (!selectedUserForQuota) return;
    try {
      setQuotaAdjusting(true);
      const res = await fetch('/api/admin/adjust-quota', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          targetUserId: selectedUserForQuota.id,
          additionalRequests: quotaToAdd,
        }),
      });

      if (res.ok) {
        // Refresh users
        await fetchUsers();
        await fetchAuditLogs();
        setSelectedUserForQuota(null);
      }
    } catch (err) {
      console.error('Quota adjustment failed:', err);
    } finally {
      setQuotaAdjusting(false);
    }
  };

  // Metrics
  const stats = useMemo(() => {
    const total = users.length;
    const pending = users.filter(u => u.status === 'pending_approval').length;
    const approved = users.filter(u => u.status === 'approved').length;
    const restricted = users.filter(u => u.status === 'restricted').length;
    const totalRequests = users.reduce((acc, u) => acc + (u.wallet?.total_requests_count || 0), 0);
    const totalSeconds = users.reduce((acc, u) => acc + (u.wallet?.total_audio_seconds_used || 0), 0);

    return { total, pending, approved, restricted, totalRequests, totalSeconds };
  }, [users]);

  // Filtered users
  const filteredUsers = useMemo(() => {
    return users.filter(user => {
      // Status filter
      if (statusFilter !== 'all' && user.status !== statusFilter) {
        return false;
      }
      // Platform filter
      if (platformFilter !== 'all') {
        const userPlatform = (user.platform || 'macos').toLowerCase();
        if (userPlatform !== platformFilter.toLowerCase()) {
          return false;
        }
      }
      // Query filter
      if (searchQuery.trim()) {
        const q = searchQuery.toLowerCase();
        const matchEmail = user.email.toLowerCase().includes(q);
        const matchName = (user.full_name || '').toLowerCase().includes(q);
        const matchId = user.id.toLowerCase().includes(q);
        if (!matchEmail && !matchName && !matchId) return false;
      }
      return true;
    });
  }, [users, statusFilter, platformFilter, searchQuery]);

  return (
    <div className="min-h-screen bg-[#0c0d12] text-neutral-100 flex flex-col select-none">
      {/* Top Navigation Bar */}
      <header className="border-b border-white/10 bg-[#12141c]/80 backdrop-blur-md sticky top-0 z-30 px-4 sm:px-8 py-3.5 flex items-center justify-between">
        <div className="flex items-center gap-3">
          <div className="w-9 h-9 rounded-xl bg-gradient-to-br from-amber-400 to-amber-600 p-[1px] shadow-lg shadow-amber-500/10 flex items-center justify-center">
            <div className="w-full h-full bg-[#11131a] rounded-xl flex items-center justify-center">
              <span className="text-sm font-black bg-gradient-to-r from-amber-200 to-amber-400 bg-clip-text text-transparent">
                Sv
              </span>
            </div>
          </div>
          <div>
            <div className="flex items-center gap-2">
              <h1 className="text-base font-bold text-white tracking-tight">Svaram</h1>
              <span className="text-[11px] font-semibold px-2 py-0.5 rounded-full bg-amber-500/15 text-amber-300 border border-amber-500/30">
                Admin Console
              </span>
            </div>
            <p className="text-[11px] text-neutral-400">Managed Service & Manual Approval Portal</p>
          </div>
        </div>

        <div className="flex items-center gap-4">
          <div className="hidden sm:flex items-center gap-2 px-3 py-1.5 rounded-lg bg-neutral-900/60 border border-white/5 text-xs">
            <span className="w-2 h-2 rounded-full bg-emerald-400 animate-pulse" />
            <span className="text-neutral-400 font-mono">bphgqkpyuebnqaoosszg (ap-south-1)</span>
          </div>

          <div className="flex items-center gap-3 pl-2 sm:border-l border-white/10">
            <div className="text-right hidden sm:block">
              <div className="text-xs font-medium text-white">{initialAdminUser.name || 'Admin'}</div>
              <div className="text-[11px] text-neutral-400">{initialAdminUser.email}</div>
            </div>
            {initialAdminUser.avatarUrl ? (
              <img
                src={initialAdminUser.avatarUrl}
                alt="Avatar"
                className="w-8 h-8 rounded-full border border-amber-500/30 object-cover"
              />
            ) : (
              <div className="w-8 h-8 rounded-full bg-amber-500/20 border border-amber-500/30 flex items-center justify-center text-xs font-semibold text-amber-300">
                {initialAdminUser.email[0].toUpperCase()}
              </div>
            )}
            <button
              onClick={handleSignOut}
              title="Sign Out"
              className="p-2 rounded-lg text-neutral-400 hover:text-rose-400 hover:bg-rose-500/10 transition-colors"
            >
              <LogOut className="w-4 h-4" />
            </button>
          </div>
        </div>
      </header>

      {/* Main Content Area */}
      <main className="flex-1 max-w-7xl w-full mx-auto px-4 sm:px-8 py-8 space-y-8">
        {/* KPI Metric Cards */}
        <div className="grid grid-cols-2 md:grid-cols-3 lg:grid-cols-6 gap-3.5">
          {/* Card 1: Total Users */}
          <div className="bg-[#12141c] border border-white/10 rounded-xl p-4 flex flex-col justify-between">
            <div className="flex items-center justify-between text-neutral-400 text-xs font-medium">
              <span>Total Users</span>
              <Users className="w-4 h-4 text-neutral-400" />
            </div>
            <div className="mt-3 text-2xl font-bold text-white font-mono">{stats.total}</div>
            <div className="text-[11px] text-neutral-400 mt-1">Registered profiles</div>
          </div>

          {/* Card 2: Pending Approval */}
          <div className={`bg-[#12141c] border rounded-xl p-4 flex flex-col justify-between transition-all ${
            stats.pending > 0 ? 'border-amber-500/50 bg-amber-500/[0.03] shadow-lg shadow-amber-500/5' : 'border-white/10'
          }`}>
            <div className="flex items-center justify-between text-amber-300 text-xs font-medium">
              <span>Pending Review</span>
              <Clock className="w-4 h-4 text-amber-400" />
            </div>
            <div className="mt-3 text-2xl font-bold text-amber-400 font-mono flex items-center gap-2">
              {stats.pending}
              {stats.pending > 0 && (
                <span className="text-[10px] font-sans px-2 py-0.5 rounded-full bg-amber-500/20 text-amber-200 border border-amber-500/40">
                  Action needed
                </span>
              )}
            </div>
            <div className="text-[11px] text-neutral-400 mt-1">Awaiting demo access</div>
          </div>

          {/* Card 3: Approved Users */}
          <div className="bg-[#12141c] border border-white/10 rounded-xl p-4 flex flex-col justify-between">
            <div className="flex items-center justify-between text-emerald-400 text-xs font-medium">
              <span>Approved</span>
              <CheckCircle2 className="w-4 h-4 text-emerald-400" />
            </div>
            <div className="mt-3 text-2xl font-bold text-emerald-300 font-mono">{stats.approved}</div>
            <div className="text-[11px] text-neutral-400 mt-1">Full access active</div>
          </div>

          {/* Card 4: Restricted Users */}
          <div className="bg-[#12141c] border border-white/10 rounded-xl p-4 flex flex-col justify-between">
            <div className="flex items-center justify-between text-rose-400 text-xs font-medium">
              <span>Restricted</span>
              <XCircle className="w-4 h-4 text-rose-400" />
            </div>
            <div className="mt-3 text-2xl font-bold text-rose-300 font-mono">{stats.restricted}</div>
            <div className="text-[11px] text-neutral-400 mt-1">Locked out</div>
          </div>

          {/* Card 5: Total Requests */}
          <div className="bg-[#12141c] border border-white/10 rounded-xl p-4 flex flex-col justify-between">
            <div className="flex items-center justify-between text-neutral-400 text-xs font-medium">
              <span>Dictations</span>
              <Activity className="w-4 h-4 text-amber-400" />
            </div>
            <div className="mt-3 text-2xl font-bold text-white font-mono">{stats.totalRequests}</div>
            <div className="text-[11px] text-neutral-400 mt-1">Total model inferences</div>
          </div>

          {/* Card 6: Audio Minutes */}
          <div className="bg-[#12141c] border border-white/10 rounded-xl p-4 flex flex-col justify-between">
            <div className="flex items-center justify-between text-neutral-400 text-xs font-medium">
              <span>Audio Audio</span>
              <Sliders className="w-4 h-4 text-indigo-400" />
            </div>
            <div className="mt-3 text-2xl font-bold text-white font-mono">
              {(stats.totalSeconds / 60).toFixed(1)}m
            </div>
            <div className="text-[11px] text-neutral-400 mt-1">{stats.totalSeconds} total seconds</div>
          </div>
        </div>

        {/* Tab Selector & Controls */}
        <div className="flex flex-col sm:flex-row items-stretch sm:items-center justify-between gap-4 border-b border-white/10 pb-4">
          <div className="flex items-center gap-1.5 p-1 rounded-xl bg-[#14161f] border border-white/5">
            <button
              onClick={() => setActiveTab('users')}
              className={`flex items-center gap-2 px-4 py-2 rounded-lg text-xs font-semibold transition-all ${
                activeTab === 'users'
                  ? 'bg-amber-500/20 text-amber-300 border border-amber-500/30'
                  : 'text-neutral-400 hover:text-white'
              }`}
            >
              <Users className="w-3.5 h-3.5" />
              <span>User Approvals & Management</span>
              <span className="ml-1 text-[10px] px-1.5 py-0.2 rounded-full bg-neutral-800 text-neutral-300">
                {users.length}
              </span>
            </button>

            <button
              onClick={() => setActiveTab('audit')}
              className={`flex items-center gap-2 px-4 py-2 rounded-lg text-xs font-semibold transition-all ${
                activeTab === 'audit'
                  ? 'bg-amber-500/20 text-amber-300 border border-amber-500/30'
                  : 'text-neutral-400 hover:text-white'
              }`}
            >
              <History className="w-3.5 h-3.5" />
              <span>Audit Log</span>
              <span className="ml-1 text-[10px] px-1.5 py-0.2 rounded-full bg-neutral-800 text-neutral-300">
                {auditLogs.length}
              </span>
            </button>
          </div>

          <div className="flex items-center gap-2.5">
            <button
              onClick={() => {
                fetchUsers();
                fetchAuditLogs();
              }}
              disabled={refreshing}
              className="flex items-center gap-2 px-3 py-2 rounded-lg bg-[#14161f] hover:bg-[#1a1d28] border border-white/10 text-xs text-neutral-300 transition-all disabled:opacity-50"
            >
              <RefreshCw className={`w-3.5 h-3.5 ${refreshing ? 'animate-spin text-amber-400' : ''}`} />
              <span>Refresh</span>
            </button>
          </div>
        </div>

        {/* Tab 1: Users & Approvals */}
        {activeTab === 'users' && (
          <div className="space-y-4">
            {/* Search & Filters */}
            <div className="flex flex-col md:flex-row items-stretch md:items-center justify-between gap-3">
              {/* Search Bar */}
              <div className="relative flex-1 max-w-md">
                <Search className="w-4 h-4 text-neutral-400 absolute left-3.5 top-1/2 -translate-y-1/2" />
                <input
                  type="text"
                  placeholder="Search by user email, name, or UUID..."
                  value={searchQuery}
                  onChange={e => setSearchQuery(e.target.value)}
                  className="w-full bg-[#12141c] border border-white/10 rounded-xl pl-10 pr-4 py-2.5 text-xs text-white placeholder-neutral-500 focus:outline-none focus:border-amber-500/50 transition-colors"
                />
              </div>

              {/* Status and Platform Filters */}
              <div className="flex flex-wrap items-center gap-2">
                <div className="flex items-center gap-1 p-1 rounded-xl bg-[#12141c] border border-white/10 text-xs">
                  <button
                    onClick={() => setStatusFilter('all')}
                    className={`px-3 py-1.5 rounded-lg font-medium transition-colors ${
                      statusFilter === 'all' ? 'bg-white/10 text-white font-semibold' : 'text-neutral-400 hover:text-neutral-200'
                    }`}
                  >
                    All ({users.length})
                  </button>
                  <button
                    onClick={() => setStatusFilter('pending_approval')}
                    className={`px-3 py-1.5 rounded-lg font-medium transition-colors ${
                      statusFilter === 'pending_approval' ? 'bg-amber-500/20 text-amber-300 font-semibold border border-amber-500/30' : 'text-neutral-400 hover:text-neutral-200'
                    }`}
                  >
                    Pending ({stats.pending})
                  </button>
                  <button
                    onClick={() => setStatusFilter('approved')}
                    className={`px-3 py-1.5 rounded-lg font-medium transition-colors ${
                      statusFilter === 'approved' ? 'bg-emerald-500/20 text-emerald-300 font-semibold border border-emerald-500/30' : 'text-neutral-400 hover:text-neutral-200'
                    }`}
                  >
                    Approved ({stats.approved})
                  </button>
                  <button
                    onClick={() => setStatusFilter('restricted')}
                    className={`px-3 py-1.5 rounded-lg font-medium transition-colors ${
                      statusFilter === 'restricted' ? 'bg-rose-500/20 text-rose-300 font-semibold border border-rose-500/30' : 'text-neutral-400 hover:text-neutral-200'
                    }`}
                  >
                    Restricted ({stats.restricted})
                  </button>
                </div>

                {/* Platform dropdown */}
                <select
                  value={platformFilter}
                  onChange={e => setPlatformFilter(e.target.value)}
                  className="bg-[#12141c] border border-white/10 rounded-xl px-3 py-2 text-xs text-neutral-300 focus:outline-none focus:border-amber-500/50"
                >
                  <option value="all">All Platforms</option>
                  <option value="macos">macOS</option>
                  <option value="android">Android</option>
                  <option value="windows">Windows</option>
                  <option value="web">Web</option>
                </select>
              </div>
            </div>

            {/* Users Table */}
            <div className="bg-[#12141c] border border-white/10 rounded-2xl overflow-hidden shadow-xl">
              <div className="overflow-x-auto">
                <table className="w-full text-left text-xs text-neutral-300">
                  <thead className="bg-[#151722] text-neutral-400 uppercase tracking-wider text-[10px] font-semibold border-b border-white/10">
                    <tr>
                      <th className="py-3 px-4">User</th>
                      <th className="py-3 px-4">Status</th>
                      <th className="py-3 px-4">Platform</th>
                      <th className="py-3 px-4">Joined</th>
                      <th className="py-3 px-4">Quota Remaining</th>
                      <th className="py-3 px-4">Usage Count</th>
                      <th className="py-3 px-4 text-right">Approval Actions</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-white/5">
                    {loading ? (
                      <tr>
                        <td colSpan={7} className="py-12 text-center text-neutral-400">
                          <div className="inline-flex items-center gap-2">
                            <div className="w-4 h-4 border-2 border-amber-400 border-t-transparent rounded-full animate-spin" />
                            <span>Loading registered users from Supabase...</span>
                          </div>
                        </td>
                      </tr>
                    ) : filteredUsers.length === 0 ? (
                      <tr>
                        <td colSpan={7} className="py-12 text-center text-neutral-400">
                          <div className="max-w-sm mx-auto space-y-2">
                            <Users className="w-8 h-8 mx-auto text-neutral-400" />
                            <p className="font-medium text-neutral-300">No users found</p>
                            <p className="text-[11px] text-neutral-400">
                              {searchQuery ? `No users match "${searchQuery}"` : 'When users register in the Svaram client app, they will appear here awaiting approval.'}
                            </p>
                          </div>
                        </td>
                      </tr>
                    ) : (
                      filteredUsers.map(user => {
                        const isPending = user.status === 'pending_approval';
                        const isApproved = user.status === 'approved';
                        const isRestricted = user.status === 'restricted';
                        const isActionPending = actionPendingId === user.id;

                        return (
                          <tr
                            key={user.id}
                            className={`hover:bg-white/[0.02] transition-colors ${
                              isPending ? 'bg-amber-500/[0.02]' : ''
                            }`}
                          >
                            {/* User details */}
                            <td className="py-3.5 px-4">
                              <div className="flex items-center gap-3">
                                {user.avatar_url ? (
                                  <img
                                    src={user.avatar_url}
                                    alt="Avatar"
                                    className="w-8 h-8 rounded-full border border-white/10 object-cover"
                                  />
                                ) : (
                                  <div className="w-8 h-8 rounded-full bg-neutral-800 border border-white/10 flex items-center justify-center font-bold text-amber-300">
                                    {(user.full_name || user.email)[0].toUpperCase()}
                                  </div>
                                )}
                                <div>
                                  <div className="font-semibold text-white flex items-center gap-2">
                                    <span>{user.full_name || 'Anonymous User'}</span>
                                    {user.role === 'admin' && (
                                      <span className="text-[9px] px-1.5 py-0.2 rounded bg-amber-500/20 text-amber-300 border border-amber-500/40">
                                        ADMIN
                                      </span>
                                    )}
                                    {user.role === 'owner' && (
                                      <span className="text-[9px] px-1.5 py-0.2 rounded bg-purple-500/20 text-purple-300 border border-purple-500/40">
                                        OWNER
                                      </span>
                                    )}
                                  </div>
                                  <div className="text-[11px] text-neutral-400 font-mono">{user.email}</div>
                                </div>
                              </div>
                            </td>

                            {/* Status */}
                            <td className="py-3.5 px-4">
                              {isPending && (
                                <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-[11px] font-semibold bg-amber-500/15 text-amber-300 border border-amber-500/30">
                                  <Clock className="w-3 h-3" />
                                  <span>Pending Review</span>
                                </span>
                              )}
                              {isApproved && (
                                <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-[11px] font-semibold bg-emerald-500/15 text-emerald-300 border border-emerald-500/30">
                                  <CheckCircle2 className="w-3 h-3" />
                                  <span>Approved</span>
                                </span>
                              )}
                              {isRestricted && (
                                <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-[11px] font-semibold bg-rose-500/15 text-rose-300 border border-rose-500/30">
                                  <XCircle className="w-3 h-3" />
                                  <span>Restricted</span>
                                </span>
                              )}
                            </td>

                            {/* Platform */}
                            <td className="py-3.5 px-4">
                              <span className="inline-flex items-center gap-1.5 text-neutral-300 font-medium">
                                {(user.platform || 'macOS').toLowerCase() === 'macos' && <Laptop className="w-3.5 h-3.5 text-neutral-400" />}
                                {(user.platform || '').toLowerCase() === 'android' && <Smartphone className="w-3.5 h-3.5 text-emerald-400" />}
                                {(user.platform || '').toLowerCase() === 'windows' && <Laptop className="w-3.5 h-3.5 text-blue-400" />}
                                {(user.platform || '').toLowerCase() === 'web' && <Globe className="w-3.5 h-3.5 text-amber-400" />}
                                <span>{user.platform || 'macOS'}</span>
                              </span>
                            </td>

                            {/* Joined */}
                            <td className="py-3.5 px-4 font-mono text-[11px] text-neutral-400">
                              {new Date(user.created_at).toLocaleDateString(undefined, {
                                month: 'short',
                                day: 'numeric',
                                hour: '2-digit',
                                minute: '2-digit',
                              })}
                            </td>

                            {/* Quota Remaining */}
                            <td className="py-3.5 px-4 font-mono text-neutral-300">
                              <div className="flex items-center gap-2">
                                <span className="text-amber-400 font-semibold">
                                  {user.wallet?.free_requests_left ?? 0}
                                </span>
                                <span className="text-neutral-400">free requests</span>
                              </div>
                              <div className="text-[10px] text-neutral-400">
                                {user.wallet?.free_transforms_left ?? 0} style polishes
                              </div>
                            </td>

                            {/* Usage Count */}
                            <td className="py-3.5 px-4 font-mono text-[11px] text-neutral-400">
                              <div className="text-white font-medium">
                                {user.wallet?.total_requests_count ?? 0} dictations
                              </div>
                              <div className="text-neutral-400">
                                {user.wallet?.total_audio_seconds_used ?? 0}s audio
                              </div>
                            </td>

                            {/* Action Buttons */}
                            <td className="py-3.5 px-4 text-right">
                              <div className="flex items-center justify-end gap-1.5">
                                {isPending && (
                                  <>
                                    <button
                                      onClick={() => handleApprove(user.id)}
                                      disabled={isActionPending}
                                      className="px-3 py-1.5 rounded-lg bg-emerald-600 hover:bg-emerald-500 text-white font-semibold text-xs transition-colors flex items-center gap-1.5 shadow-sm shadow-emerald-900/40 disabled:opacity-50"
                                    >
                                      <Check className="w-3.5 h-3.5" />
                                      <span>Approve Demo</span>
                                    </button>
                                    <button
                                      onClick={() => handleReject(user.id)}
                                      disabled={isActionPending}
                                      className="px-2.5 py-1.5 rounded-lg bg-rose-500/10 hover:bg-rose-500/20 text-rose-300 text-xs transition-colors disabled:opacity-50"
                                    >
                                      Reject
                                    </button>
                                  </>
                                )}

                                {isApproved && (
                                  <>
                                    <button
                                      onClick={() => setSelectedUserForQuota(user)}
                                      className="px-2.5 py-1.5 rounded-lg bg-amber-500/10 hover:bg-amber-500/20 border border-amber-500/30 text-amber-300 text-xs transition-colors flex items-center gap-1 font-medium"
                                    >
                                      <Plus className="w-3 h-3" />
                                      <span>Quota</span>
                                    </button>
                                    <button
                                      onClick={() => handleReject(user.id)}
                                      disabled={isActionPending}
                                      className="px-2.5 py-1.5 rounded-lg bg-neutral-800 hover:bg-rose-500/10 hover:text-rose-400 text-neutral-400 text-xs transition-colors disabled:opacity-50"
                                    >
                                      Restrict
                                    </button>
                                  </>
                                )}

                                {isRestricted && (
                                  <button
                                    onClick={() => handleApprove(user.id)}
                                    disabled={isActionPending}
                                    className="px-3 py-1.5 rounded-lg bg-neutral-800 hover:bg-emerald-600 hover:text-white text-neutral-300 text-xs transition-colors disabled:opacity-50 flex items-center gap-1"
                                  >
                                    <Check className="w-3 h-3" />
                                    <span>Restore Access</span>
                                  </button>
                                )}
                              </div>
                            </td>
                          </tr>
                        );
                      })
                    )}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        )}

        {/* Tab 2: Audit Logs */}
        {activeTab === 'audit' && (
          <div className="bg-[#12141c] border border-white/10 rounded-2xl overflow-hidden shadow-xl">
            <div className="px-6 py-4 border-b border-white/10 flex items-center justify-between">
              <div>
                <h3 className="text-sm font-bold text-white flex items-center gap-2">
                  <Shield className="w-4 h-4 text-amber-400" />
                  <span>Administrative Audit Trail</span>
                </h3>
                <p className="text-[11px] text-neutral-400">Cryptographically verifiable record of administrator operations</p>
              </div>
              <span className="text-xs text-neutral-400 font-mono">{auditLogs.length} events logged</span>
            </div>

            <div className="overflow-x-auto">
              <table className="w-full text-left text-xs text-neutral-300">
                <thead className="bg-[#151722] text-neutral-400 uppercase tracking-wider text-[10px] font-semibold border-b border-white/10">
                  <tr>
                    <th className="py-3 px-4">Timestamp</th>
                    <th className="py-3 px-4">Action</th>
                    <th className="py-3 px-4">Target User ID</th>
                    <th className="py-3 px-4">Details</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-white/5 font-mono text-[11px]">
                  {auditLogs.length === 0 ? (
                    <tr>
                      <td colSpan={4} className="py-12 text-center text-neutral-400 font-sans">
                        No administrative operations logged yet.
                      </td>
                    </tr>
                  ) : (
                    auditLogs.map(log => (
                      <tr key={log.id} className="hover:bg-white/[0.02]">
                        <td className="py-3 px-4 text-neutral-400 whitespace-nowrap">
                          {new Date(log.created_at).toLocaleString()}
                        </td>
                        <td className="py-3 px-4 whitespace-nowrap">
                          <span className={`px-2 py-0.5 rounded text-[10px] font-semibold ${
                            log.action === 'approve_demo_access'
                              ? 'bg-emerald-500/20 text-emerald-300'
                              : log.action === 'restrict_user'
                              ? 'bg-rose-500/20 text-rose-300'
                              : 'bg-amber-500/20 text-amber-300'
                          }`}>
                            {log.action}
                          </span>
                        </td>
                        <td className="py-3 px-4 text-neutral-300">
                          {log.target_user_id}
                        </td>
                        <td className="py-3 px-4 text-neutral-400 max-w-md truncate">
                          {JSON.stringify(log.details)}
                        </td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </div>
          </div>
        )}
      </main>

      {/* Adjust Quota Modal */}
      {selectedUserForQuota && (
        <div className="fixed inset-0 z-50 bg-black/70 backdrop-blur-sm flex items-center justify-center p-4">
          <div className="bg-[#12141c] border border-white/10 rounded-2xl max-w-md w-full p-6 shadow-2xl space-y-5">
            <div className="flex items-center justify-between pb-3 border-b border-white/10">
              <h3 className="text-base font-bold text-white flex items-center gap-2">
                <Sliders className="w-4 h-4 text-amber-400" />
                <span>Adjust Trial Quota</span>
              </h3>
              <button
                onClick={() => setSelectedUserForQuota(null)}
                className="text-neutral-400 hover:text-white text-sm"
              >
                ✕
              </button>
            </div>

            <div className="space-y-1 text-xs text-neutral-300">
              <p>Target User: <span className="font-semibold text-white">{selectedUserForQuota.full_name || selectedUserForQuota.email}</span></p>
              <p className="font-mono text-neutral-400">{selectedUserForQuota.email}</p>
              <p className="mt-2 text-neutral-400">
                Current Quota: <span className="text-amber-400 font-semibold">{selectedUserForQuota.wallet?.free_requests_left ?? 0}</span> free requests remaining
              </p>
            </div>

            <div>
              <label className="block text-xs font-semibold text-neutral-300 mb-2">
                Additional Requests to Grant:
              </label>
              <div className="grid grid-cols-4 gap-2 mb-3">
                {[10, 25, 50, 100].map(amt => (
                  <button
                    key={amt}
                    type="button"
                    onClick={() => setQuotaToAdd(amt)}
                    className={`py-2 rounded-xl text-xs font-semibold font-mono border transition-all ${
                      quotaToAdd === amt
                        ? 'bg-amber-500/20 text-amber-300 border-amber-500/40'
                        : 'bg-[#181b24] text-neutral-400 border-white/5 hover:text-white'
                    }`}
                  >
                    +{amt}
                  </button>
                ))}
              </div>
              <input
                type="number"
                min={1}
                max={1000}
                value={quotaToAdd}
                onChange={e => setQuotaToAdd(Math.max(1, parseInt(e.target.value) || 1))}
                className="w-full bg-[#181b24] border border-white/10 rounded-xl px-4 py-2.5 text-xs text-white font-mono focus:outline-none focus:border-amber-500/50"
              />
            </div>

            <div className="flex items-center justify-end gap-3 pt-3 border-t border-white/10">
              <button
                type="button"
                onClick={() => setSelectedUserForQuota(null)}
                className="px-4 py-2 rounded-xl text-xs text-neutral-400 hover:text-white"
              >
                Cancel
              </button>
              <button
                type="button"
                onClick={handleAdjustQuotaSubmit}
                disabled={quotaAdjusting}
                className="px-5 py-2 rounded-xl bg-amber-500 hover:bg-amber-400 text-neutral-950 font-bold text-xs transition-colors flex items-center gap-2 disabled:opacity-50"
              >
                {quotaAdjusting ? (
                  <div className="w-3.5 h-3.5 border-2 border-neutral-900 border-t-transparent rounded-full animate-spin" />
                ) : (
                  <Plus className="w-3.5 h-3.5" />
                )}
                <span>Grant +{quotaToAdd} Requests</span>
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
