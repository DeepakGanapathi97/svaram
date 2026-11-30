// Locked-down Gemini proxy shared by every route under app/api/v1/gemini.
//
// The proxy accepts exactly the calls the Svaram desktop client makes:
//   GET | HEAD /models?pageSize=N
//   POST       /models/gemini-3.5-flash-lite:streamGenerateContent?alt=sse
// Upstream URLs are built from constants, never from client input.
//
// Caller check: a request that brings its own `x-goog-api-key` uses that key and
// skips the client-key check. Otherwise, when SVARAM_CLIENT_KEY is set, the
// request must send a matching `X-Svaram-Client-Key` header. When it is unset the
// server key is used without a caller check, so older app builds keep working.
//
// This module uses only Web-standard APIs and has no imports, so tests can load
// it directly with `node --test`.

export const ALLOWED_MODEL = 'gemini-3.5-flash-lite';
export const UPSTREAM_BASE = 'https://generativelanguage.googleapis.com/v1beta';
export const MAX_BODY_BYTES = 8 * 1024 * 1024;
export const MAX_PAGE_SIZE = 1000;
export const RATE_LIMIT_WINDOW_MS = 60_000;
export const RATE_LIMIT_MAX_REQUESTS = 60;
const RATE_LIMIT_MAX_TRACKED_IPS = 10_000;
const UPSTREAM_USER_AGENT = 'Svaram-Vercel-Proxy/1.1.0';

// Query keys the client never needs: `path` is injected by the Next.js catch-all,
// `key` is dropped so a key in the URL is never forwarded or logged upstream.
const IGNORED_QUERY_KEYS = new Set(['path', 'key']);

export type ProxyEnv = {
  GEMINI_API_KEY?: string;
  SVARAM_CLIENT_KEY?: string;
};

// One line per request for Vercel logs. Never holds keys, IPs, or request bodies.
export type ProxyLogEntry = {
  event: 'gemini_proxy';
  route: 'models' | 'prewarm' | 'stream' | 'rejected';
  method: string;
  status: number;
  ms: number;
  own_key: boolean;
};

export type ProxyDeps = {
  env: ProxyEnv;
  fetch: typeof fetch;
  now: () => number;
  limiter: FixedWindowRateLimiter;
  log?: (entry: ProxyLogEntry) => void;
};

export type ProxyOptions = {
  // Replaces the request's query string, for legacy alias routes.
  search?: URLSearchParams;
};

type Target =
  | { kind: 'models'; method: 'GET' | 'HEAD'; url: string }
  | { kind: 'stream'; url: string };

export function jsonError(
  code: number,
  status: string,
  message: string,
  extraHeaders: Record<string, string> = {}
): Response {
  return new Response(JSON.stringify({ error: { code, message, status } }), {
    status: code,
    headers: {
      'Content-Type': 'application/json',
      'Cache-Control': 'no-store',
      ...extraHeaders,
    },
  });
}

export class FixedWindowRateLimiter {
  private readonly windowMs: number;
  private readonly maxRequests: number;
  private readonly buckets = new Map<string, { count: number; resetAt: number }>();

  constructor(windowMs = RATE_LIMIT_WINDOW_MS, maxRequests = RATE_LIMIT_MAX_REQUESTS) {
    this.windowMs = windowMs;
    this.maxRequests = maxRequests;
  }

  get limit(): number {
    return this.maxRequests;
  }

  check(id: string, now: number): { allowed: boolean; remaining: number; resetAt: number } {
    let bucket = this.buckets.get(id);
    if (!bucket || bucket.resetAt <= now) {
      if (this.buckets.size >= RATE_LIMIT_MAX_TRACKED_IPS) this.prune(now);
      bucket = { count: 0, resetAt: now + this.windowMs };
      this.buckets.set(id, bucket);
    }
    bucket.count += 1;
    const allowed = bucket.count <= this.maxRequests;
    return { allowed, remaining: Math.max(0, this.maxRequests - bucket.count), resetAt: bucket.resetAt };
  }

  private prune(now: number) {
    this.buckets.forEach((bucket, id) => {
      if (bucket.resetAt <= now) this.buckets.delete(id);
    });
    if (this.buckets.size >= RATE_LIMIT_MAX_TRACKED_IPS) this.buckets.clear();
  }
}

// One limiter per function instance. Instances are not shared, so the limit is
// best-effort; a Vercel Firewall rule is the global backstop.
const sharedLimiter = new FixedWindowRateLimiter();

export function defaultDeps(): ProxyDeps {
  return {
    env: {
      GEMINI_API_KEY: process.env.GEMINI_API_KEY,
      SVARAM_CLIENT_KEY: process.env.SVARAM_CLIENT_KEY,
    },
    fetch: (input, init) => fetch(input, init),
    now: () => Date.now(),
    limiter: sharedLimiter,
    log: (entry) => console.log(JSON.stringify(entry)),
  };
}

export function clientIp(req: Request): string {
  const realIp = req.headers.get('x-real-ip')?.trim();
  if (realIp) return realIp;
  const forwarded = req.headers.get('x-forwarded-for')?.split(',')[0]?.trim();
  return forwarded || 'unknown';
}

// Compares SHA-256 digests so the comparison time does not depend on where the
// strings first differ or on their lengths.
export async function constantTimeEqual(a: string, b: string): Promise<boolean> {
  const encoder = new TextEncoder();
  const [da, db] = await Promise.all([
    crypto.subtle.digest('SHA-256', encoder.encode(a)),
    crypto.subtle.digest('SHA-256', encoder.encode(b)),
  ]);
  const va = new Uint8Array(da);
  const vb = new Uint8Array(db);
  let diff = 0;
  for (let i = 0; i < va.length; i++) diff |= va[i] ^ vb[i];
  return diff === 0;
}

function unknownQueryKeys(search: URLSearchParams, allowed: string[]): string[] {
  const out: string[] = [];
  search.forEach((_value, key) => {
    if (!allowed.includes(key) && !IGNORED_QUERY_KEYS.has(key) && !out.includes(key)) out.push(key);
  });
  return out;
}

export function resolveTarget(
  method: string,
  segments: string[],
  search: URLSearchParams
): { ok: true; target: Target } | { ok: false; response: Response } {
  const parts = segments.filter((s) => s.length > 0);
  if (parts[0] === 'v1beta') parts.shift();
  const path = parts.join('/');

  if (path === 'models') {
    if (method !== 'GET' && method !== 'HEAD') {
      return { ok: false, response: jsonError(405, 'METHOD_NOT_ALLOWED', 'Use GET or HEAD for /models.', { Allow: 'GET, HEAD' }) };
    }
    const extra = unknownQueryKeys(search, ['pageSize']);
    if (extra.length > 0) {
      return { ok: false, response: jsonError(400, 'INVALID_ARGUMENT', `Unsupported query parameter: ${extra.join(', ')}.`) };
    }
    const raw = search.get('pageSize');
    let query = '';
    if (raw !== null) {
      const pageSize = Number(raw);
      if (!/^\d+$/.test(raw) || pageSize < 1 || pageSize > MAX_PAGE_SIZE) {
        return { ok: false, response: jsonError(400, 'INVALID_ARGUMENT', `pageSize must be an integer from 1 to ${MAX_PAGE_SIZE}.`) };
      }
      query = `?pageSize=${pageSize}`;
    }
    return { ok: true, target: { kind: 'models', method, url: `${UPSTREAM_BASE}/models${query}` } };
  }

  const streamMatch = /^models\/([^/]+):streamGenerateContent$/.exec(path);
  if (streamMatch) {
    if (streamMatch[1] !== ALLOWED_MODEL) {
      return { ok: false, response: jsonError(403, 'PERMISSION_DENIED', `Model is not allowed. This proxy serves only ${ALLOWED_MODEL}.`) };
    }
    if (method !== 'POST') {
      return { ok: false, response: jsonError(405, 'METHOD_NOT_ALLOWED', 'Use POST for streamGenerateContent.', { Allow: 'POST' }) };
    }
    const extra = unknownQueryKeys(search, ['alt']);
    if (extra.length > 0) {
      return { ok: false, response: jsonError(400, 'INVALID_ARGUMENT', `Unsupported query parameter: ${extra.join(', ')}.`) };
    }
    if (search.get('alt') !== 'sse') {
      return { ok: false, response: jsonError(400, 'INVALID_ARGUMENT', 'streamGenerateContent requires alt=sse.') };
    }
    return {
      ok: true,
      target: { kind: 'stream', url: `${UPSTREAM_BASE}/models/${ALLOWED_MODEL}:streamGenerateContent?alt=sse` },
    };
  }

  return { ok: false, response: jsonError(404, 'NOT_FOUND', 'This proxy path is not allowed.') };
}

export async function authorize(
  req: Request,
  env: ProxyEnv
): Promise<{ ok: true; apiKey: string; usesOwnKey: boolean } | { ok: false; response: Response }> {
  const ownKey = req.headers.get('x-goog-api-key')?.trim();
  if (ownKey) return { ok: true, apiKey: ownKey, usesOwnKey: true };

  const expected = env.SVARAM_CLIENT_KEY?.trim();
  if (expected) {
    const presented = req.headers.get('x-svaram-client-key')?.trim() ?? '';
    if (!presented || !(await constantTimeEqual(presented, expected))) {
      return { ok: false, response: jsonError(401, 'UNAUTHENTICATED', 'Missing or invalid X-Svaram-Client-Key header.') };
    }
  }

  const serverKey = env.GEMINI_API_KEY?.trim();
  if (!serverKey) {
    return { ok: false, response: jsonError(500, 'INTERNAL', 'The proxy is not configured with a Gemini API key.') };
  }
  return { ok: true, apiKey: serverKey, usesOwnKey: false };
}

async function readBody(req: Request): Promise<{ ok: true; body: string } | { ok: false; response: Response }> {
  const contentType = req.headers.get('content-type') || '';
  if (!contentType.toLowerCase().includes('application/json')) {
    return { ok: false, response: jsonError(415, 'INVALID_ARGUMENT', 'Content-Type must be application/json.') };
  }
  const declared = Number(req.headers.get('content-length') || '0');
  if (declared > MAX_BODY_BYTES) {
    return { ok: false, response: jsonError(413, 'INVALID_ARGUMENT', `Request body exceeds ${MAX_BODY_BYTES} bytes.`) };
  }
  const body = await req.text();
  if (new TextEncoder().encode(body).length > MAX_BODY_BYTES) {
    return { ok: false, response: jsonError(413, 'INVALID_ARGUMENT', `Request body exceeds ${MAX_BODY_BYTES} bytes.`) };
  }
  try {
    const parsed = JSON.parse(body);
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) throw new Error('not an object');
  } catch {
    return { ok: false, response: jsonError(400, 'INVALID_ARGUMENT', 'Request body must be a JSON object.') };
  }
  return { ok: true, body };
}

export async function handleGeminiProxy(
  req: Request,
  segments: string[],
  deps: ProxyDeps = defaultDeps(),
  options: ProxyOptions = {}
): Promise<Response> {
  const started = deps.now();
  const outcome = { route: 'rejected' as ProxyLogEntry['route'] };
  const response = await routeRequest(req, segments, deps, options, outcome);
  deps.log?.({
    event: 'gemini_proxy',
    route: response.status === 404 || response.status === 405 ? 'rejected' : outcome.route,
    method: req.method,
    status: response.status,
    ms: Math.max(0, deps.now() - started),
    own_key: Boolean(req.headers.get('x-goog-api-key')?.trim()),
  });
  return response;
}

async function routeRequest(
  req: Request,
  segments: string[],
  deps: ProxyDeps,
  options: ProxyOptions,
  outcome: { route: ProxyLogEntry['route'] }
): Promise<Response> {
  const rate = deps.limiter.check(clientIp(req), deps.now());
  const rateHeaders = {
    'X-RateLimit-Limit': String(deps.limiter.limit),
    'X-RateLimit-Remaining': String(rate.remaining),
  };
  if (!rate.allowed) {
    const retryAfter = Math.max(1, Math.ceil((rate.resetAt - deps.now()) / 1000));
    return jsonError(429, 'RESOURCE_EXHAUSTED', 'Too many requests. Try again shortly.', {
      ...rateHeaders,
      'Retry-After': String(retryAfter),
    });
  }

  const search = options.search ?? new URL(req.url).searchParams;
  const resolved = resolveTarget(req.method, segments, search);
  if (!resolved.ok) return resolved.response;
  const { target } = resolved;
  outcome.route = target.kind === 'models' && target.method === 'HEAD' ? 'prewarm' : target.kind;

  // HEAD /models is the client's connection prewarm: answer locally, spend no quota.
  if (target.kind === 'models' && target.method === 'HEAD') {
    return new Response(null, {
      status: 200,
      headers: { 'Cache-Control': 'no-store', 'X-Svaram-Prewarm': 'ready', ...rateHeaders },
    });
  }

  const auth = await authorize(req, deps.env);
  if (!auth.ok) return auth.response;

  const upstreamHeaders = new Headers({
    'x-goog-api-key': auth.apiKey,
    'User-Agent': UPSTREAM_USER_AGENT,
  });

  let body: string | undefined;
  if (target.kind === 'stream') {
    const read = await readBody(req);
    if (!read.ok) return read.response;
    body = read.body;
    upstreamHeaders.set('Content-Type', 'application/json');
    upstreamHeaders.set('Accept', 'text/event-stream');
  }

  let upstream: Response;
  try {
    upstream = await deps.fetch(target.url, {
      method: target.kind === 'stream' ? 'POST' : 'GET',
      headers: upstreamHeaders,
      body,
      signal: req.signal,
    });
  } catch {
    return jsonError(502, 'BAD_GATEWAY', 'The proxy could not reach Gemini.');
  }

  const headers = new Headers(rateHeaders);
  const upstreamType = upstream.headers.get('content-type') || '';
  if (upstreamType.includes('text/event-stream')) {
    headers.set('Content-Type', 'text/event-stream; charset=utf-8');
    headers.set('Cache-Control', 'no-cache, no-transform');
    headers.set('X-Accel-Buffering', 'no');
  } else {
    headers.set('Content-Type', upstreamType || 'application/json');
    // Never let a shared cache answer for another caller.
    headers.set('Cache-Control', target.kind === 'models' && !auth.usesOwnKey && upstream.ok ? 'private, max-age=300' : 'no-store');
  }

  return new Response(upstream.body, {
    status: upstream.status,
    statusText: upstream.statusText,
    headers,
  });
}
