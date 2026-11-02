// web/svaram/tests/server-core.test.mjs
// Unit test suite for FND-09: Server core modules (auth, errors, validate, request, log)

import assert from 'node:assert/strict';
import { SignJWT } from 'jose';
import { z } from 'zod';

import { ERROR_CATALOG } from '../lib/shared/errors.ts';
import {
  AppError,
  buildErrorEnvelope,
  toErrorResponse,
} from '../lib/server/errors.ts';
import {
  getRequestId,
  TimingTracker,
} from '../lib/server/request.ts';
import {
  DictationMetaSchema,
  TransformRequestSchema,
  TopupRequestSchema,
  validateSchema,
} from '../lib/server/validate.ts';
import {
  extractBearerToken,
} from '../lib/server/auth.ts';

async function runTests() {
  console.log('Running Suite: Svaram Server Core Modules (FND-09)');

  // -------------------------------------------------------------
  // Test 1: Error Envelope Shape & HTTP Status Codes
  // -------------------------------------------------------------
  {
    const reqId = 'req-test-uuid-1234';
    const env = buildErrorEnvelope('INSUFFICIENT_BALANCE', reqId);
    assert.equal(env.error.code, 'INSUFFICIENT_BALANCE');
    assert.equal(env.error.request_id, reqId);
    assert.equal(env.error.retryable, false);
    assert.equal(env.error.message, ERROR_CATALOG.INSUFFICIENT_BALANCE.body);

    const appErr = new AppError('RATE_LIMITED');
    const resp = toErrorResponse(appErr, reqId);
    assert.equal(resp.status, 429);
    assert.equal(resp.headers.get('X-Request-Id'), reqId);
    assert.equal(resp.headers.get('Content-Type'), 'application/json');

    const body = await resp.json();
    assert.equal(body.error.code, 'RATE_LIMITED');
    assert.equal(body.error.retryable, true);

    console.log('  ✓ 1. Error envelope adheres to API specification and maps status codes');
  }

  // -------------------------------------------------------------
  // Test 2: Request ID & Stage Timing Tracking
  // -------------------------------------------------------------
  {
    const reqWithId = new Request('https://svaram.in/api/v1/health', {
      headers: { 'X-Request-Id': 'client-custom-id-999' },
    });
    assert.equal(getRequestId(reqWithId), 'client-custom-id-999');

    const reqWithoutId = new Request('https://svaram.in/api/v1/health');
    const generatedId = getRequestId(reqWithoutId);
    assert.match(generatedId, /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i);

    const tracker = new TimingTracker();
    tracker.start('auth');
    await new Promise((r) => setTimeout(r, 10));
    tracker.stop('auth');

    tracker.start('db');
    await new Promise((r) => setTimeout(r, 5));
    tracker.stop('db');

    const serverTiming = tracker.formatServerTiming();
    assert.match(serverTiming, /auth;dur=\d+/);
    assert.match(serverTiming, /db;dur=\d+/);
    assert.match(serverTiming, /total;dur=\d+/);

    console.log('  ✓ 2. Request ID extraction and stage timings format Server-Timing correctly');
  }

  // -------------------------------------------------------------
  // Test 3: Auth Bearer Token Extraction & Rejection
  // -------------------------------------------------------------
  {
    // Missing header
    assert.throws(
      () => extractBearerToken(new Request('https://svaram.in/api/v1/dictations')),
      (err) => err instanceof AppError && err.code === 'UNAUTHENTICATED'
    );

    // Malformed header
    assert.throws(
      () =>
        extractBearerToken(
          new Request('https://svaram.in/api/v1/dictations', {
            headers: { Authorization: 'Basic dXNlcjpwYXNz' },
          })
        ),
      (err) => err instanceof AppError && err.code === 'UNAUTHENTICATED'
    );

    // Valid Bearer
    const token = extractBearerToken(
      new Request('https://svaram.in/api/v1/dictations', {
        headers: { Authorization: 'Bearer eyJhbGciOiJIUzI1NiJ9.test.sig' },
      })
    );
    assert.equal(token, 'eyJhbGciOiJIUzI1NiJ9.test.sig');

    console.log('  ✓ 3. Bearer token extraction validates format and rejects invalid headers');
  }

  // -------------------------------------------------------------
  // Test 4: Zod Validation & Strict Unknown Field Rejection
  // -------------------------------------------------------------
  {
    // Valid dictation meta
    const validMeta = {
      mode: 'smart',
      app_context: {
        name: 'VS Code',
        category: 'ide',
        bundle_id: 'com.microsoft.VSCode',
      },
      dictionary: ['Svaram', 'Indiranagar', 'Hinglish'],
      estimated_seconds: 15,
      platform: 'macOS',
      client_version: '1.0.0',
    };
    const parsed = validateSchema(DictationMetaSchema, validMeta);
    assert.equal(parsed.mode, 'smart');
    assert.equal(parsed.dictionary.length, 3);

    // Rejection of unknown field
    assert.throws(
      () =>
        validateSchema(DictationMetaSchema, {
          ...validMeta,
          unknown_field: 'malicious_input',
        }),
      (err) => err instanceof AppError && err.code === 'INVALID_REQUEST'
    );

    // Rejection of oversized app name (>80 chars)
    assert.throws(
      () =>
        validateSchema(DictationMetaSchema, {
          ...validMeta,
          app_context: {
            name: 'A'.repeat(81),
            category: 'ide',
          },
        }),
      (err) => err instanceof AppError && err.code === 'INVALID_REQUEST'
    );

    // Rejection of oversized dictionary (>200 items)
    const giantDictionary = Array.from({ length: 201 }, (_, i) => `term_${i}`);
    assert.throws(
      () =>
        validateSchema(DictationMetaSchema, {
          ...validMeta,
          dictionary: giantDictionary,
        }),
      (err) => err instanceof AppError && err.code === 'INVALID_REQUEST'
    );

    // Valid Topup request
    const topup = validateSchema(TopupRequestSchema, { amount_paise: 10000 });
    assert.equal(topup.amount_paise, 10000);

    // Rejection of under-minimum topup (<1000 paise / ₹10)
    assert.throws(
      () => validateSchema(TopupRequestSchema, { amount_paise: 500 }),
      (err) => err instanceof AppError && err.code === 'INVALID_REQUEST'
    );

    console.log('  ✓ 4. Request validation enforces strict schemas, size limits, and unknown field rejection');
  }

  console.log('\nResults: All 4 server core module test suites passed successfully!');
}

runTests().catch((err) => {
  console.error('Test suite failed:', err);
  process.exit(1);
});
