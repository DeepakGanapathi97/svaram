import { createClient } from '@/lib/supabase/server';
import { createAdminClient } from '@/lib/supabase/admin';
import { verifyAdminAccess } from '@/lib/auth';
import { NextResponse } from 'next/server';

export async function GET() {
  try {
    const supabase = await createClient();
    const { data: { user }, error: authError } = await supabase.auth.getUser();

    if (authError || !user) {
      return NextResponse.json({ error: 'Unauthorized: No active session' }, { status: 401 });
    }

    const { authorized, reason } = await verifyAdminAccess(user, supabase);
    if (!authorized) {
      return NextResponse.json({ error: reason || 'Forbidden: Admin access required' }, { status: 403 });
    }

    const adminClient = createAdminClient();

    // 1. Fetch all profiles
    const { data: profiles, error: profilesError } = await adminClient
      .from('profiles')
      .select('*')
      .order('created_at', { ascending: false });

    if (profilesError) {
      return NextResponse.json({ error: profilesError.message }, { status: 500 });
    }

    // 2. Fetch all wallets
    const { data: wallets, error: walletsError } = await adminClient
      .from('wallets')
      .select('*');

    if (walletsError) {
      return NextResponse.json({ error: walletsError.message }, { status: 500 });
    }

    const walletMap = new Map((wallets || []).map(w => [w.user_id, w]));

    const enrichedUsers = (profiles || []).map(profile => ({
      ...profile,
      wallet: walletMap.get(profile.id) || null,
    }));

    return NextResponse.json({ users: enrichedUsers });
  } catch (err: any) {
    return NextResponse.json({ error: err.message || 'Internal server error' }, { status: 500 });
  }
}
