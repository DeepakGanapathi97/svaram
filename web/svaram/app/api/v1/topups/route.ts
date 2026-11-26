// web/svaram/app/api/v1/topups/route.ts
// POST /api/v1/topups: Initiates wallet minutes top-up and creates Razorpay Order

import 'server-only';
import { NextRequest } from 'next/server';
import crypto from 'node:crypto';
import { verifyAuth } from '../../../../lib/server/auth';
import { getRequestId } from '../../../../lib/server/request';
import { validateSchema, TopupRequestSchema } from '../../../../lib/server/validate';
import {
  createRazorpayOrder,
  calculateGstPortionPaise,
  calculateSecondsForPaise,
} from '../../../../lib/server/razorpay';
import { getDbClient } from '../../../../lib/server/db';
import { getServerEnv } from '../../../../lib/server/env';
import { AppError, toErrorResponse } from '../../../../lib/server/errors';

export const dynamic = 'force-dynamic';

export async function POST(req: NextRequest) {
  const requestId = getRequestId(req);

  try {
    const authUser = await verifyAuth(req);
    const rawBody = await req.json();
    const body = validateSchema(TopupRequestSchema, rawBody);

    const topupId = crypto.randomUUID();
    const gstPortionPaise = calculateGstPortionPaise(body.amount_paise);
    const secondsToCredit = calculateSecondsForPaise(body.amount_paise);

    // Create upstream Razorpay order with user and topup IDs bound in notes
    const order = await createRazorpayOrder(
      body.amount_paise,
      {
        topup_id: topupId,
        user_id: authUser.userId,
      },
      `rcpt_${topupId.slice(0, 8)}`
    );

    const db = getDbClient();
    const { error: insertError } = await db.from('topups').insert({
      id: topupId,
      user_id: authUser.userId,
      amount_paise: body.amount_paise,
      gst_portion_paise: gstPortionPaise,
      seconds_to_credit: secondsToCredit,
      razorpay_order_id: order.id,
      status: 'created',
      metadata: { receipt: order.receipt },
    });

    if (insertError) {
      throw new AppError('INTERNAL', `Failed to record topup session: ${insertError.message}`);
    }

    const env = getServerEnv();

    return Response.json(
      {
        topup_id: topupId,
        order_id: order.id,
        amount_paise: body.amount_paise,
        seconds_to_credit: secondsToCredit,
        minutes: Math.round(secondsToCredit / 60),
        razorpay_key_id: env.RAZORPAY_KEY_ID || 'rzp_test_mock',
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
