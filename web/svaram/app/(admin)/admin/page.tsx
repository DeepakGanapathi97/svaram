import { createClient } from '@/lib/supabase/server';
import { verifyAdminAccess } from '@/lib/auth';
import { redirect } from 'next/navigation';
import AdminDashboard from '@/components/AdminDashboard';
import { ShieldAlert, LogOut, Lock } from 'lucide-react';

export const dynamic = 'force-dynamic';

export default async function HomePage() {
  const supabase = createClient();
  const { data: { user } } = await supabase.auth.getUser();

  if (!user) {
    redirect('/login');
  }

  const { authorized, reason } = await verifyAdminAccess(user, supabase);

  // If user is logged in but not an authorized admin
  if (!authorized) {
    return (
      <div className="min-h-screen bg-[#0c0d12] flex flex-col items-center justify-center p-4">
        <div className="w-full max-w-md bg-[#12141c] border border-rose-500/20 rounded-2xl p-8 text-center space-y-6 shadow-2xl">
          <div className="w-14 h-14 rounded-2xl bg-rose-500/10 border border-rose-500/30 text-rose-400 mx-auto flex items-center justify-center">
            <ShieldAlert className="w-7 h-7" />
          </div>

          <div className="space-y-2">
            <h2 className="text-xl font-bold text-white tracking-tight">Access Restricted</h2>
            <p className="text-xs text-neutral-400 leading-relaxed">
              {reason || 'Your account does not have administrator privileges to access the Svaram mission control console.'}
            </p>
          </div>

          <div className="p-3.5 rounded-xl bg-neutral-900/60 border border-white/5 text-left text-xs font-mono space-y-1">
            <div className="text-neutral-500 text-[10px] uppercase font-sans font-semibold">Authenticated Account</div>
            <div className="text-neutral-200">{user.email}</div>
            <div className="text-neutral-500 text-[10px]">ID: {user.id}</div>
          </div>

          <p className="text-[11px] text-neutral-500">
            If you are the owner, add your Google email to <code className="text-amber-400 bg-amber-400/10 px-1 py-0.5 rounded font-mono">ADMIN_EMAILS</code> in your Vercel project environment variables.
          </p>

          <form action="/auth/signout" method="post">
            <a
              href="/login"
              className="inline-flex items-center justify-center gap-2 w-full py-2.5 rounded-xl bg-neutral-800 hover:bg-neutral-700 text-neutral-200 text-xs font-semibold transition-colors"
            >
              <LogOut className="w-3.5 h-3.5" />
              <span>Return to Sign In</span>
            </a>
          </form>
        </div>
      </div>
    );
  }

  return (
    <AdminDashboard
      initialAdminUser={{
        id: user.id,
        email: user.email || '',
        name: user.user_metadata?.full_name || user.user_metadata?.name || user.email?.split('@')[0],
        avatarUrl: user.user_metadata?.avatar_url || user.user_metadata?.picture,
      }}
    />
  );
}
