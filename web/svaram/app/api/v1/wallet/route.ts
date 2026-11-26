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

    // Check profile status
    const { data: profile, error: profileError } = await supabase
      .from('profiles')
      .select('status')
      .eq('id', authUser.userId)
      .single();

    if (profileError || !profile) {
      throw new AppError('ACCOUNT_PENDING', 'Account profile pending creation');
    }

    if (profile.status === 'suspended') {
      throw new AppError('ACCOUNT_SUSPENDED');
    }

    if (profile.status === 'pending_approval') {
      throw new AppError('ACCOUNT_PENDING');
    }

    // Query wallet
    const { data: wallet, error: walletError } = await supabase
      .from('wallets')
      .select('trial_seconds, paid_seconds, status, trial_expires_at')
      .eq('user_id', authUser.userId)
      .single();

    if (walletError && walletError.code !== 'PGRST116') {
      throw walletError;
    }

    const trialSeconds = wallet?.trial_seconds ?? 0;
    const paidSeconds = wallet?.paid_seconds ?? 0;
    const totalSeconds = trialSeconds + paidSeconds;
    const isLowBalance = totalSeconds < 1800; // Under 30 minutes

    const trialMinutes = Math.max(0, Math.floor(trialSeconds / 60));
    const paidMinutes = Math.max(0, Math.floor(paidSeconds / 60));
    const totalMinutes = Math.max(0, Math.floor(totalSeconds / 60));
    const paidRupees = Number(Math.max(0, paidSeconds / 60).toFixed(2));

    const responseBody = {
      trial_seconds: trialSeconds,
      trial_expires_at: wallet?.trial_expires_at ?? null,
      paid_seconds: paidSeconds,
      total_seconds: totalSeconds,
      is_low_balance: isLowBalance,
      display: {
        trial_minutes: trialMinutes,
        paid_minutes: paidMinutes,
        total_minutes: totalMinutes,
        paid_rupees: paidRupees,
      },
      status: wallet?.status ?? 'active',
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
