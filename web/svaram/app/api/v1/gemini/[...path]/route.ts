// web/svaram/app/api/v1/gemini/[...path]/route.ts
// Catch-all transparent streaming proxy for Gemini endpoints on Vercel
// Injects process.env.GEMINI_API_KEY server-side so client installations require no local API key

import { NextRequest } from 'next/server';

export const runtime = 'edge';
export const dynamic = 'force-dynamic';

async function handleProxy(req: NextRequest, { params }: { params: { path: string[] } }) {
  const apiKey = req.headers.get('x-goog-api-key') || process.env.GEMINI_API_KEY;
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

  const subPath = (params.path || []).join('/');
  // Strip redundant v1beta if client included it
  const cleanPath = subPath.startsWith('v1beta/') ? subPath.substring(7) : subPath;

  // Clean query string: remove Next.js internal route parameter 'path' and any duplicate 'key' parameter
  const urlObj = new URL(req.url);
  const searchParams = new URLSearchParams(urlObj.search);
  searchParams.delete('path');
  searchParams.delete('key');
  const queryString = searchParams.toString() ? `?${searchParams.toString()}` : '';

  const targetUrl = `https://generativelanguage.googleapis.com/v1beta/${cleanPath}${queryString}`;

  const method = req.method;
  const headers = new Headers();
  headers.set('x-goog-api-key', apiKey);
  headers.set('User-Agent', 'Svaram-Vercel-Proxy/1.0.0');

  if (req.headers.has('content-type')) {
    headers.set('content-type', req.headers.get('content-type')!);
  }
  if (req.headers.has('accept')) {
    headers.set('accept', req.headers.get('accept')!);
  }

  try {
    let body: BodyInit | null = null;
    if (method !== 'GET' && method !== 'HEAD') {
      body = await req.text();
    }

    const upstreamRes = await fetch(targetUrl, {
      method,
      headers,
      body,
      signal: req.signal,
    });

    const isSSE = (upstreamRes.headers.get('content-type') || '').includes('text/event-stream');
    const responseHeaders = new Headers();

    if (isSSE) {
      responseHeaders.set('Content-Type', 'text/event-stream; charset=utf-8');
      responseHeaders.set('Cache-Control', 'no-cache, no-transform');
      responseHeaders.set('X-Accel-Buffering', 'no');
    } else {
      const contentType = upstreamRes.headers.get('content-type');
      if (contentType) {
        responseHeaders.set('Content-Type', contentType);
      }
    }

    return new Response(upstreamRes.body, {
      status: upstreamRes.status,
      statusText: upstreamRes.statusText,
      headers: responseHeaders,
    });
  } catch (err: unknown) {
    const errorMsg = (err as Error)?.message || 'Failed to proxy request to Google Gemini API.';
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

export async function GET(req: NextRequest, ctx: { params: { path: string[] } }) {
  return handleProxy(req, ctx);
}

export async function POST(req: NextRequest, ctx: { params: { path: string[] } }) {
  return handleProxy(req, ctx);
}

export async function HEAD(req: NextRequest, ctx: { params: { path: string[] } }) {
  return handleProxy(req, ctx);
}
