// Legacy alias: POST /stream[?modelId=gemini-3.5-flash-lite]. The desktop client
// calls the catch-all path instead; this route obeys the same guard and model lock.

import { ALLOWED_MODEL, handleGeminiProxy, jsonError } from '@/lib/server/gemini-proxy';
import { proxyDeps } from '@/lib/server/proxy-deps';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

export async function POST(req: Request) {
  const modelId = new URL(req.url).searchParams.get('modelId') ?? ALLOWED_MODEL;
  if (modelId !== ALLOWED_MODEL) {
    return jsonError(403, 'PERMISSION_DENIED', `Model is not allowed. This proxy serves only ${ALLOWED_MODEL}.`);
  }
  return handleGeminiProxy(req, ['models', `${ALLOWED_MODEL}:streamGenerateContent`], proxyDeps(), {
    search: new URLSearchParams({ alt: 'sse' }),
  });
}
