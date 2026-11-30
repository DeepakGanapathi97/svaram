// In-app feedback. The last dictation's text arrives only when the user ticked
// "Include my last dictation"; nothing else carries dictation text.

import 'server-only';
import { z } from 'zod';
import { getRequestId } from '../../../../lib/server/request';
import { requireUser } from '../../../../lib/server/session-user';
import { getDbClient } from '../../../../lib/server/db';
import { AppError, toErrorResponse } from '../../../../lib/server/errors';
import { json } from '../../../../lib/server/release-store';
import { APP_CATEGORIES } from '../../../../lib/server/usage-meter';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

const MAX_PER_DAY = 20;

const feedbackSchema = z.object({
  message: z.string().trim().min(1).max(4000),
  app_version: z.string().max(20).optional(),
  os_version: z.string().max(40).optional(),
  app_category: z.enum(APP_CATEGORIES).optional(),
  error_codes: z.array(z.string().max(64)).max(5).default([]),
  recent_latency_ms: z.array(z.number().int().min(0).max(600_000)).max(10).default([]),
  last_dictation: z.string().max(8000).optional(),
});

export async function POST(req: Request): Promise<Response> {
  const requestId = getRequestId(req);
  try {
    const user = await requireUser(req);
    const parsed = feedbackSchema.safeParse(await req.json().catch(() => null));
    if (!parsed.success) throw new AppError('INVALID_REQUEST', 'Feedback needs a message of up to 4,000 characters.');

    const db = getDbClient();
    const since = new Date(Date.now() - 24 * 3600 * 1000).toISOString();
    const { count } = await db
      .from('feedback')
      .select('id', { count: 'exact', head: true })
      .eq('user_id', user.userId)
      .gte('created_at', since);
    if ((count ?? 0) >= MAX_PER_DAY) throw new AppError('RATE_LIMITED', 'You have sent a lot of feedback today. Try again tomorrow.');

    const f = parsed.data;
    const { data, error } = await db
      .from('feedback')
      .insert({
        user_id: user.userId,
        message: f.message,
        app_version: f.app_version ?? null,
        os_version: f.os_version ?? null,
        app_category: f.app_category ?? null,
        error_codes: f.error_codes,
        recent_latency_ms: f.recent_latency_ms,
        last_dictation: f.last_dictation ?? null,
      })
      .select('id')
      .single();
    if (error) throw error;
    return json({ id: data.id }, 201, requestId);
  } catch (err) {
    return toErrorResponse(err, requestId);
  }
}
