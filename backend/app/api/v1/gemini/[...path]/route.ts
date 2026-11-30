// Gemini proxy catch-all. Every request goes through the allowlist, caller check
// and rate limit in lib/server/gemini-proxy.ts; anything else is rejected.

import { handleGeminiProxy } from '@/lib/server/gemini-proxy';

export const runtime = 'edge';
export const dynamic = 'force-dynamic';

type Ctx = { params: { path?: string[] } };

export async function GET(req: Request, { params }: Ctx) {
  return handleGeminiProxy(req, params.path ?? []);
}

export async function HEAD(req: Request, { params }: Ctx) {
  return handleGeminiProxy(req, params.path ?? []);
}

export async function POST(req: Request, { params }: Ctx) {
  return handleGeminiProxy(req, params.path ?? []);
}
