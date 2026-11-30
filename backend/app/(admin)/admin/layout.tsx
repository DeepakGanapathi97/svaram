import React from 'react';
import Link from 'next/link';
import { requireAdminSession } from '@/lib/server/admin/guard';
import {
  LayoutDashboard,
  Users,
  Coins,
  Activity,
  GitFork,
  TrendingUp,
  FileText,
  LogOut,
  ExternalLink,
} from 'lucide-react';

export const dynamic = 'force-dynamic';

export default async function AdminLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  const session = await requireAdminSession();

  const navItems = [
    { name: 'Overview', href: '/admin', icon: LayoutDashboard },
    { name: 'Users', href: '/admin/users', icon: Users },
    { name: 'Economics', href: '/admin/economics', icon: Coins },
    { name: 'Reliability', href: '/admin/reliability', icon: Activity },
    { name: 'Routing & Flags', href: '/admin/routing', icon: GitFork },
    { name: 'Growth', href: '/admin/growth', icon: TrendingUp },
    { name: 'Audit Log', href: '/admin/audit', icon: FileText },
  ];

  return (
    <div className="min-h-screen bg-neutral-950 text-neutral-100 flex flex-col md:flex-row">
      {/* Sidebar */}
      <aside className="w-full md:w-64 bg-neutral-900 border-r border-neutral-800 p-6 flex flex-col justify-between shrink-0">
        <div>
          {/* Brand Lockup */}
          <div className="flex items-center gap-3 mb-8">
            <div className="w-9 h-9 bg-amber-500/10 border border-amber-500/20 text-amber-400 rounded-xl flex items-center justify-center font-serif text-lg font-bold">
              S
            </div>
            <div>
              <div className="text-sm font-semibold tracking-tight text-white">Svaram</div>
              <div className="text-[10px] uppercase tracking-wider text-amber-400 font-mono">
                Mission Control
              </div>
            </div>
          </div>

          {/* Navigation */}
          <nav className="space-y-1">
            {navItems.map((item) => {
              const Icon = item.icon;
              return (
                <Link
                  key={item.href}
                  href={item.href}
                  className="flex items-center gap-3 px-3.5 py-2.5 rounded-xl text-xs font-medium text-neutral-300 hover:text-white hover:bg-neutral-800/60 transition-colors"
                >
                  <Icon className="w-4 h-4 text-neutral-400" />
                  <span>{item.name}</span>
                </Link>
              );
            })}
          </nav>
        </div>

        {/* User Session & Sign Out */}
        <div className="pt-6 border-t border-neutral-800 space-y-4">
          <div className="px-1">
            <div className="text-[10px] uppercase font-mono text-neutral-500">Logged in as</div>
            <div className="text-xs text-neutral-300 font-medium truncate mt-0.5" title={session.email}>
              {session.email}
            </div>
          </div>

          <div className="flex items-center justify-between text-xs pt-1">
            <Link
              href="/"
              target="_blank"
              className="text-neutral-400 hover:text-neutral-200 flex items-center gap-1.5 transition-colors"
            >
              <span>svaram.app</span>
              <ExternalLink className="w-3 h-3" />
            </Link>

            <form action="/auth/callback" method="GET">
              <button
                type="submit"
                className="text-rose-400 hover:text-rose-300 flex items-center gap-1.5 transition-colors text-xs"
              >
                <LogOut className="w-3 h-3" />
                <span>Sign out</span>
              </button>
            </form>
          </div>
        </div>
      </aside>

      {/* Main Content Area */}
      <main className="flex-1 overflow-y-auto p-6 md:p-10 bg-neutral-950">
        {children}
      </main>
    </div>
  );
}
