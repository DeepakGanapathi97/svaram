import 'server-only';
import { getRequestId } from '../../../../../lib/server/request';
import { verifyAuth } from '../../../../../lib/server/auth';
import { getDbClient } from '../../../../../lib/server/db';
import { AppError, toErrorResponse } from '../../../../../lib/server/errors';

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

    // Parse query params
    const { searchParams } = new URL(req.url);
    const rawLimit = parseInt(searchParams.get('limit') || '20', 10);
    const rawOffset = parseInt(searchParams.get('offset') || '0', 10);

    const limit = Math.max(1, Math.min(100, isNaN(rawLimit) ? 20 : rawLimit));
    const offset = Math.max(0, isNaN(rawOffset) ? 0 : rawOffset);

    // Query ledger entries
    const { data: entries, error: entriesError, count } = await supabase
      .from('ledger_entries')
      .select(
        'id, kind, bucket, seconds_delta, amount_paise, trial_balance_after, paid_balance_after, reason, created_at',
        { count: 'exact' }
      )
      .eq('user_id', authUser.userId)
      .order('created_at', { ascending: false })
      .range(offset, offset + limit - 1);

    if (entriesError) {
      throw entriesError;
    }

    const responseBody = {
      entries: entries ?? [],
      pagination: {
        limit,
        offset,
        total: count ?? 0,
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
