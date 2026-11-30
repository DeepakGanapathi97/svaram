// Gemini proxy catch-all. Every request goes through the allowlist, caller check
// and rate limit in lib/server/gemini-proxy.ts; anything else is rejected.

import { handleGeminiProxy } from '@/lib/server/gemini-proxy';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

type Ctx = { params: Promise<{ path?: string[] }> };

async function handle(req: Request, ctx: Ctx) {
  const { path } = await ctx.params;
  return handleGeminiProxy(req, path ?? []);
}

export const GET = handle;
export const HEAD = handle;
export const POST = handle;
