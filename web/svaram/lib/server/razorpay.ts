// web/svaram/lib/server/razorpay.ts
// Razorpay Orders API, webhook signature verification (SEC-07), and pricing calculation

import 'server-only';
import crypto from 'node:crypto';
import { getServerEnv } from './env';
import { AppError } from './errors';

export interface RazorpayOrderResult {
  id: string;
  amount: number;
  currency: string;
  status: string;
  receipt?: string;
  notes?: Record<string, string>;
}

/**
 * Calculates GST portion in paise: 18/118 of the total GST-inclusive amount.
 */
export function calculateGstPortionPaise(amountPaise: number): number {
  return Math.round((amountPaise * 18) / 118);
}

/**
 * Calculates paid seconds for a given amount in paise:
 * Standard: ₹1 (100 paise) = 60 seconds of dictation.
 */
export function calculateSecondsForPaise(amountPaise: number, secondsPerRupee: number = 60): number {
  return Math.round((amountPaise / 100) * secondsPerRupee);
}

/**
 * Verifies Razorpay Webhook HMAC SHA-256 signature using timing-safe comparison.
 */
export function verifyRazorpayWebhookSignature(
  rawBody: string,
  signature: string | null | undefined,
  secretOverride?: string
): boolean {
  if (!signature || !rawBody) {
    return false;
  }

  const secret = secretOverride || getServerEnv().RAZORPAY_WEBHOOK_SECRET;

  if (!secret) {
    // If webhook secret is not set, reject in production
    if (process.env.NODE_ENV === 'production') {
      return false;
    }
    // Allow local mock tests if test secret provided
    return false;
  }

  const expectedSignature = crypto
    .createHmac('sha256', secret)
    .update(rawBody)
    .digest('hex');

  if (signature.length !== expectedSignature.length) {
    return false;
  }

  return crypto.timingSafeEqual(
    Buffer.from(signature, 'utf8'),
    Buffer.from(expectedSignature, 'utf8')
  );
}

/**
 * Creates an order in Razorpay Orders API carrying user and topup IDs in notes.
 */
export async function createRazorpayOrder(
  amountPaise: number,
  notes: Record<string, string>,
  receipt?: string
): Promise<RazorpayOrderResult> {
  const env = getServerEnv();
  const keyId = env.RAZORPAY_KEY_ID;
  const keySecret = env.RAZORPAY_KEY_SECRET;

  // In test environments or when keys are not configured, simulate order creation
  if (!keyId || !keySecret) {
    if (process.env.NODE_ENV === 'production') {
      throw new AppError('INTERNAL', 'Payment gateway configuration is missing.');
    }

    // Mock order for local test mode
    return {
      id: `order_mock_${Date.now()}_${Math.random().toString(36).substring(2, 7)}`,
      amount: amountPaise,
      currency: 'INR',
      status: 'created',
      receipt: receipt || `rcpt_${Date.now()}`,
      notes,
    };
  }

  const authHeader = `Basic ${Buffer.from(`${keyId}:${keySecret}`).toString('base64')}`;

  const response = await fetch('https://api.razorpay.com/v1/orders', {
    method: 'POST',
    headers: {
      Authorization: authHeader,
      'Content-Type': 'application/json',
    },
    body: JSON.stringify({
      amount: amountPaise,
      currency: 'INR',
      receipt: receipt || `rcpt_${Date.now()}`,
      notes,
    }),
  });

  if (!response.ok) {
    const errorBody = await response.text();
    throw new AppError('INTERNAL', `Failed to create payment order with upstream gateway: ${errorBody}`);
  }

  const data = (await response.json()) as RazorpayOrderResult;
  return data;
}
