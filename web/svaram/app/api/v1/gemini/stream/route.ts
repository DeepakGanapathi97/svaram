// web/svaram/app/api/v1/gemini/stream/route.ts
// Secure streaming Gemini proxy for Svaram macOS & desktop clients
// Injects process.env.GEMINI_API_KEY server-side and streams SSE chunks without client-side key exposure

import { NextRequest } from 'next/server';

export const runtime = 'edge';
export const dynamic = 'force-dynamic';

export async function POST(req: NextRequest) {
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

  // Model ID resolution from query or default to locked model
  const searchParams = req.nextUrl.searchParams;
  const modelId = searchParams.get('modelId') || 'gemini-3.5-flash-lite';
  const encodedModel = encodeURIComponent(modelId);

  const targetUrl = `https://generativelanguage.googleapis.com/v1beta/models/${encodedModel}:streamGenerateContent?alt=sse`;

  try {
    const rawBody = await req.text();

    const upstreamRes = await fetch(targetUrl, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'Accept': 'text/event-stream',
        'x-goog-api-key': apiKey,
        'User-Agent': 'Svaram-Vercel-Proxy/1.0.0',
      },
      body: rawBody,
      signal: req.signal,
    });

    const isSSE = (upstreamRes.headers.get('content-type') || '').includes('text/event-stream');

    const responseHeaders = new Headers();
    if (isSSE) {
      responseHeaders.set('Content-Type', 'text/event-stream; charset=utf-8');
      responseHeaders.set('Cache-Control', 'no-cache, no-transform');
      responseHeaders.set('X-Accel-Buffering', 'no');
    } else {
      responseHeaders.set(
        'Content-Type',
        upstreamRes.headers.get('content-type') || 'application/json'
      );
    }

    return new Response(upstreamRes.body, {
      status: upstreamRes.status,
      statusText: upstreamRes.statusText,
      headers: responseHeaders,
    });
  } catch (err: unknown) {
    const errorMsg = (err as Error)?.message || 'Failed to proxy request to Gemini.';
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
