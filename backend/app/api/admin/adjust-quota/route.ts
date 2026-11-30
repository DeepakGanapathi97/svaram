import { createClient } from '@/lib/supabase/server';
import { createAdminClient } from '@/lib/supabase/admin';
import { verifyAdminAccess } from '@/lib/auth';
import { NextResponse } from 'next/server';

export async function POST(request: Request) {
  try {
    const supabase = await createClient();
    const { data: { user }, error: authError } = await supabase.auth.getUser();

    if (authError || !user) {
      return NextResponse.json({ error: 'Unauthorized' }, { status: 401 });
    }

    const { authorized, reason } = await verifyAdminAccess(user, supabase);
    if (!authorized) {
      return NextResponse.json({ error: reason || 'Forbidden' }, { status: 403 });
    }

    const body = await request.json();
    const { targetUserId, additionalRequests = 10 } = body;

    if (!targetUserId) {
      return NextResponse.json({ error: 'Missing targetUserId' }, { status: 400 });
    }

    const adminClient = createAdminClient();

    // Call stored procedure admin_adjust_quota
    const { data, error } = await adminClient.rpc('admin_adjust_quota', {
      p_admin_id: user.id,
      p_target_user_id: targetUserId,
      p_additional_requests: additionalRequests,
    });

    if (error) {
      return NextResponse.json({ error: error.message }, { status: 500 });
    }

    return NextResponse.json({ success: true, data });
  } catch (err: any) {
    return NextResponse.json({ error: err.message || 'Internal server error' }, { status: 500 });
  }
}
