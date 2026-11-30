// Run with: npm test (node --test, Node 22.18+ or 24 strips the TypeScript types).
import test from 'node:test';
import assert from 'node:assert/strict';
import {
  ALLOWED_MODEL,
  FixedWindowRateLimiter,
  MAX_BODY_BYTES,
  constantTimeEqual,
  handleGeminiProxy,
} from '../lib/server/gemini-proxy.ts';

const BASE = 'https://proxy.test/api/v1/gemini';
const STREAM_PATH = ['models', `${ALLOWED_MODEL}:streamGenerateContent`];
const BODY = JSON.stringify({ contents: [{ role: 'user', parts: [{ text: 'hi' }] }] });

function makeDeps({ env = { GEMINI_API_KEY: 'server-key' }, limiter, upstream } = {}) {
  const calls = [];
  const logs = [];
  const deps = {
    env,
    log: (entry) => logs.push(entry),
    now: () => 1_000_000,
    limiter: limiter ?? new FixedWindowRateLimiter(60_000, 1000),
    fetch: async (url, init) => {
      calls.push({ url: String(url), init });
      if (upstream) return upstream(url, init);
      if (String(url).includes('streamGenerateContent')) {
        return new Response('data: {"candidates":[]}\n\n', {
          status: 200,
          headers: { 'content-type': 'text/event-stream' },
        });
      }
      return new Response('{"models":[]}', { status: 200, headers: { 'content-type': 'application/json' } });
    },
  };
  return { deps, calls, logs };
}

function streamRequest(headers = {}, { query = '?alt=sse', body = BODY } = {}) {
  return new Request(`${BASE}/models/${ALLOWED_MODEL}:streamGenerateContent${query}`, {
    method: 'POST',
    headers: { 'content-type': 'application/json', accept: 'text/event-stream', 'x-real-ip': '1.1.1.1', ...headers },
    body,
  });
}

test('streams the allowed model with the server key when no client key is configured', async () => {
  const { deps, calls } = makeDeps();
  const res = await handleGeminiProxy(streamRequest(), STREAM_PATH, deps);
  assert.equal(res.status, 200);
  assert.equal(res.headers.get('content-type'), 'text/event-stream; charset=utf-8');
  assert.match(await res.text(), /^data: /);
  assert.equal(calls.length, 1);
  assert.equal(
    calls[0].url,
    `https://generativelanguage.googleapis.com/v1beta/models/${ALLOWED_MODEL}:streamGenerateContent?alt=sse`
  );
  assert.equal(calls[0].init.headers.get('x-goog-api-key'), 'server-key');
  assert.equal(calls[0].init.body, BODY);
});

test('rejects other models, paths and methods without calling upstream', async () => {
  const { deps, calls } = makeDeps();
  const otherModel = await handleGeminiProxy(
    new Request(`${BASE}/models/gemini-3.5-pro:streamGenerateContent?alt=sse`, {
      method: 'POST',
      headers: { 'content-type': 'application/json' },
      body: BODY,
    }),
    ['models', 'gemini-3.5-pro:streamGenerateContent'],
    deps
  );
  assert.equal(otherModel.status, 403);
  assert.equal((await otherModel.json()).error.status, 'PERMISSION_DENIED');

  const generate = await handleGeminiProxy(
    new Request(`${BASE}/models/${ALLOWED_MODEL}:generateContent`, {
      method: 'POST',
      headers: { 'content-type': 'application/json' },
      body: BODY,
    }),
    ['models', `${ALLOWED_MODEL}:generateContent`],
    deps
  );
  assert.equal(generate.status, 404);

  for (const segments of [['files'], ['cachedContents'], ['models', '..', 'files'], ['tunedModels', 'x']]) {
    const res = await handleGeminiProxy(new Request(`${BASE}/${segments.join('/')}`), segments, deps);
    assert.equal(res.status, 404, segments.join('/'));
  }

  const getStream = await handleGeminiProxy(new Request(`${BASE}/x?alt=sse`), STREAM_PATH, deps);
  assert.equal(getStream.status, 405);

  const postModels = await handleGeminiProxy(new Request(`${BASE}/models`, { method: 'POST', body: '{}' }), ['models'], deps);
  assert.equal(postModels.status, 405);
  assert.equal(calls.length, 0);
});

test('validates query strings', async () => {
  const { deps, calls } = makeDeps();
  const noSse = await handleGeminiProxy(streamRequest({}, { query: '' }), STREAM_PATH, deps);
  assert.equal(noSse.status, 400);
  const extra = await handleGeminiProxy(streamRequest({}, { query: '?alt=sse&foo=1' }), STREAM_PATH, deps);
  assert.equal(extra.status, 400);
  const badPage = await handleGeminiProxy(new Request(`${BASE}/models?pageSize=abc`), ['models'], deps);
  assert.equal(badPage.status, 400);
  const bigPage = await handleGeminiProxy(new Request(`${BASE}/models?pageSize=5000`), ['models'], deps);
  assert.equal(bigPage.status, 400);
  assert.equal(calls.length, 0);
});

test('lists models with the requested pageSize and drops key or path query params', async () => {
  const { deps, calls } = makeDeps();
  const res = await handleGeminiProxy(new Request(`${BASE}/models?pageSize=100&key=leak&path=models`), ['models'], deps);
  assert.equal(res.status, 200);
  assert.equal(calls[0].url, 'https://generativelanguage.googleapis.com/v1beta/models?pageSize=100');
  assert.equal(res.headers.get('cache-control'), 'private, max-age=300');
  assert.deepEqual(await res.json(), { models: [] });
});

test('strips a leading v1beta segment', async () => {
  const { deps, calls } = makeDeps();
  const res = await handleGeminiProxy(new Request(`${BASE}/v1beta/models?pageSize=1`), ['v1beta', 'models'], deps);
  assert.equal(res.status, 200);
  assert.equal(calls[0].url, 'https://generativelanguage.googleapis.com/v1beta/models?pageSize=1');
});

test('HEAD /models answers locally as a prewarm', async () => {
  const { deps, calls } = makeDeps({ env: { GEMINI_API_KEY: 'server-key', SVARAM_CLIENT_KEY: 'secret' } });
  const res = await handleGeminiProxy(new Request(`${BASE}/models?pageSize=1`, { method: 'HEAD' }), ['models'], deps);
  assert.equal(res.status, 200);
  assert.equal(res.headers.get('x-svaram-prewarm'), 'ready');
  assert.equal(calls.length, 0);
});

test('enforces X-Svaram-Client-Key only when SVARAM_CLIENT_KEY is set', async () => {
  const env = { GEMINI_API_KEY: 'server-key', SVARAM_CLIENT_KEY: 'correct-horse' };
  const { deps, calls } = makeDeps({ env });

  const missing = await handleGeminiProxy(streamRequest(), STREAM_PATH, deps);
  assert.equal(missing.status, 401);
  assert.equal((await missing.json()).error.status, 'UNAUTHENTICATED');

  const wrong = await handleGeminiProxy(streamRequest({ 'x-svaram-client-key': 'correct-horsf' }), STREAM_PATH, deps);
  assert.equal(wrong.status, 401);

  const listMissing = await handleGeminiProxy(new Request(`${BASE}/models?pageSize=100`), ['models'], deps);
  assert.equal(listMissing.status, 401);
  assert.equal(calls.length, 0);

  const ok = await handleGeminiProxy(streamRequest({ 'X-Svaram-Client-Key': 'correct-horse' }), STREAM_PATH, deps);
  assert.equal(ok.status, 200);
  assert.equal(calls[0].init.headers.get('x-goog-api-key'), 'server-key');
});

test('own x-goog-api-key skips the client-key check but still obeys the allowlist', async () => {
  const env = { GEMINI_API_KEY: 'server-key', SVARAM_CLIENT_KEY: 'correct-horse' };
  const { deps, calls } = makeDeps({ env });
  const ok = await handleGeminiProxy(streamRequest({ 'x-goog-api-key': 'user-key' }), STREAM_PATH, deps);
  assert.equal(ok.status, 200);
  assert.equal(calls[0].init.headers.get('x-goog-api-key'), 'user-key');

  const listed = await handleGeminiProxy(
    new Request(`${BASE}/models?pageSize=10`, { headers: { 'x-goog-api-key': 'user-key' } }),
    ['models'],
    deps
  );
  assert.equal(listed.headers.get('cache-control'), 'no-store');

  const blocked = await handleGeminiProxy(
    new Request(`${BASE}/files`, { headers: { 'x-goog-api-key': 'user-key' } }),
    ['files'],
    deps
  );
  assert.equal(blocked.status, 404);
  assert.equal(calls.length, 2);
});

test('returns 500 JSON when the server key is missing', async () => {
  const { deps } = makeDeps({ env: {} });
  const res = await handleGeminiProxy(streamRequest(), STREAM_PATH, deps);
  assert.equal(res.status, 500);
  assert.equal(res.headers.get('content-type'), 'application/json');
});

test('rejects non-JSON, malformed and oversized bodies', async () => {
  const { deps, calls } = makeDeps();
  const wrongType = await handleGeminiProxy(streamRequest({ 'content-type': 'text/plain' }), STREAM_PATH, deps);
  assert.equal(wrongType.status, 415);
  const malformed = await handleGeminiProxy(streamRequest({}, { body: '{nope' }), STREAM_PATH, deps);
  assert.equal(malformed.status, 400);
  const array = await handleGeminiProxy(streamRequest({}, { body: '[]' }), STREAM_PATH, deps);
  assert.equal(array.status, 400);
  const big = await handleGeminiProxy(
    streamRequest({}, { body: JSON.stringify({ d: 'x'.repeat(MAX_BODY_BYTES) }) }),
    STREAM_PATH,
    deps
  );
  assert.equal(big.status, 413);
  assert.equal(calls.length, 0);
});

test('rate limits per IP and reports Retry-After', async () => {
  const limiter = new FixedWindowRateLimiter(60_000, 2);
  const { deps } = makeDeps({ limiter });
  const head = (ip) =>
    handleGeminiProxy(new Request(`${BASE}/models`, { method: 'HEAD', headers: { 'x-real-ip': ip } }), ['models'], deps);
  assert.equal((await head('9.9.9.9')).status, 200);
  assert.equal((await head('9.9.9.9')).status, 200);
  const limited = await head('9.9.9.9');
  assert.equal(limited.status, 429);
  assert.equal(limited.headers.get('retry-after'), '60');
  assert.equal((await limited.json()).error.status, 'RESOURCE_EXHAUSTED');
  assert.equal((await head('8.8.8.8')).status, 200);
});

test('rate limit window resets', () => {
  const limiter = new FixedWindowRateLimiter(1000, 1);
  assert.equal(limiter.check('a', 0).allowed, true);
  assert.equal(limiter.check('a', 500).allowed, false);
  assert.equal(limiter.check('a', 1000).allowed, true);
});

test('passes upstream errors through without caching', async () => {
  const { deps } = makeDeps({
    upstream: async () =>
      new Response('{"error":{"code":429,"message":"quota","status":"RESOURCE_EXHAUSTED"}}', {
        status: 429,
        headers: { 'content-type': 'application/json' },
      }),
  });
  const res = await handleGeminiProxy(new Request(`${BASE}/models?pageSize=1`), ['models'], deps);
  assert.equal(res.status, 429);
  assert.equal(res.headers.get('cache-control'), 'no-store');
});

test('maps network failures to 502 JSON', async () => {
  const { deps } = makeDeps({
    upstream: async () => {
      throw new Error('boom');
    },
  });
  const res = await handleGeminiProxy(streamRequest(), STREAM_PATH, deps);
  assert.equal(res.status, 502);
  assert.equal((await res.json()).error.status, 'BAD_GATEWAY');
});

test('constantTimeEqual compares exactly', async () => {
  assert.equal(await constantTimeEqual('abc', 'abc'), true);
  assert.equal(await constantTimeEqual('abc', 'abd'), false);
  assert.equal(await constantTimeEqual('abc', 'abcd'), false);
  assert.equal(await constantTimeEqual('', 'a'), false);
});

test('logs one structured line per request without keys, IPs or bodies', async () => {
  const env = { GEMINI_API_KEY: 'server-key', SVARAM_CLIENT_KEY: 'correct-horse' };
  const { deps, logs } = makeDeps({ env });
  await handleGeminiProxy(streamRequest({ 'X-Svaram-Client-Key': 'correct-horse' }), STREAM_PATH, deps);
  await handleGeminiProxy(streamRequest(), STREAM_PATH, deps);
  await handleGeminiProxy(new Request(`${BASE}/files`), ['files'], deps);
  assert.equal(logs.length, 3);
  assert.deepEqual(
    logs.map((l) => [l.event, l.route, l.status]),
    [
      ['gemini_proxy', 'stream', 200],
      ['gemini_proxy', 'stream', 401],
      ['gemini_proxy', 'rejected', 404],
    ]
  );
  assert.equal(typeof logs[0].ms, 'number');
  assert.equal(logs[0].own_key, false);
  const serialized = JSON.stringify(logs);
  for (const secret of ['server-key', 'correct-horse', '1.1.1.1', 'hi']) {
    assert.equal(serialized.includes(secret), false, secret);
  }
});
