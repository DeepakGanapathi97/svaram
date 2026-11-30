// Run with: npm test (node --test strips the TypeScript types).
import test from 'node:test';
import assert from 'node:assert/strict';
import { SignJWT, generateKeyPair, exportJWK, createLocalJWKSet } from 'jose';
import { verifyUserToken } from '../lib/server/user-token.ts';
import {
  costUsdMicros,
  extractUsage,
  meterStream,
  parseClientMeta,
} from '../lib/server/usage-meter.ts';
import { compareVersions, updateState } from '../lib/server/releases.ts';

const ISSUER = 'https://example.supabase.co/auth/v1';

async function keys() {
  const { privateKey, publicKey } = await generateKeyPair('ES256');
  const jwk = { ...(await exportJWK(publicKey)), kid: 'k1', alg: 'ES256' };
  return { privateKey, jwks: createLocalJWKSet({ keys: [jwk] }) };
}

async function token(privateKey, claims = {}, { exp = '1h', iss = ISSUER } = {}) {
  return new SignJWT({ role: 'authenticated', email: 'a@b.co', svaram_status: 'approved', ...claims })
    .setProtectedHeader({ alg: 'ES256', kid: 'k1' })
    .setSubject('11111111-1111-1111-1111-111111111111')
    .setIssuer(iss)
    .setAudience('authenticated')
    .setIssuedAt()
    .setExpirationTime(exp)
    .sign(privateKey);
}

// ---- user-token ----

test('verifyUserToken accepts an approved, signed, unexpired token', async () => {
  const { privateKey, jwks } = await keys();
  const result = await verifyUserToken(await token(privateKey), { jwks, issuer: ISSUER });
  assert.deepEqual(result, {
    ok: true,
    userId: '11111111-1111-1111-1111-111111111111',
    email: 'a@b.co',
    status: 'approved',
  });
});

test('verifyUserToken reports pending and restricted status without granting access', async () => {
  const { privateKey, jwks } = await keys();
  for (const status of ['pending_approval', 'restricted']) {
    const result = await verifyUserToken(await token(privateKey, { svaram_status: status }), { jwks, issuer: ISSUER });
    assert.equal(result.ok, true);
    assert.equal(result.status, status);
  }
});

test('verifyUserToken treats a missing status claim as pending', async () => {
  const { privateKey, jwks } = await keys();
  const result = await verifyUserToken(await token(privateKey, { svaram_status: undefined }), { jwks, issuer: ISSUER });
  assert.equal(result.status, 'pending_approval');
});

test('verifyUserToken rejects expired, wrong-issuer, wrong-key, and garbage tokens', async () => {
  const { privateKey, jwks } = await keys();
  const other = await keys();
  const cases = [
    await token(privateKey, {}, { exp: Math.floor(Date.now() / 1000) - 60 }),
    await token(privateKey, {}, { iss: 'https://evil.test/auth/v1' }),
    await token(other.privateKey),
    'not.a.jwt',
  ];
  for (const t of cases) {
    const result = await verifyUserToken(t, { jwks, issuer: ISSUER });
    assert.equal(result.ok, false);
  }
});

test('verifyUserToken rejects a non-UUID subject', async () => {
  const { privateKey, jwks } = await keys();
  const t = await new SignJWT({ role: 'authenticated', svaram_status: 'approved' })
    .setProtectedHeader({ alg: 'ES256', kid: 'k1' })
    .setSubject('x,user_id.is.null')
    .setIssuer(ISSUER)
    .setAudience('authenticated')
    .setExpirationTime('1h')
    .sign(privateKey);
  assert.equal((await verifyUserToken(t, { jwks, issuer: ISSUER })).ok, false);
});

test('verifyUserToken rejects anon tokens', async () => {
  const { privateKey, jwks } = await keys();
  const result = await verifyUserToken(await token(privateKey, { role: 'anon' }), { jwks, issuer: ISSUER });
  assert.equal(result.ok, false);
});

// ---- usage-meter ----

const SSE =
  'data: {"candidates":[{"content":{"parts":[{"text":"Hi"}]}}]}\r\n\r\n' +
  'data: {"candidates":[{"content":{"parts":[{"text":" there"}]}}],"usageMetadata":{"promptTokenCount":420,"candidatesTokenCount":30,"thoughtsTokenCount":5,"promptTokensDetails":[{"modality":"AUDIO","tokenCount":320},{"modality":"TEXT","tokenCount":100}]}}\r\n\r\n';

test('extractUsage reads the last usageMetadata and audio token count', () => {
  assert.deepEqual(extractUsage(SSE), { promptTokens: 420, outputTokens: 30, thinkingTokens: 5, audioTokens: 320 });
});

test('extractUsage returns null when no usage is present', () => {
  assert.equal(extractUsage('data: {"candidates":[]}\n\n'), null);
  assert.equal(extractUsage('data: {broken\n\n'), null);
});

test('costUsdMicros prices input at $0.30/M and output plus thinking at $2.50/M', () => {
  assert.equal(costUsdMicros({ promptTokens: 1_000_000, outputTokens: 0, thinkingTokens: 0 }), 300_000);
  assert.equal(costUsdMicros({ promptTokens: 0, outputTokens: 600_000, thinkingTokens: 400_000 }), 2_500_000);
  assert.equal(costUsdMicros({ promptTokens: 420, outputTokens: 30, thinkingTokens: 5 }), 214);
});

test('meterStream passes bytes through unchanged and reports usage when the stream ends', async () => {
  const encoder = new TextEncoder();
  const half = Math.floor(SSE.length / 2);
  const source = new ReadableStream({
    start(c) {
      c.enqueue(encoder.encode(SSE.slice(0, half)));
      c.enqueue(encoder.encode(SSE.slice(half)));
      c.close();
    },
  });
  let reported;
  const done = new Promise((resolve) => {
    const out = meterStream(source, (usage) => {
      reported = usage;
      resolve();
    });
    new Response(out).text().then((text) => assert.equal(text, SSE));
  });
  await done;
  assert.equal(reported.promptTokens, 420);
});

test('meterStream reports null usage when the client aborts', async () => {
  const source = new ReadableStream({ start(c) { c.enqueue(new TextEncoder().encode('data: {}\n\n')); } });
  let reported = 'unset';
  const out = meterStream(source, (usage) => { reported = usage; });
  const reader = out.getReader();
  await reader.read();
  await reader.cancel();
  assert.equal(reported, null);
});

test('parseClientMeta keeps allowlisted values and drops anything else', () => {
  const ok = parseClientMeta(new Headers({
    'x-svaram-mode': 'smart_contextual',
    'x-svaram-app-category': 'code',
    'x-svaram-audio-seconds': '12.5',
    'x-svaram-speech-seconds': '9.25',
    'x-svaram-client-version': '1.4.0',
  }));
  assert.deepEqual(ok, { mode: 'smart_contextual', appCategory: 'code', audioSeconds: 12.5, speechSeconds: 9.25, clientVersion: '1.4.0' });

  const bad = parseClientMeta(new Headers({
    'x-svaram-mode': 'drop table',
    'x-svaram-app-category': 'Slack',
    'x-svaram-audio-seconds': '-3',
    'x-svaram-speech-seconds': '99999',
    'x-svaram-client-version': '<script>',
  }));
  assert.deepEqual(bad, { mode: null, appCategory: null, audioSeconds: null, speechSeconds: null, clientVersion: null });
});

// ---- releases ----

test('compareVersions orders dotted numeric versions', () => {
  assert.equal(compareVersions('1.2.0', '1.10.0'), -1);
  assert.equal(compareVersions('2.0', '2.0.0'), 0);
  assert.equal(compareVersions('3.1.4', '3.1.3'), 1);
});

test('updateState reports current, available, or required', () => {
  const release = { latest: '1.5.0', minSupported: '1.3.0' };
  assert.equal(updateState('1.5.0', release), 'current');
  assert.equal(updateState('1.4.2', release), 'available');
  assert.equal(updateState('1.2.9', release), 'required');
  assert.equal(updateState(null, release), 'available');
  assert.equal(updateState('1.0.0', null), 'current');
});
