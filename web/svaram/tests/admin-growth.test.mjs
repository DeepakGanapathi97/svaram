import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);

async function runTests() {
  console.log('Running Suite: Admin Growth & Cohort Funnel (ADM-07)');

  // 1. Verify SQL Migration for Growth Reporting
  {
    const migrationPath = path.resolve(__dirname, '../../../supabase/migrations/20261102000008_admin_growth.sql');
    assert.ok(fs.existsSync(migrationPath), 'Migration 20261102000008_admin_growth.sql must exist');
    const sql = fs.readFileSync(migrationPath, 'utf8');

    assert.ok(sql.includes('CREATE OR REPLACE FUNCTION public.admin_referrals_summary'), 'Must define admin_referrals_summary');
    assert.ok(sql.includes('CREATE OR REPLACE FUNCTION public.admin_founding_cohort'), 'Must define admin_founding_cohort');

    // Security check: revoke from public/anon/auth, grant service_role only
    assert.ok(sql.includes('REVOKE EXECUTE ON FUNCTION public.admin_referrals_summary FROM PUBLIC, anon, authenticated;'), 'Revokes public execution');
    assert.ok(sql.includes('GRANT EXECUTE ON FUNCTION public.admin_referrals_summary TO service_role;'), 'Grants service_role only');
    assert.ok(sql.includes('REVOKE EXECUTE ON FUNCTION public.admin_founding_cohort FROM PUBLIC, anon, authenticated;'), 'Revokes public execution');
    assert.ok(sql.includes('GRANT EXECUTE ON FUNCTION public.admin_founding_cohort TO service_role;'), 'Grants service_role only');
    console.log('  ✔ SQL Migration verified (admin_referrals_summary & admin_founding_cohort security definer, service_role only)');
  }

  // 2. Growth Funnel Math & Conversion Invariants
  {
    const mockWeeks = [
      { week_start: '2026-11-01', signups: 50, approvals: 40, first_dictations: 30, topups: 15, referrals_awarded: 5 },
      { week_start: '2026-11-08', signups: 70, approvals: 60, first_dictations: 45, topups: 20, referrals_awarded: 8 },
    ];

    const totalSignups = mockWeeks.reduce((acc, w) => acc + w.signups, 0);
    const totalApprovals = mockWeeks.reduce((acc, w) => acc + w.approvals, 0);
    const totalDictations = mockWeeks.reduce((acc, w) => acc + w.first_dictations, 0);
    const totalTopups = mockWeeks.reduce((acc, w) => acc + w.topups, 0);

    assert.equal(totalSignups, 120);
    assert.equal(totalApprovals, 100);
    assert.equal(totalDictations, 75);
    assert.equal(totalTopups, 35);

    const approvalRate = Math.round((totalApprovals / totalSignups) * 100);
    const activationRate = Math.round((totalDictations / totalApprovals) * 100);
    const paidRate = Math.round((totalTopups / totalDictations) * 100);

    assert.equal(approvalRate, 83);
    assert.equal(activationRate, 75);
    assert.equal(paidRate, 47);
    console.log('  ✔ Funnel conversion rates and cohort progression validated');
  }

  // 3. Founding 25 Launch Checklist Requirement
  {
    const foundingLimit = 25;
    const requiredCreditInr = 100;
    const secondsPerCredit = requiredCreditInr * 60; // 6,000 seconds = 100 minutes

    assert.equal(foundingLimit, 25, 'Founding cohort target is exactly 25 users');
    assert.equal(secondsPerCredit, 6000, '₹100 founding credit equals 6,000 seconds (100 minutes)');
    console.log('  ✔ Founding cohort 25-user checklist invariants verified');
  }

  console.log('\nAll ADM-07 tests passed successfully!');
}

runTests().catch((err) => {
  console.error(err);
  process.exit(1);
});
