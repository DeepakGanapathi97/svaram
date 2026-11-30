// GET /models?pageSize=N lists models; HEAD is the client's connection prewarm.
// This static route wins over the catch-all, so it shares the same guard.

import { handleGeminiProxy } from '@/lib/server/gemini-proxy';
import { proxyDeps } from '@/lib/server/proxy-deps';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

export async function GET(req: Request) {
  return handleGeminiProxy(req, ['models'], proxyDeps());
}

export async function HEAD(req: Request) {
  return handleGeminiProxy(req, ['models'], proxyDeps());
}
