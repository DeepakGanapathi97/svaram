// web/svaram/tests/api-v1-fnd13.test.mjs
// Unit and endpoint test suite for FND-13: Me, wallet, entries, config, health

import assert from 'node:assert/strict';

import {
  OUTPUT_MODES,
  getOutputModesList,
  getConsumerModesList,
} from '../lib/server/prompts/modes.ts';
import { GET as healthHandler } from '../app/api/v1/health/route.ts';
import { GET as configHandler } from '../app/api/v1/config/route.ts';
import { GET as meHandler } from '../app/api/v1/me/route.ts';
import { GET as walletHandler } from '../app/api/v1/wallet/route.ts';
import { GET as entriesHandler } from '../app/api/v1/wallet/entries/route.ts';

const BANNED_WORDS = [
  'anthropic',
  'claude',
  'openai',
  'chatgpt',
  'gpt',
  'google',
  'gemini',
  'deepgram',
  'whisper',
  'groq',
  'mistral',
  'sonnet',
  'haiku',
  'flash-lite',
];

async function runTests() {
  console.log('Running Suite: Svaram API v1 Endpoints & Modes (FND-13)');

  // -------------------------------------------------------------
  // Test 1: Output Modes & Presets Definition & Completeness
  // -------------------------------------------------------------
  {
    const modesList = getOutputModesList();
    assert.equal(modesList.length, 8, 'Must define all 8 core output modes');

    const expectedModes = [
      'smart_contextual',
      'polish',
      'direct',
      'structured_prompt',
      'key_points',
      'formal',
      'short',
      'long',
    ];

    for (const expectedId of expectedModes) {
      const mode = OUTPUT_MODES[expectedId];
      assert.ok(mode, `Mode ${expectedId} must exist`);
      assert.equal(mode.id, expectedId);
      assert.ok(mode.title.length > 0);
      assert.ok(mode.shortLabel.length > 0);
      assert.ok(mode.iconName.length > 0);
      assert.ok(mode.summary.length > 0);
      assert.ok(mode.presets.length > 0, `Mode ${expectedId} must have presets`);

      for (const preset of mode.presets) {
        assert.ok(preset.id.length > 0);
        assert.ok(preset.title.length > 0);
        assert.ok(preset.badge.length > 0);
        assert.ok(preset.subtitle.length > 0);
        assert.ok(preset.previewExample.length > 0);
        assert.ok(preset.systemInstruction.length > 0);
      }
    }
    console.log('  ✔ Output modes & presets definitions verified (8/8)');
  }

  // -------------------------------------------------------------
  // Test 2: Consumer-Safe Modes & Banned Words Audit
  // -------------------------------------------------------------
  {
    const consumerModes = getConsumerModesList();
    assert.equal(consumerModes.length, 8);

    for (const mode of consumerModes) {
      // Must not leak systemInstruction
      assert.equal((mode).systemInstruction, undefined);
      assert.equal((mode).defaultSystemInstruction, undefined);

      // Audit consumer-facing text for banned vendor/model names
      const textsToCheck = [mode.title, mode.shortLabel, mode.summary];
      for (const preset of mode.presets) {
        assert.equal((preset).systemInstruction, undefined);
        textsToCheck.push(preset.title, preset.badge, preset.subtitle, preset.previewExample);
      }

      for (const text of textsToCheck) {
        const lower = text.toLowerCase();
        for (const banned of BANNED_WORDS) {
          assert.equal(
            lower.includes(banned),
            false,
            `Banned word "${banned}" found in consumer text: "${text}"`
          );
        }
      }
    }
    console.log('  ✔ Consumer modes strictly sanitized (0 banned words, no system instruction leakage)');
  }

  // -------------------------------------------------------------
  // Test 3: GET /api/v1/health (Liveness)
  // -------------------------------------------------------------
  {
    const req = new Request('https://svaram.app/api/v1/health', {
      headers: { 'x-request-id': 'req-health-001' },
    });

    const res = await healthHandler(req);
    assert.equal(res.status, 200);
    assert.equal(res.headers.get('x-request-id'), 'req-health-001');
    assert.equal(res.headers.get('cache-control'), 'no-store, max-age=0');

    const body = await res.json();
    assert.equal(body.status, 'ok');
    assert.ok(Date.parse(body.timestamp) > 0);
    console.log('  ✔ GET /api/v1/health responded with liveness and correct headers');
  }

  // -------------------------------------------------------------
  // Test 4: GET /api/v1/config
  // -------------------------------------------------------------
  {
    const req = new Request('https://svaram.app/api/v1/config', {
      headers: { 'x-request-id': 'req-config-001' },
    });

    const res = await configHandler(req);
    assert.equal(res.status, 200);
    assert.equal(res.headers.get('x-request-id'), 'req-config-001');
    assert.ok(res.headers.get('cache-control')?.includes('max-age=300'));

    const body = await res.json();
    assert.ok(body.min_client_versions);
    assert.equal(body.min_client_versions.macOS, '1.0.0');
    assert.equal(body.min_client_versions.Android, '1.0.0');
    assert.equal(body.min_client_versions.Windows, '1.0.0');

    assert.ok(body.kill_switch);
    assert.equal(typeof body.kill_switch.enabled, 'boolean');

    assert.ok(body.pricing);
    assert.equal(body.pricing.price_per_minute_inr, 1);
    assert.equal(body.pricing.minimum_topup_inr, 10);
    assert.equal(body.pricing.price_guarantee_until, '2028-01-01');

    assert.ok(Array.isArray(body.modes));
    assert.equal(body.modes.length, 8);
    console.log('  ✔ GET /api/v1/config returned valid client versions, modes, pricing, and cache headers');
  }

  // -------------------------------------------------------------
  // Test 5: Auth Rejections on Protected Endpoints (/me, /wallet, /entries)
  // -------------------------------------------------------------
  {
    const protectedRoutes = [
      { name: '/api/v1/me', handler: meHandler },
      { name: '/api/v1/wallet', handler: walletHandler },
      { name: '/api/v1/wallet/entries', handler: entriesHandler },
    ];

    for (const { name, handler } of protectedRoutes) {
      // Missing auth header
      const reqMissing = new Request(`https://svaram.app${name}`, {
        headers: { 'x-request-id': 'req-test-unauth' },
      });
      const resMissing = await handler(reqMissing);
      assert.equal(resMissing.status, 401, `${name} must reject missing auth with 401`);
      const bodyMissing = await resMissing.json();
      assert.equal(bodyMissing.error.code, 'UNAUTHENTICATED');
      assert.equal(bodyMissing.error.request_id, 'req-test-unauth');

      // Malformed auth header
      const reqMalformed = new Request(`https://svaram.app${name}`, {
        headers: {
          'x-request-id': 'req-test-malformed',
          authorization: 'Bearer not-a-real-jwt',
        },
      });
      const resMalformed = await handler(reqMalformed);
      assert.equal(resMalformed.status, 401, `${name} must reject invalid token with 401`);
      const bodyMalformed = await resMalformed.json();
      assert.equal(bodyMalformed.error.code, 'UNAUTHENTICATED');
    }
    console.log('  ✔ Protected endpoints (/me, /wallet, /entries) strictly enforce 401 on unauthenticated calls');
  }

  console.log('\nAll FND-13 tests passed successfully!');
}

runTests().catch((err) => {
  console.error('Test Suite Failed:', err);
  process.exit(1);
});
