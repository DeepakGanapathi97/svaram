// POST /api/v1/compose: the app sends the dictation (or text) with its parameters; Svaram Cloud
// builds the prompt and streams Gemini's SSE back. Same sign-in check, limits and metering as
// the Gemini proxy.

import { handleGeminiProxy } from '@/lib/server/gemini-proxy';
import { proxyDeps } from '@/lib/server/proxy-deps';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';
export const maxDuration = 120;

export async function POST(req: Request) {
  return handleGeminiProxy(req, [], proxyDeps(), { compose: true });
}
