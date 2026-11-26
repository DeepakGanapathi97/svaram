// web/svaram/app/api/v1/gemini/models/route.ts
// Verifies remote API key status and lists available models for Svaram clients

import { NextRequest } from 'next/server';

export const runtime = 'edge';
export const dynamic = 'force-dynamic';

export async function GET(req: NextRequest) {
  const apiKey = process.env.GEMINI_API_KEY;
  if (!apiKey) {
    return new Response(
      JSON.stringify({
        error: {
          code: 500,
          message: 'Server GEMINI_API_KEY environment variable is not configured on Vercel.',
          status: 'INTERNAL',
        },
      }),
      {
        status: 500,
        headers: { 'Content-Type': 'application/json' },
      }
    );
  }

  try {
    const targetUrl = 'https://generativelanguage.googleapis.com/v1beta/models?pageSize=100';
    const upstreamRes = await fetch(targetUrl, {
      method: 'GET',
      headers: {
        'x-goog-api-key': apiKey,
        'User-Agent': 'Svaram-Vercel-Proxy/1.0.0',
      },
      signal: req.signal,
    });

    const bodyText = await upstreamRes.text();
    return new Response(bodyText, {
      status: upstreamRes.status,
      headers: {
        'Content-Type': 'application/json',
        'Cache-Control': 'public, max-age=3600',
      },
    });
  } catch (err: unknown) {
    const errorMsg = (err as Error)?.message || 'Failed to verify models with Gemini provider.';
    return new Response(
      JSON.stringify({
        error: {
          code: 502,
          message: errorMsg,
          status: 'BAD_GATEWAY',
        },
      }),
      {
        status: 502,
        headers: { 'Content-Type': 'application/json' },
      }
    );
  }
}

// Lightweight HEAD handler for client socket prewarming (<1ms, 0 quota consumed)
export async function HEAD() {
  return new Response(null, {
    status: 200,
    headers: {
      'Cache-Control': 'no-cache, no-store, must-revalidate',
      'X-Svaram-Prewarm': 'ready',
    },
  });
}
