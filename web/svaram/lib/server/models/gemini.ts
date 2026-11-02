// web/svaram/lib/server/models/gemini.ts
// Secure Gemini provider client with header-only authentication, keep-alive, and retry policies

import { AppError } from '../errors';
import { getServerEnv } from '../env';

export interface GeminiRequestOptions {
  modelId: string;
  systemInstruction?: string;
  userPrompt?: string;
  audioBase64?: string;
  audioMimeType?: string;
  audioDurationSeconds?: number;
  temperature?: number;
  thinkingLevel?: 'MINIMAL' | 'LOW' | 'OFF';
  maxOutputTokens?: number;
}

export interface GeminiUsageMetadata {
  promptTokens: number;
  candidatesTokens: number;
  totalTokens: number;
  thinkingTokens: number;
}

export interface GeminiCallResult {
  text: string;
  usage: GeminiUsageMetadata;
  durationMs: number;
}

/**
 * Calculates max output tokens based on speech duration:
 * ~8 tokens per second of audio + 256 buffer, capped at 4,096.
 */
export function calculateMaxOutputTokens(audioDurationSeconds?: number): number {
  if (!audioDurationSeconds || audioDurationSeconds <= 0) {
    return 1024;
  }
  const calculated = Math.round(audioDurationSeconds * 8) + 256;
  return Math.max(256, Math.min(4096, calculated));
}

/**
 * Executes a single request to Gemini generateContent with 20s timeout.
 */
async function executeGeminiRequest(
  options: GeminiRequestOptions,
  apiKey: string
): Promise<GeminiCallResult> {
  const startTime = Date.now();
  const maxTokens = options.maxOutputTokens || calculateMaxOutputTokens(options.audioDurationSeconds);

  // Build request parts
  const parts: Array<{ text?: string; inline_data?: { mime_type: string; data: string } }> = [];

  if (options.audioBase64 && options.audioMimeType) {
    parts.push({
      inline_data: {
        mime_type: options.audioMimeType,
        data: options.audioBase64,
      },
    });
  }

  if (options.userPrompt) {
    parts.push({
      text: options.userPrompt,
    });
  }

  const requestBody: Record<string, unknown> = {
    contents: [
      {
        role: 'user',
        parts,
      },
    ],
    generation_config: {
      temperature: options.temperature ?? 0.2,
      max_output_tokens: maxTokens,
    },
  };

  if (options.systemInstruction) {
    requestBody.system_instruction = {
      parts: [{ text: options.systemInstruction }],
    };
  }

  // Minimal thinking configuration if requested
  if (options.thinkingLevel === 'MINIMAL') {
    (requestBody.generation_config as Record<string, unknown>).thinking_config = {
      thinking_budget: 0,
    };
  }

  const endpoint = `https://generativelanguage.googleapis.com/v1beta/models/${encodeURIComponent(
    options.modelId
  )}:generateContent`;

  // 20-second timeout per call
  const controller = new AbortController();
  const timeoutId = setTimeout(() => controller.abort(), 20_000);

  try {
    const res = await fetch(endpoint, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'x-goog-api-key': apiKey, // Key sent strictly in header, NEVER in URL (SEC-06/SEC-11)
      },
      body: JSON.stringify(requestBody),
      signal: controller.signal,
      keepalive: true,
    });

    clearTimeout(timeoutId);

    if (!res.ok) {
      const status = res.status;
      // Do not return upstream error bodies to caller (Information disclosure protection)
      if (status >= 400 && status < 500) {
        if (status === 429) {
          throw new AppError('RATE_LIMITED', 'Upstream provider rate limit reached.');
        }
        throw new AppError('INTERNAL', `Provider rejected request with client error code ${status}.`);
      }
      throw new AppError('ENGINE_UNAVAILABLE', `Provider service error ${status}.`);
    }

    const data = (await res.json()) as {
      candidates?: Array<{
        content?: {
          parts?: Array<{ text?: string }>;
        };
      }>;
      usageMetadata?: {
        promptTokenCount?: number;
        candidatesTokenCount?: number;
        totalTokenCount?: number;
        thinkingTokenCount?: number;
      };
    };

    const durationMs = Date.now() - startTime;
    const candidate = data.candidates?.[0];
    const text = candidate?.content?.parts?.[0]?.text || '';

    const usage: GeminiUsageMetadata = {
      promptTokens: data.usageMetadata?.promptTokenCount || 0,
      candidatesTokens: data.usageMetadata?.candidatesTokenCount || 0,
      totalTokens: data.usageMetadata?.totalTokenCount || 0,
      thinkingTokens: data.usageMetadata?.thinkingTokenCount || 0,
    };

    return {
      text,
      usage,
      durationMs,
    };
  } catch (err: unknown) {
    clearTimeout(timeoutId);
    if (err instanceof AppError) {
      throw err;
    }
    const isAbort = (err as Error)?.name === 'AbortError';
    if (isAbort) {
      throw new AppError('ENGINE_UNAVAILABLE', 'Provider request timed out after 20 seconds.');
    }
    throw new AppError('ENGINE_UNAVAILABLE', 'Connection to recognition engine failed.');
  }
}

/**
 * Calls Gemini provider with automatic 1-time retry on connection errors and 5xx.
 * Never retries 4xx errors (fixes BUG-09).
 */
export async function callGeminiProvider(
  options: GeminiRequestOptions,
  overrideKey?: string
): Promise<GeminiCallResult> {
  const env = getServerEnv();
  const apiKey = overrideKey || env.GEMINI_API_KEY;

  if (!apiKey) {
    throw new AppError('INTERNAL', 'Server configuration missing provider API key.');
  }

  try {
    return await executeGeminiRequest(options, apiKey);
  } catch (firstError: unknown) {
    // Check if error is retryable (5xx or connection error, not 4xx)
    const appErr = firstError as AppError;
    const isRetryable = appErr.code === 'ENGINE_UNAVAILABLE';

    if (!isRetryable) {
      throw firstError;
    }

    // Single retry on transient failure
    try {
      return await executeGeminiRequest(options, apiKey);
    } catch {
      // Return canonical sanitized error
      throw new AppError('ENGINE_UNAVAILABLE', 'Speech recognition engine is temporarily unavailable.');
    }
  }
}
