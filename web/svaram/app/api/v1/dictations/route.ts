// web/svaram/app/api/v1/dictations/route.ts
// POST /api/v1/dictations: Hosted voice-to-text dictations with duration sniffing and ledger billing

import 'server-only';
import { NextRequest } from 'next/server';
import { verifyAuth } from '../../../../lib/server/auth';
import { getRequestId, TimingTracker } from '../../../../lib/server/request';
import { validateSchema, DictationMetaSchema, DictationMeta } from '../../../../lib/server/validate';
import { inspectAudio } from '../../../../lib/server/audio';
import {
  beginDictation,
  reverseDictation,
  completeDictation,
  recordDictationEvent,
} from '../../../../lib/server/billing';
import { resolveRoute, calculateTokenCostMicroUsd } from '../../../../lib/server/models/router';
import {
  buildTranscriptionPrompt,
  buildSinglePassPrompt,
  buildRewritePrompt,
} from '../../../../lib/server/prompts/build';
import { parseDecisionAndText } from '../../../../lib/server/prompts/smart';
import { callGeminiProvider, GeminiUsageMetadata } from '../../../../lib/server/models/gemini';
import { AppError, toErrorResponse } from '../../../../lib/server/errors';

export const dynamic = 'force-dynamic';

const UUID_REGEX = /^[0-9a-f]{8}-[0-9a-f]{4}-[1-5][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/i;

export async function POST(req: NextRequest) {
  const requestId = getRequestId(req);
  const tracker = new TimingTracker();

  // Validate Idempotency-Key
  const dictationId = req.headers.get('Idempotency-Key');
  if (!dictationId || !UUID_REGEX.test(dictationId)) {
    return toErrorResponse(
      new AppError('INVALID_REQUEST', 'Missing or invalid Idempotency-Key header. Must be a valid UUID.'),
      requestId
    );
  }

  try {
    // 1. Verify user JWT
    tracker.start('auth');
    const authUser = await verifyAuth(req);
    tracker.stop('auth');

    // 2. Parse multipart form data
    tracker.start('validate');
    const formData = await req.formData();

    const rawMeta = formData.get('meta');
    let parsedMetaJson: unknown;

    if (rawMeta) {
      try {
        parsedMetaJson =
          typeof rawMeta === 'string'
            ? JSON.parse(rawMeta)
            : JSON.parse(await (rawMeta as Blob).text());
      } catch {
        throw new AppError('INVALID_REQUEST', 'Invalid JSON syntax in meta part.');
      }
    } else {
      // Support native clients submitting individual multipart form fields
      const targetMode = formData.get('target_mode') as string | null;
      const appName = formData.get('app_name') as string | null;
      const appCategory = formData.get('app_category') as string | null;
      const declaredDuration = formData.get('declared_duration_seconds') as string | null;
      const skipPolishing = formData.get('skip_polishing') === 'true';

      parsedMetaJson = {
        mode: skipPolishing ? 'direct' : (targetMode || 'smart'),
        app_context: {
          name: appName || undefined,
          category: appCategory ? appCategory.toLowerCase() : 'other',
        },
        estimated_seconds: declaredDuration ? Math.max(1, Math.round(parseFloat(declaredDuration))) : undefined,
        platform: 'macOS',
        client_version: '1.0.0',
      };
    }

    const meta: DictationMeta = validateSchema(DictationMetaSchema, parsedMetaJson);

    const audioFile = formData.get('audio');
    if (!audioFile || !(audioFile instanceof Blob)) {
      throw new AppError('INVALID_REQUEST', 'Missing audio file part in multipart body.');
    }

    const audioArrayBuffer = await audioFile.arrayBuffer();
    const audioBuffer = Buffer.from(audioArrayBuffer);

    if (audioBuffer.length > 4.5 * 1024 * 1024) {
      throw new AppError('AUDIO_TOO_LONG', 'Audio file exceeds the maximum 4.5 MB request limit.');
    }

    // 3. Audio sniffing and duration calculation (SEC-04)
    const sniffed = inspectAudio(audioBuffer, meta.estimated_seconds);
    tracker.stop('validate');

    // 4. Ledger hold via begin_dictation
    tracker.start('db');
    const beginResult = await beginDictation(authUser.userId, dictationId, sniffed.billedSeconds);
    tracker.stop('db');

    // 5. Model routing and prompt assembly
    tracker.start('route');
    const route = await resolveRoute(meta.mode);
    tracker.stop('route');

    tracker.start('provider');
    const audioBase64 = audioBuffer.toString('base64');
    const audioMimeType = sniffed.mimeType;

    let finalText = '';
    let transcript: string | undefined = undefined;
    let actionTag: string | undefined = undefined;
    let displayStatus: string | undefined = 'Ready';
    let combinedUsage: GeminiUsageMetadata = {
      promptTokens: 0,
      candidatesTokens: 0,
      totalTokens: 0,
      thinkingTokens: 0,
    };
    let modelUsedForCost = 'gemini-3.5-flash-lite';

    try {
      if (route.kind === 'transcription-only' || meta.mode === 'direct') {
        // Direct / transcription-only route
        modelUsedForCost = route.providerModels.primary || route.providerModels.transcribe || 'gemini-3.5-flash-lite';
        const prompt = buildTranscriptionPrompt(meta.dictionary);
        const res = await callGeminiProvider({
          modelId: modelUsedForCost,
          systemInstruction: prompt.systemInstruction,
          userPrompt: prompt.userPrompt,
          audioBase64,
          audioMimeType,
          audioDurationSeconds: sniffed.durationSeconds,
          temperature: 0.0,
          maxOutputTokens: route.generationSettings.maxOutputTokens,
        });

        finalText = res.text.trim();
        actionTag = 'Direct';
        combinedUsage = res.usage;
      } else if (route.kind === 'single-pass') {
        // Single-pass audio-to-text
        modelUsedForCost = route.providerModels.primary || 'gemini-3.5-flash-lite';
        const prompt = buildSinglePassPrompt({
          modeId: meta.mode,
          presetId: meta.style_preset_id,
          customStyle: meta.custom_style,
          appName: meta.app_context?.name,
          appCategory: meta.app_context?.category,
          surroundingText: meta.surrounding_text,
          dictionaryTerms: meta.dictionary,
        });

        const res = await callGeminiProvider({
          modelId: modelUsedForCost,
          systemInstruction: prompt.systemInstruction,
          userPrompt: prompt.userPrompt,
          audioBase64,
          audioMimeType,
          audioDurationSeconds: sniffed.durationSeconds,
          thinkingLevel: route.generationSettings.minimalThinking ? 'MINIMAL' : undefined,
          temperature: route.generationSettings.temperature ?? 0.2,
          maxOutputTokens: route.generationSettings.maxOutputTokens,
        });

        combinedUsage = res.usage;

        if (meta.mode === 'smart' || meta.mode === 'smart_contextual') {
          const parsed = parseDecisionAndText(res.text, meta.app_context?.name, '');
          finalText = parsed.text.trim();
          actionTag = parsed.actionTag;
          displayStatus = parsed.displayStatus;
        } else {
          finalText = res.text.trim();
          actionTag = prompt.actionTag || 'Done';
          displayStatus = `✓ ${meta.app_context?.name || 'Active App'} • ${actionTag}`;
        }
      } else {
        // Two-pass route (transcribe, then rewrite)
        const transModel = route.providerModels.transcribe || route.providerModels.primary || 'gemini-3.5-flash-lite';
        const rewriteModel = route.providerModels.rewrite || route.providerModels.primary || 'gemini-3.5-flash-lite';
        modelUsedForCost = rewriteModel;

        const transPrompt = buildTranscriptionPrompt(meta.dictionary);
        const transRes = await callGeminiProvider({
          modelId: transModel,
          systemInstruction: transPrompt.systemInstruction,
          userPrompt: transPrompt.userPrompt,
          audioBase64,
          audioMimeType,
          audioDurationSeconds: sniffed.durationSeconds,
          temperature: 0.0,
          maxOutputTokens: route.generationSettings.maxOutputTokens,
        });

        transcript = transRes.text.trim();
        if (!transcript) {
          throw new AppError('NO_SPEECH_DETECTED', 'No speech detected in audio recording.');
        }

        const rewritePrompt = buildRewritePrompt({
          modeId: meta.mode,
          presetId: meta.style_preset_id,
          customStyle: meta.custom_style,
          appName: meta.app_context?.name,
          appCategory: meta.app_context?.category,
          surroundingText: meta.surrounding_text,
          dictionaryTerms: meta.dictionary,
          userText: transcript,
        });

        const rewriteRes = await callGeminiProvider({
          modelId: rewriteModel,
          systemInstruction: rewritePrompt.systemInstruction,
          userPrompt: rewritePrompt.userPrompt,
          thinkingLevel: route.generationSettings.minimalThinking ? 'MINIMAL' : undefined,
          temperature: route.generationSettings.temperature ?? 0.2,
          maxOutputTokens: route.generationSettings.maxOutputTokens,
        });

        combinedUsage = {
          promptTokens: transRes.usage.promptTokens + rewriteRes.usage.promptTokens,
          candidatesTokens: transRes.usage.candidatesTokens + rewriteRes.usage.candidatesTokens,
          totalTokens: transRes.usage.totalTokens + rewriteRes.usage.totalTokens,
          thinkingTokens: transRes.usage.thinkingTokens + rewriteRes.usage.thinkingTokens,
        };

        if (meta.mode === 'smart') {
          const parsed = parseDecisionAndText(rewriteRes.text, meta.app_context?.name, transcript);
          finalText = parsed.text.trim();
          actionTag = parsed.actionTag;
          displayStatus = parsed.displayStatus;
        } else {
          finalText = rewriteRes.text.trim();
          actionTag = rewritePrompt.actionTag;
        }
      }

      if (!finalText) {
        throw new AppError('NO_SPEECH_DETECTED', 'No speech detected in audio recording.');
      }
    } catch (providerError: unknown) {
      tracker.stop('provider');

      const isNoSpeech =
        providerError instanceof AppError && providerError.code === 'NO_SPEECH_DETECTED';

      // Reverse ledger usage on failure (SEC-05)
      await reverseDictation(dictationId, isNoSpeech ? 'no_speech_detected' : 'engine_failure');

      // Record telemetry for failure
      await recordDictationEvent({
        id: dictationId,
        user_id: authUser.userId,
        platform: meta.platform,
        client_version: meta.client_version,
        mode: meta.mode,
        route_id: route.routeId,
        prompt_version: route.promptVersion,
        audio_format: sniffed.format,
        audio_bytes: audioBuffer.length,
        server_duration_seconds: sniffed.durationSeconds,
        client_estimated_seconds: meta.estimated_seconds ?? null,
        fraud_flag: sniffed.fraudFlag,
        billed_trial_seconds: 0,
        billed_paid_seconds: 0,
        timings_server: tracker.getStagesObject(),
        status: isNoSpeech ? 'reversed' : 'failed',
        error_code: isNoSpeech ? 'NO_SPEECH_DETECTED' : 'ENGINE_UNAVAILABLE',
      });

      if (isNoSpeech) {
        throw providerError;
      }

      throw new AppError('ENGINE_UNAVAILABLE', 'Speech recognition engine is temporarily unavailable.');
    }
    tracker.stop('provider');

    // 6. Cost calculation and event telemetry
    const audioTokensEst = Math.round(sniffed.durationSeconds * 25);
    const costMicroUsd = await calculateTokenCostMicroUsd(modelUsedForCost, {
      promptTokens: combinedUsage.promptTokens,
      audioTokens: audioTokensEst,
      outputTokens: combinedUsage.candidatesTokens,
    });

    // Record successful event
    await recordDictationEvent({
      id: dictationId,
      user_id: authUser.userId,
      platform: meta.platform,
      client_version: meta.client_version,
      mode: meta.mode,
      route_id: route.routeId,
      prompt_version: route.promptVersion,
      audio_format: sniffed.format,
      audio_bytes: audioBuffer.length,
      server_duration_seconds: sniffed.durationSeconds,
      client_estimated_seconds: meta.estimated_seconds ?? null,
      fraud_flag: sniffed.fraudFlag,
      billed_trial_seconds: beginResult.from_trial ?? 0,
      billed_paid_seconds: beginResult.from_paid ?? 0,
      input_tokens: combinedUsage.promptTokens,
      audio_tokens: audioTokensEst,
      output_tokens: combinedUsage.candidatesTokens,
      thinking_tokens: combinedUsage.thinkingTokens,
      cost_micro_usd: costMicroUsd,
      timings_server: tracker.getStagesObject(),
      status: 'ok',
      error_code: null,
    });

    // Complete dictation ledger entry
    completeDictation(dictationId, {
      tokens: combinedUsage,
      cost_micro_usd: costMicroUsd,
      timings_server: tracker.getStagesObject(),
    }).catch(() => {});

    const remainingSeconds =
      (beginResult.remaining_trial ?? 0) + (beginResult.remaining_paid ?? 0);
    const lowBalance = remainingSeconds < 1800; // under 30 minutes

    return Response.json(
      {
        dictation_id: dictationId,
        text: finalText,
        transcript: transcript,
        action_tag: actionTag,
        display_status: displayStatus,
        billed_seconds: sniffed.billedSeconds,
        remaining_seconds: remainingSeconds,
        low_balance: lowBalance,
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
