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

// ---- signed-in users (pilot) ----

const USAGE_SSE =
  'data: {"candidates":[{"content":{"parts":[{"text":"ok"}]}}],"usageMetadata":{"promptTokenCount":420,"candidatesTokenCount":30,"thoughtsTokenCount":0,"promptTokensDetails":[{"modality":"AUDIO","tokenCount":320}]}}\n\n';

function userDeps({ status = 'approved', used = 0, env = { GEMINI_API_KEY: 'server-key' }, upstream } = {}) {
  const base = makeDeps({
    env,
    upstream:
      upstream ??
      (() => new Response(USAGE_SSE, { status: 200, headers: { 'content-type': 'text/event-stream' } })),
  });
  const recorded = [];
  const deferred = [];
  base.deps.users = {
    verify: async (token) =>
      token === 'good' ? { ok: true, userId: 'u-1', email: 'a@b.co', status } : { ok: false, reason: 'bad' },
    usedSecondsToday: async () => used,
    record: async (event) => { recorded.push(event); },
  };
  base.deps.defer = (p) => deferred.push(p);
  return { ...base, recorded, deferred };
}

const META = {
  authorization: 'Bearer good',
  'x-svaram-mode': 'polish',
  'x-svaram-app-category': 'chat',
  'x-svaram-audio-seconds': '12',
  'x-svaram-speech-seconds': '9.5',
  'x-svaram-client-version': '1.4.0',
};

test('an approved user streams and one usage row is recorded after the stream ends', async () => {
  const { deps, calls, recorded, deferred } = userDeps();
  const res = await handleGeminiProxy(streamRequest(META), STREAM_PATH, deps);
  assert.equal(res.status, 200);
  assert.equal(await res.text(), USAGE_SSE);
  await Promise.all(deferred);
  assert.equal(calls.length, 1);
  assert.equal(recorded.length, 1);
  const row = recorded[0];
  assert.equal(row.userId, 'u-1');
  assert.equal(row.mode, 'polish');
  assert.equal(row.appCategory, 'chat');
  assert.equal(row.audioSeconds, 12);
  assert.equal(row.speechSeconds, 9.5);
  assert.equal(row.clientVersion, '1.4.0');
  assert.equal(row.promptTokens, 420);
  assert.equal(row.outputTokens, 30);
  assert.equal(row.httpStatus, 200);
  assert.equal(row.costUsdMicros, 201);
  assert.equal(typeof row.totalMs, 'number');
});

test('pending and restricted accounts get 403 with a distinct status and no upstream call', async () => {
  for (const [status, code] of [['pending_approval', 'ACCOUNT_PENDING'], ['restricted', 'ACCOUNT_RESTRICTED']]) {
    const { deps, calls, recorded } = userDeps({ status });
    const res = await handleGeminiProxy(streamRequest(META), STREAM_PATH, deps);
    assert.equal(res.status, 403);
    assert.equal((await res.json()).error.status, code);
    assert.equal(calls.length, 0);
    assert.equal(recorded.length, 0);
  }
});

test('an invalid bearer token gets 401 even when a valid client key is sent', async () => {
  const { deps, calls } = userDeps({ env: { GEMINI_API_KEY: 'server-key', SVARAM_CLIENT_KEY: 'ck' } });
  const res = await handleGeminiProxy(
    streamRequest({ authorization: 'Bearer nope', 'x-svaram-client-key': 'ck' }),
    STREAM_PATH,
    deps
  );
  assert.equal(res.status, 401);
  assert.equal(calls.length, 0);
});

test('the daily limit blocks with 429 before calling upstream', async () => {
  const { deps, calls } = userDeps({ used: 3600 });
  const res = await handleGeminiProxy(streamRequest(META), STREAM_PATH, deps);
  assert.equal(res.status, 429);
  assert.equal((await res.json()).error.status, 'DAILY_LIMIT_REACHED');
  assert.equal(calls.length, 0);
});

test('DAILY_LIMIT_SECONDS overrides the default limit', async () => {
  const { deps, calls } = userDeps({ used: 100, env: { GEMINI_API_KEY: 'server-key', DAILY_LIMIT_SECONDS: '60' } });
  const res = await handleGeminiProxy(streamRequest(META), STREAM_PATH, deps);
  assert.equal(res.status, 429);
  assert.equal(calls.length, 0);
});

test('REQUIRE_USER_AUTH rejects client-key-only callers', async () => {
  const { deps, calls } = userDeps({
    env: { GEMINI_API_KEY: 'server-key', SVARAM_CLIENT_KEY: 'ck', REQUIRE_USER_AUTH: '1' },
  });
  const res = await handleGeminiProxy(streamRequest({ 'x-svaram-client-key': 'ck' }), STREAM_PATH, deps);
  assert.equal(res.status, 401);
  assert.equal(calls.length, 0);
});

test('legacy client-key callers still work and record nothing', async () => {
  const { deps, calls, recorded, deferred } = userDeps({ env: { GEMINI_API_KEY: 'server-key', SVARAM_CLIENT_KEY: 'ck' } });
  const res = await handleGeminiProxy(streamRequest({ 'x-svaram-client-key': 'ck' }), STREAM_PATH, deps);
  assert.equal(res.status, 200);
  await res.text();
  await Promise.all(deferred);
  assert.equal(calls.length, 1);
  assert.equal(recorded.length, 0);
});

test('upstream errors and network failures are recorded for signed-in users', async () => {
  const failing = userDeps({ upstream: () => new Response('{"error":{}}', { status: 500, headers: { 'content-type': 'application/json' } }) });
  const res = await handleGeminiProxy(streamRequest(META), STREAM_PATH, failing.deps);
  assert.equal(res.status, 500);
  await res.text();
  await Promise.all(failing.deferred);
  assert.equal(failing.recorded[0].httpStatus, 500);
  assert.equal(failing.recorded[0].promptTokens, 0);

  const offline = userDeps({ upstream: () => { throw new Error('down'); } });
  const res2 = await handleGeminiProxy(streamRequest(META), STREAM_PATH, offline.deps);
  assert.equal(res2.status, 502);
  await Promise.all(offline.deferred);
  assert.equal(offline.recorded[0].httpStatus, 502);
});

test('the signed-in /models list works without metering', async () => {
  const { deps, calls, recorded } = userDeps();
  const res = await handleGeminiProxy(
    new Request(`${BASE}/models?pageSize=5`, { headers: { authorization: 'Bearer good' } }),
    ['models'],
    deps
  );
  assert.equal(res.status, 200);
  assert.equal(calls.length, 1);
  assert.equal(recorded.length, 0);
});

// ---- compose: server-built prompts ----

import { compose as composePrompt } from '../lib/server/prompts/compose.ts';

const AUDIO_B64 = 'UklGRi'.padEnd(200, 'A');
function composeRequest(payload, headers = {}) {
  return new Request('https://proxy.test/api/v1/compose', {
    method: 'POST',
    headers: { 'content-type': 'application/json', 'x-real-ip': '2.2.2.2', authorization: 'Bearer good', ...headers },
    body: JSON.stringify(payload),
  });
}

test('compose builds the Gemini request server-side and meters it with the request mode', async () => {
  const { deps, calls, recorded, deferred } = userDeps();
  const params = { mode: 'polish', appContext: { appName: 'Slack', category: 'Messaging / Chat' }, dictionaryTerms: ['Svaram'], audioDurationSeconds: 6 };
  const res = await handleGeminiProxy(composeRequest({ kind: 'dictate', params, audio: { mimeType: 'audio/aac', data: AUDIO_B64 } }), [], deps, { compose: true });
  assert.equal(res.status, 200);
  assert.ok(res.headers.get('x-svaram-prompt-version'));
  await res.text();
  await Promise.all(deferred);
  assert.equal(calls.length, 1);
  assert.match(calls[0].url, /gemini-3\.5-flash-lite:streamGenerateContent\?alt=sse$/);
  const sent = JSON.parse(calls[0].init.body);
  const expected = composePrompt('dictate', params);
  assert.equal(sent.systemInstruction.parts[0].text, expected.systemInstruction);
  assert.deepEqual(sent.contents[0].parts[0], { inline_data: { mime_type: 'audio/aac', data: AUDIO_B64 } });
  assert.equal(sent.contents[0].parts[1].text, expected.userText);
  assert.deepEqual(sent.generationConfig, expected.generationConfig);
  assert.equal(recorded[0].mode, 'polish');
});

test('compose rejects bad requests without calling upstream', async () => {
  const { deps, calls } = userDeps();
  const cases = [
    { kind: 'chat', params: {} },
    { kind: 'dictate', params: { mode: 'polish' } },
    { kind: 'dictate', params: { mode: 'shout' }, audio: { mimeType: 'audio/aac', data: AUDIO_B64 } },
    { kind: 'dictate', params: {}, audio: { mimeType: 'video/mp4', data: AUDIO_B64 } },
    { kind: 'transform', params: { mode: 'formal' } },
  ];
  for (const payload of cases) {
    const res = await handleGeminiProxy(composeRequest(payload), [], deps, { compose: true });
    assert.equal(res.status, 400, JSON.stringify(payload));
  }
  const get = await handleGeminiProxy(new Request('https://proxy.test/api/v1/compose', { headers: { authorization: 'Bearer good' } }), [], deps, { compose: true });
  assert.equal(get.status, 405);
  assert.equal(calls.length, 0);
});

test('compose text transforms carry the source text and stay within limits', async () => {
  const { deps, calls } = userDeps();
  const long = 'x'.repeat(50_000);
  const res = await handleGeminiProxy(composeRequest({ kind: 'transform', params: { mode: 'formal', sourceText: long } }), [], deps, { compose: true });
  assert.equal(res.status, 200);
  await res.text();
  const sent = JSON.parse(calls[0].init.body);
  assert.equal(sent.contents[0].parts.length, 1);
  assert.ok(sent.contents[0].parts[0].text.includes('x'.repeat(40_000)));
  assert.ok(!sent.contents[0].parts[0].text.includes('x'.repeat(40_001)));
});

test('compose still requires sign-in when REQUIRE_USER_AUTH is set', async () => {
  const { deps, calls } = userDeps({ env: { GEMINI_API_KEY: 'k', SVARAM_CLIENT_KEY: 'ck', REQUIRE_USER_AUTH: '1' } });
  const res = await handleGeminiProxy(
    composeRequest({ kind: 'transform', params: { mode: 'formal', sourceText: 'hi' } }, { authorization: '', 'x-svaram-client-key': 'ck' }),
    [], deps, { compose: true }
  );
  assert.equal(res.status, 401);
  assert.equal(calls.length, 0);
});
