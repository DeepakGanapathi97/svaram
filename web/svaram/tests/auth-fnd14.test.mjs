// web/svaram/tests/auth-fnd14.test.mjs
// Unit and integration test suite for FND-14: Native Sign-in, AssetLinks, Android landing, SEC-10 open redirect prevention

import assert from 'node:assert/strict';

import { getSafeRedirectPath } from '../lib/server/redirect.ts';
import { GET as assetlinksHandler } from '../app/.well-known/assetlinks.json/route.ts';
import { GET as androidLandingHandler } from '../app/auth/android/route.ts';

async function runTests() {
  console.log('Running Suite: Native Sign-in & Auth Security (FND-14)');

  // -------------------------------------------------------------
  // Test 1: SEC-10 Open Redirect Fix in OAuth Callback
  // -------------------------------------------------------------
  {
    const dangerousInputs = [
      '//evil.example.com',
      '//attacker.com/phish',
      'https://evil.com',
      'http://evil.com',
      'javascript:alert(1)',
      '/\\evil.com',
      '\\\\evil.com',
      '/account/..//evil.com',
      'data:text/html,evil',
      'ftp://files.example.com',
    ];

    for (const bad of dangerousInputs) {
      const sanitized = getSafeRedirectPath(bad, '/');
      assert.equal(
        sanitized,
        '/',
        `Dangerous redirect "${bad}" must be rejected and fall back to "/"`
      );
    }

    // Valid internal relative paths
    assert.equal(getSafeRedirectPath('/account'), '/account');
    assert.equal(getSafeRedirectPath('/account/topup?amount=100'), '/account/topup?amount=100');
    assert.equal(getSafeRedirectPath('/admin/users'), '/admin/users');
    assert.equal(getSafeRedirectPath(null), '/');
    assert.equal(getSafeRedirectPath(undefined), '/');
    assert.equal(getSafeRedirectPath(''), '/');

    console.log('  ✔ SEC-10 open redirect guard verified (all malicious targets safely neutralized)');
  }

  // -------------------------------------------------------------
  // Test 2: GET /.well-known/assetlinks.json
  // -------------------------------------------------------------
  {
    const res = await assetlinksHandler();
    assert.equal(res.status, 200);
    assert.ok(res.headers.get('content-type')?.includes('application/json'));

    const data = await res.json();
    assert.ok(Array.isArray(data), 'AssetLinks must be an array');
    assert.equal(data.length, 1);

    const entry = data[0];
    assert.deepEqual(entry.relation, ['delegate_permission/common.handle_all_urls']);
    assert.equal(entry.target.namespace, 'android_app');
    assert.equal(entry.target.package_name, 'com.deepakganapathi.svaram');
    assert.ok(Array.isArray(entry.target.sha256_cert_fingerprints));
    assert.ok(entry.target.sha256_cert_fingerprints.length > 0);
    assert.ok(entry.target.sha256_cert_fingerprints[0].startsWith('11:40:53'));

    console.log('  ✔ AssetLinks endpoint serves valid Android App Link statement');
  }

  // -------------------------------------------------------------
  // Test 3: GET /auth/android App Link Landing
  // -------------------------------------------------------------
  {
    // Rejects missing code
    const reqMissing = new Request('https://svaram.app/auth/android');
    const resMissing = await androidLandingHandler(reqMissing);
    assert.equal(resMissing.status, 400);

    // Rejects explicit error from OAuth provider
    const reqError = new Request('https://svaram.app/auth/android?error=access_denied');
    const resError = await androidLandingHandler(reqError);
    assert.equal(resError.status, 400);
    const errorBody = await resError.text();
    assert.ok(errorBody.includes('Sign-in could not be completed'));

    // Successfully renders deep link handoff on code
    const testCode = 'auth-code-xyz-12345';
    const reqSuccess = new Request(`https://svaram.app/auth/android?code=${testCode}`);
    const resSuccess = await androidLandingHandler(reqSuccess);
    assert.equal(resSuccess.status, 200);
    const html = await resSuccess.text();
    assert.ok(html.includes(`svaram://auth/callback?code=${testCode}`));
    assert.ok(html.includes('com.deepakganapathi.svaram'));

    console.log('  ✔ Android App Link landing handles errors and deep link handoffs correctly');
  }

  console.log('\nAll FND-14 tests passed successfully!');
}

runTests().catch((err) => {
  console.error('Test Suite Failed:', err);
  process.exit(1);
});
