// web/svaram/app/api/v1/gemini/health/route.ts
// Ultra-fast connection prewarm & health check endpoint for Svaram clients

import { NextRequest } from 'next/server';

export const runtime = 'edge';
export const dynamic = 'force-dynamic';

export async function GET(req: NextRequest) {
  return new Response(
    JSON.stringify({
      status: 'ok',
      service: 'svaram-gemini-proxy',
      model: 'gemini-3.5-flash-lite',
      timestamp: new Date().toISOString(),
    }),
    {
      status: 200,
      headers: {
        'Content-Type': 'application/json',
        'Cache-Control': 'no-cache, no-store, must-revalidate',
      },
    }
  );
}

export async function HEAD(req: NextRequest) {
  return new Response(null, {
    status: 200,
    headers: {
      'Cache-Control': 'no-cache, no-store, must-revalidate',
      'X-Svaram-Prewarm': 'ready',
    },
  });
}
