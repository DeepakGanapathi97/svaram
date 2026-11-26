// web/svaram/app/api/v1/dictations/[id]/metrics/route.ts
// POST /api/v1/dictations/{id}/metrics: Client stage timings and insertion outcome beacon

import 'server-only';
import { NextRequest } from 'next/server';
import { verifyAuth } from '../../../../../../lib/server/auth';
import { getRequestId } from '../../../../../../lib/server/request';
import { validateSchema, MetricsRequestSchema } from '../../../../../../lib/server/validate';
import { getDbClient } from '../../../../../../lib/server/db';
import { toErrorResponse } from '../../../../../../lib/server/errors';

export const dynamic = 'force-dynamic';

interface RouteContext {
  params: { id: string } | Promise<{ id: string }>;
}

export async function POST(req: NextRequest, context: RouteContext) {
  const requestId = getRequestId(req);

  try {
    const authUser = await verifyAuth(req);
    const resolvedParams = await Promise.resolve(context.params);
    const dictationId = resolvedParams.id;

    const rawBody = await req.json();
    const body = validateSchema(MetricsRequestSchema, rawBody);

    const db = getDbClient();
    const updateData: Record<string, unknown> = {
      updated_at: new Date().toISOString(),
    };

    if (body.insertion_outcome) {
      updateData.insertion_outcome = body.insertion_outcome;
    }
    if (body.timings || body.client_timings) {
      updateData.timings_client = body.timings || body.client_timings;
    }
    if (body.network || body.network_type) {
      updateData.network_type = body.network || body.network_type;
    }
    if (typeof body.connection_reused === 'boolean') {
      updateData.connection_reused = body.connection_reused;
    }

    await db
      .from('dictation_events')
      .update(updateData)
      .eq('id', dictationId)
      .eq('user_id', authUser.userId);

    return Response.json(
      { ok: true },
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
