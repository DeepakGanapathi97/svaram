// web/svaram/app/api/v1/transforms/route.ts
// POST /api/v1/transforms: Re-styles or transforms text across modes, billed via charge_transform

import 'server-only';
import { NextRequest } from 'next/server';
import crypto from 'node:crypto';
import { verifyAuth } from '../../../../lib/server/auth';
import { getRequestId, TimingTracker } from '../../../../lib/server/request';
import { validateSchema, TransformRequestSchema } from '../../../../lib/server/validate';
import { resolveRoute } from '../../../../lib/server/models/router';
import { buildRewritePrompt } from '../../../../lib/server/prompts/build';
import { parseDecisionAndText } from '../../../../lib/server/prompts/smart';
import { callGeminiProvider } from '../../../../lib/server/models/gemini';
import { getDbClient } from '../../../../lib/server/db';
import { AppError, toErrorResponse } from '../../../../lib/server/errors';

export const dynamic = 'force-dynamic';

export async function POST(req: NextRequest) {
  const requestId = getRequestId(req);
  const tracker = new TimingTracker();

  try {
    // 1. Authenticate user via JWT
    tracker.start('auth');
    const authUser = await verifyAuth(req);
    tracker.stop('auth');

    // 2. Parse and validate body
    tracker.start('validate');
    const rawBody = await req.json();
    const body = validateSchema(TransformRequestSchema, rawBody);
    const transformId = req.headers.get('Idempotency-Key') || crypto.randomUUID();
    tracker.stop('validate');

    // 3. Resolve active route and check kill switch
    tracker.start('route');
    const route = await resolveRoute(body.target_mode);
    tracker.stop('route');

    // 4. Build prompt with SEC-08 delimiter injection defenses
    tracker.start('prompt');
    const prompt = buildRewritePrompt({
      modeId: body.target_mode || 'smart',
      presetId: body.style_preset_id,
      customStyle: body.custom_style,
      appName: body.app_context?.name,
      appCategory: body.app_context?.category,
      surroundingText: body.surrounding_text,
      dictionaryTerms: body.dictionary,
      userText: body.text,
    });
    tracker.stop('prompt');

    // 5. Execute model through provider client
    tracker.start('model');
    const modelId =
      route.providerModels.rewrite ||
      route.providerModels.primary ||
      'gemini-3.5-flash-lite';

    const modelResult = await callGeminiProvider({
      modelId,
      systemInstruction: prompt.systemInstruction,
      userPrompt: prompt.userPrompt,
      thinkingLevel: route.generationSettings.minimalThinking ? 'MINIMAL' : undefined,
      temperature: route.generationSettings.temperature ?? 0.2,
      maxOutputTokens: route.generationSettings.maxOutputTokens ?? 2048,
    });
    tracker.stop('model');

    // 6. Parse decision tag and ensure it NEVER leaks into output text
    tracker.start('postprocess');
    const parsed = parseDecisionAndText(
      modelResult.text,
      body.app_context?.name || 'Active App',
      body.text
    );
    tracker.stop('postprocess');

    // 7. Bill transform via service_role SQL function charge_transform
    // Rate: 1 second per 20 output tokens, min 1 second (free on trial balance)
    tracker.start('db_charge');
    const db = getDbClient();
    const outputTokens =
      modelResult.usage.candidatesTokens > 0
        ? modelResult.usage.candidatesTokens
        : Math.max(1, Math.ceil(parsed.text.length / 4));

    const { data: chargeData, error: chargeErr } = await db.rpc('charge_transform', {
      p_user_id: authUser.userId,
      p_transform_id: transformId,
      p_output_tokens: outputTokens,
    });

    if (chargeErr) {
      throw new AppError('INTERNAL', `Transform billing failed: ${chargeErr.message}`);
    }

    const chargeResult = (chargeData as {
      status?: string;
      code?: string;
      seconds_charged?: number;
      remaining_paid?: number;
    }) || {};

    if (chargeResult.status === 'refused') {
      if (chargeResult.code === 'INSUFFICIENT_BALANCE') {
        throw new AppError(
          'INSUFFICIENT_BALANCE',
          'Insufficient balance to transform text. Please top up your wallet.'
        );
      }
      throw new AppError(
        'ACCOUNT_PENDING',
        'Account wallet is inactive or pending approval.'
      );
    }
    tracker.stop('db_charge');

    return Response.json(
      {
        transform_id: transformId,
        text: parsed.text,
        action_tag: parsed.actionTag,
        display_status: parsed.displayStatus,
        seconds_charged: chargeResult.seconds_charged ?? 0,
        remaining_paid_seconds: chargeResult.remaining_paid ?? 0,
        prompt_version: prompt.promptVersion,
      },
      {
        status: 200,
        headers: {
          'Content-Type': 'application/json',
          'X-Request-Id': requestId,
          'Server-Timing': tracker.formatServerTiming(),
        },
      }
    );
  } catch (err: unknown) {
    return toErrorResponse(err, requestId);
  }
}
