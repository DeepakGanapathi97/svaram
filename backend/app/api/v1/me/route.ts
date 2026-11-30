import 'server-only';
import { getRequestId } from '../../../../lib/server/request';
import { verifyAuth } from '../../../../lib/server/auth';
import { getDbClient } from '../../../../lib/server/db';
import { AppError, toErrorResponse } from '../../../../lib/server/errors';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

export async function GET(req: Request): Promise<Response> {
  const requestId = getRequestId(req);

  try {
    const authUser = await verifyAuth(req);
    const supabase = getDbClient();

    // Query profile
    const { data: profile, error: profileError } = await supabase
      .from('profiles')
      .select('id, email, full_name, avatar_url, status, role, referral_code, referred_by, created_at')
      .eq('id', authUser.userId)
      .single();

    if (profileError || !profile) {
      throw new AppError('ACCOUNT_PENDING', 'Profile not found or pending setup');
    }

    // Query wallet
    const { data: wallet } = await supabase
      .from('wallets')
      .select('trial_seconds, paid_seconds, status, trial_expires_at')
      .eq('user_id', authUser.userId)
      .single();

    const trialSeconds = wallet?.trial_seconds ?? 0;
    const paidSeconds = wallet?.paid_seconds ?? 0;
    const totalSeconds = trialSeconds + paidSeconds;
    const isLowBalance = totalSeconds < 1800; // Under 30 minutes

    const responseBody = {
      user_id: profile.id,
      email: profile.email || authUser.email,
      full_name: profile.full_name,
      avatar_url: profile.avatar_url,
      status: profile.status,
      role: profile.role,
      referral_code: profile.referral_code,
      referred_by: profile.referred_by,
      wallet_summary: {
        trial_seconds: trialSeconds,
        paid_seconds: paidSeconds,
        total_seconds: totalSeconds,
        total_minutes: Math.max(0, Math.floor(totalSeconds / 60)),
        is_low_balance: isLowBalance,
        status: wallet?.status ?? 'active',
        trial_expires_at: wallet?.trial_expires_at ?? null,
      },
    };

    return new Response(JSON.stringify(responseBody), {
      status: 200,
      headers: {
        'Content-Type': 'application/json',
        'X-Request-Id': requestId,
        'Cache-Control': 'no-store, max-age=0',
      },
    });
  } catch (err) {
    return toErrorResponse(err, requestId);
  }
}
