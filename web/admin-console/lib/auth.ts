import { User } from '@supabase/supabase-js';
import { createAdminClient } from './supabase/admin';

export const PRIMARY_ADMIN_EMAILS = [
  'ganapathideepak97@gmail.com',
  'deepaksrinivas8@gmail.com',
];

export function isAuthorizedAdminEmail(email?: string | null): boolean {
  if (!email) return false;
  const lower = email.toLowerCase().trim();

  // Primary administrator and owner are always authorized
  if (PRIMARY_ADMIN_EMAILS.includes(lower)) {
    return true;
  }

  const configuredAdmins = (process.env.ADMIN_EMAILS || '')
    .split(',')
    .map(e => e.trim().toLowerCase())
    .filter(Boolean);

  return configuredAdmins.includes(lower);
}

export async function verifyAdminAccess(
  user: User, 
  userClient?: any
): Promise<{ authorized: boolean; reason?: string }> {
  const email = user.email;
  if (!email) {
    return { authorized: false, reason: 'No email associated with account' };
  }

  // 1. Check email authorization list
  if (isAuthorizedAdminEmail(email)) {
    return { authorized: true };
  }

  // 2. Check profile role in database (using user's authenticated client where RLS auth.uid() = id passes)
  try {
    const client = userClient || createAdminClient();
    const { data: profile } = await client
      .from('profiles')
      .select('role')
      .eq('id', user.id)
      .single();

    if (profile && (profile.role === 'admin' || profile.role === 'owner')) {
      return { authorized: true };
    }
  } catch (err) {
    console.error('Error verifying admin role in database:', err);
  }

  return { 
    authorized: false, 
    reason: `Access restricted. ${email} is not in the authorized Svaram administrators list.` 
  };
}
