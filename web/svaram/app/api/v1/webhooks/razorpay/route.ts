// web/svaram/app/api/v1/webhooks/razorpay/route.ts
// POST /api/v1/webhooks/razorpay: HMAC-verified payment webhook with strict idempotency (SEC-07)

import 'server-only';
import { NextRequest } from 'next/server';
import { verifyRazorpayWebhookSignature } from '../../../../../lib/server/razorpay';
import { getDbClient } from '../../../../../lib/server/db';
import { getServerEnv } from '../../../../../lib/server/env';

export const dynamic = 'force-dynamic';

export async function POST(req: NextRequest) {
  const signature = req.headers.get('x-razorpay-signature');
  const rawBody = await req.text();

  const env = getServerEnv();
  const isProduction = process.env.NODE_ENV === 'production';

  // 1. Signature Verification (SEC-07)
  const isValid = verifyRazorpayWebhookSignature(rawBody, signature);
  if (!isValid) {
    // In production, signature is mandatory and strictly enforced
    if (isProduction || env.RAZORPAY_WEBHOOK_SECRET) {
      return Response.json(
        { error: 'Invalid webhook signature' },
        { status: 400, headers: { 'Content-Type': 'application/json' } }
      );
    }
  }

  let eventPayload: {
    event?: string;
    payload?: {
      payment?: {
        entity?: {
          id?: string;
          order_id?: string;
          amount?: number;
          status?: string;
          email?: string;
        };
      };
      refund?: {
        entity?: {
          id?: string;
          payment_id?: string;
          amount?: number;
          status?: string;
        };
      };
    };
  };

  try {
    eventPayload = JSON.parse(rawBody);
  } catch {
    return Response.json(
      { error: 'Invalid JSON body' },
      { status: 400, headers: { 'Content-Type': 'application/json' } }
    );
  }

  const eventName = eventPayload.event;
  const db = getDbClient();

  try {
    // 2. Handle payment.captured -> Call credit_topup
    if (eventName === 'payment.captured') {
      const payment = eventPayload.payload?.payment?.entity;
      const orderId = payment?.order_id;
      const paymentId = payment?.id;
      const amountPaise = payment?.amount;

      // SEC-07: Never match payments by email! Top-ups MUST be matched strictly by order_id
      if (!orderId || !paymentId || !amountPaise) {
        // Record orphan/unknown event and ignore
        await db.from('admin_audit_logs').insert({
          action: 'webhook_orphan_payment_ignored',
          details: { paymentId, orderId, email: payment?.email },
        });

        return Response.json({ received: true, ignored: true, reason: 'missing_order_id' });
      }

      // Execute SQL function credit_topup (handles wallet credit, referral reward, and idempotency)
      const { data: creditResult, error: creditError } = await db.rpc('credit_topup', {
        p_order_id: orderId,
        p_payment_id: paymentId,
        p_amount_paise: amountPaise,
      });

      if (creditError) {
        console.error('[Razorpay Webhook] credit_topup RPC failed:', creditError.message);
        return Response.json({ error: creditError.message }, { status: 500 });
      }

      return Response.json({ received: true, result: creditResult });
    }

    // 3. Handle payment.failed -> Mark topup status as failed
    if (eventName === 'payment.failed') {
      const payment = eventPayload.payload?.payment?.entity;
      const orderId = payment?.order_id;

      if (orderId) {
        await db
          .from('topups')
          .update({
            status: 'failed',
            updated_at: new Date().toISOString(),
          })
          .eq('razorpay_order_id', orderId)
          .eq('status', 'created');
      }

      return Response.json({ received: true, status: 'failed_recorded' });
    }

    // 4. Handle refund.processed -> Call refund_topup
    if (eventName === 'refund.processed') {
      const refund = eventPayload.payload?.refund?.entity;
      const paymentId = refund?.payment_id;
      const refundId = refund?.id;
      const amountPaise = refund?.amount;

      if (paymentId && refundId && amountPaise) {
        const { data: refundResult, error: refundError } = await db.rpc('refund_topup', {
          p_payment_id: paymentId,
          p_refund_id: refundId,
          p_amount_paise: amountPaise,
        });

        if (refundError) {
          console.error('[Razorpay Webhook] refund_topup RPC failed:', refundError.message);
          return Response.json({ error: refundError.message }, { status: 500 });
        }

        return Response.json({ received: true, result: refundResult });
      }
    }

    // All other webhook events ignored safely
    return Response.json({ received: true, ignored: true });
  } catch (err: unknown) {
    console.error('[Razorpay Webhook Handler Error]:', err);
    return Response.json({ error: 'Internal handler failure' }, { status: 500 });
  }
}
