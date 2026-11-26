// web/svaram/tests/seo-web05.test.mjs
// Unit test suite for WEB-05: Robots, Sitemap, OpenGraph metadata, and AssetLinks

import assert from 'node:assert/strict';

import robots from '../app/robots.ts';
import sitemap from '../app/sitemap.ts';

async function runTests() {
  console.log('Running Suite: SEO & Metadata (WEB-05)');

  // -------------------------------------------------------------
  // Test 1: Robots configuration
  // -------------------------------------------------------------
  {
    const r = robots();
    assert.ok(r.rules, 'Robots must have rules defined');
    assert.equal(r.sitemap, 'https://svaram.app/sitemap.xml');

    const rule = Array.isArray(r.rules) ? r.rules[0] : r.rules;
    assert.equal(rule.userAgent, '*');
    assert.equal(rule.allow, '/');
    assert.ok(Array.isArray(rule.disallow));
    assert.ok(rule.disallow.includes('/admin/'));
    assert.ok(rule.disallow.includes('/api/'));
    console.log('  ✔ Robots.txt properly configured (disallows admin and api, exposes sitemap)');
  }

  // -------------------------------------------------------------
  // Test 2: Sitemap configuration
  // -------------------------------------------------------------
  {
    const s = sitemap();
    assert.ok(Array.isArray(s), 'Sitemap must return an array of entries');
    assert.ok(s.length >= 8, `Sitemap must contain all public pages, found: ${s.length}`);

    const urls = s.map((entry) => entry.url);
    const requiredUrls = [
      'https://svaram.app',
      'https://svaram.app/pricing',
      'https://svaram.app/download',
      'https://svaram.app/privacy',
      'https://svaram.app/terms',
      'https://svaram.app/refunds',
      'https://svaram.app/delivery',
      'https://svaram.app/contact',
    ];

    for (const reqUrl of requiredUrls) {
      assert.ok(urls.includes(reqUrl), `Sitemap missing required URL: ${reqUrl}`);
    }

    const home = s.find((e) => e.url === 'https://svaram.app');
    assert.equal(home.priority, 1.0);
    assert.equal(home.changeFrequency, 'daily');
    console.log('  ✔ Sitemap correctly indexes all 8 public marketing & legal routes with priorities');
  }

  console.log('\nAll WEB-05 tests passed successfully!');
}

runTests().catch((err) => {
  console.error('Test Suite Failed:', err);
  process.exit(1);
});
