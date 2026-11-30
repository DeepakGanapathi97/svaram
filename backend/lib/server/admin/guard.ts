import 'server-only';
import { notFound, redirect } from 'next/navigation';
import { createClient } from '../../../lib/supabase/server';
import { getServerEnv } from '../env';
import { getDbClient } from '../db';

export interface AdminSession {
  adminId: string;
  email: string;
}

export function isConfiguredAdminEmail(email?: string | null): boolean {
  if (!email) return false;
  const env = getServerEnv();
  const lower = email.toLowerCase().trim();

  const configured = (env.ADMIN_EMAILS || '')
    .split(',')
    .map((e) => e.trim().toLowerCase())
    .filter(Boolean);

  return configured.includes(lower);
}

/**
 * Server guard for all /admin pages, layouts, and server actions.
 * If user is unauthenticated, redirects to /login?next=/admin.
 * If user is authenticated but not an admin, triggers notFound() (404)
 * so attackers cannot distinguish between nonexistent paths and admin paths.
 */
export async function requireAdminSession(): Promise<AdminSession> {
  const supabase = await createClient();
  const {
    data: { user },
  } = await supabase.auth.getUser();

  if (!user || !user.email) {
    redirect('/login?next=/admin');
  }

  // 1. Check ADMIN_EMAILS environment variable
  const emailAllowed = isConfiguredAdminEmail(user.email);

  // 2. Check profile role in database
  let roleAllowed = false;
  try {
    const db = getDbClient();
    const { data: profile } = await db
      .from('profiles')
      .select('role')
      .eq('id', user.id)
      .single();

    if (profile && (profile.role === 'admin' || profile.role === 'owner')) {
      roleAllowed = true;
    }
  } catch {
    // Ignore db check error
  }

  if (!emailAllowed && !roleAllowed) {
    // Non-admin signed-in user: return 404
    notFound();
  }

  return {
    adminId: user.id,
    email: user.email,
  };
}

/**
 * Guard for server actions and mutations.
 * Enforces Origin header check against site URL (CSRF defense) and admin credentials.
 */
export async function assertAdminAction(originHeader?: string | null): Promise<AdminSession> {
  if (originHeader) {
    try {
      const allowedOrigins = [
        'https://svaram.app',
        'https://svaram-admin-console.vercel.app',
        ...(getServerEnv().APP_BASE_URL ? [new URL(getServerEnv().APP_BASE_URL!).origin] : []),
        'http://localhost:3000',
        'http://127.0.0.1:3000',
      ];
      const parsed = new URL(originHeader);
      if (!allowedOrigins.includes(parsed.origin)) {
        notFound();
      }
    } catch {
      notFound();
    }
  }

  return await requireAdminSession();
}
