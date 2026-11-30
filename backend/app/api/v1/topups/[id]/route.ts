// web/svaram/app/api/v1/topups/[id]/route.ts
// GET /api/v1/topups/{id}: Top-up status polling for payment-return verification

import 'server-only';
import { NextRequest } from 'next/server';
import { verifyAuth } from '../../../../../lib/server/auth';
import { getRequestId } from '../../../../../lib/server/request';
import { getDbClient } from '../../../../../lib/server/db';
import { AppError, toErrorResponse } from '../../../../../lib/server/errors';

export const dynamic = 'force-dynamic';

interface RouteContext {
  params: { id: string } | Promise<{ id: string }>;
}

export async function GET(req: NextRequest, context: RouteContext) {
  const requestId = getRequestId(req);

  try {
    const authUser = await verifyAuth(req);
    const resolvedParams = await Promise.resolve(context.params);
    const topupId = resolvedParams.id;

    const db = getDbClient();
    const { data: topup, error } = await db
      .from('topups')
      .select('id, user_id, amount_paise, seconds_to_credit, razorpay_order_id, razorpay_payment_id, status, paid_at, created_at')
      .or(`id.eq.${topupId},razorpay_order_id.eq.${topupId}`)
      .eq('user_id', authUser.userId)
      .maybeSingle();

    if (error) {
      throw new AppError('INTERNAL', `Failed to query topup status: ${error.message}`);
    }

    if (!topup) {
      throw new AppError('INVALID_REQUEST', 'Topup session not found.');
    }

    return Response.json(
      {
        topup_id: topup.id,
        order_id: topup.razorpay_order_id,
        status: topup.status,
        amount_paise: topup.amount_paise,
        seconds_to_credit: topup.seconds_to_credit,
        minutes: Math.round(topup.seconds_to_credit / 60),
        paid_at: topup.paid_at,
      },
      {
        status: 200,
        headers: {
          'Content-Type': 'application/json',
          'X-Request-Id': requestId,
        },
      }
    );
  } catch (err: unknown) {
    return toErrorResponse(err, requestId);
  }
}
