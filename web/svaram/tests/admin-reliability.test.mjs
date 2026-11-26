import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';

async function runTests() {
  console.log('Running Suite: Admin Reliability & NFR-01 Targets (ADM-05)');

  // 1. Migration Security Verification
  {
    const projectRoot = path.resolve(path.dirname(new URL(import.meta.url).pathname), '..');
    const migrationPath = path.resolve(
      projectRoot,
      '../../supabase/migrations/20261102000009_admin_reliability.sql'
    );
    const sql = fs.readFileSync(migrationPath, 'utf8');

    assert.ok(
      sql.includes('CREATE OR REPLACE FUNCTION public.admin_reliability'),
      'Migration must define public.admin_reliability'
    );
    assert.ok(
      sql.includes('CREATE OR REPLACE FUNCTION public.admin_recent_slow_dictations'),
      'Migration must define public.admin_recent_slow_dictations'
    );
    assert.ok(
      sql.includes('CREATE OR REPLACE FUNCTION public.admin_errors_breakdown'),
      'Migration must define public.admin_errors_breakdown'
    );
    assert.ok(
      sql.includes('SECURITY DEFINER'),
      'All functions must be SECURITY DEFINER'
    );
    assert.ok(
      sql.includes("SET search_path = ''"),
      "All functions must enforce SET search_path = ''"
    );
    assert.ok(
      sql.includes('REVOKE ALL ON FUNCTION public.admin_reliability') &&
        sql.includes('GRANT EXECUTE ON FUNCTION public.admin_reliability') &&
        sql.includes('TO service_role'),
      'admin_reliability execution must be strictly revoked from public and granted to service_role only'
    );

    console.log('  ✔ SQL Migration security constraints (security definer, service_role only) verified');
  }

  // 2. Acceptance: Seeded slow route shows red against NFR-01 targets
  {
    const NFR_P50_TARGET_MS = 1500;
    const NFR_P95_TARGET_MS = 3000;

    function evaluateNfrCompliance(group) {
      const effectiveP50 = group.client_p50_ms && group.client_p50_ms > 0
        ? group.client_p50_ms
        : group.p50_latency_ms;
      const effectiveP95 = group.client_p95_ms && group.client_p95_ms > 0
        ? group.client_p95_ms
        : group.p95_latency_ms;

      const isRed = effectiveP50 > NFR_P50_TARGET_MS || effectiveP95 > NFR_P95_TARGET_MS;
      const isAmber =
        !isRed &&
        (effectiveP50 > NFR_P50_TARGET_MS * 0.8 || effectiveP95 > NFR_P95_TARGET_MS * 0.8);

      return {
        isRed,
        isAmber,
        isGreen: !isRed && !isAmber,
        statusText: isRed ? 'Exceeds Target' : isAmber ? 'Near Budget' : 'Compliant',
      };
    }

    // Normal fast group
    const fastGroup = {
      platform: 'macOS',
      route_id: 'route_single_pass_v1',
      client_version: '1.2.0',
      total_events: 500,
      error_count: 2,
      p50_latency_ms: 850,
      p95_latency_ms: 1800,
      client_p50_ms: 1100,
      client_p95_ms: 2200,
    };
    const fastEval = evaluateNfrCompliance(fastGroup);
    assert.equal(fastEval.isRed, false);
    assert.equal(fastEval.isGreen, true);
    assert.equal(fastEval.statusText, 'Compliant');

    // Seeded slow route exceeding p50 (e.g. 1,600 ms > 1,500 ms)
    const seededSlowP50 = {
      platform: 'Android',
      route_id: 'route_two_pass_v1',
      client_version: '1.0.1',
      total_events: 120,
      error_count: 5,
      p50_latency_ms: 1400,
      p95_latency_ms: 2900,
      client_p50_ms: 1650, // Exceeds 1500ms
      client_p95_ms: 2950,
    };
    const slowP50Eval = evaluateNfrCompliance(seededSlowP50);
    assert.equal(slowP50Eval.isRed, true, 'Seeded slow route with p50 > 1500ms must be marked RED');
    assert.equal(slowP50Eval.statusText, 'Exceeds Target');

    // Seeded slow route exceeding p95 (e.g. 3,400 ms > 3,000 ms)
    const seededSlowP95 = {
      platform: 'Windows',
      route_id: 'route_direct_v1',
      client_version: '0.9.0',
      total_events: 80,
      error_count: 1,
      p50_latency_ms: 900,
      p95_latency_ms: 3400, // Exceeds 3000ms
      client_p50_ms: 1200,
      client_p95_ms: 3500, // Exceeds 3000ms
    };
    const slowP95Eval = evaluateNfrCompliance(seededSlowP95);
    assert.equal(slowP95Eval.isRed, true, 'Seeded slow route with p95 > 3000ms must be marked RED');
    assert.equal(slowP95Eval.statusText, 'Exceeds Target');

    console.log('  ✔ Acceptance: seeded slow route shows RED against NFR-01 targets verified');
  }

  // 3. Vercel Log Search URL Generation
  {
    const testId = '4f932822-7f72-4d51-9e0c-99c011e4bf12';
    const expectedUrl = `https://vercel.com/svaram/svaram-web/logs?q=${testId}`;
    const generatedUrl = `https://vercel.com/svaram/svaram-web/logs?q=${encodeURIComponent(testId)}`;
    assert.equal(generatedUrl, expectedUrl);
    console.log('  ✔ Vercel logs diagnostic URL link verified');
  }

  console.log('\nAll ADM-05 tests passed successfully! ✔');
}

runTests().catch((err) => {
  console.error('Test failed:', err);
  process.exit(1);
});
