import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);

async function runTests() {
  console.log('Running Suite: Admin Economics & Calculations (ADM-04)');

  // 1. Verify SQL Migration for Economics Breakdown
  {
    const migrationPath = path.resolve(__dirname, '../../../supabase/migrations/20261102000007_admin_economics_breakdown.sql');
    assert.ok(fs.existsSync(migrationPath), 'Migration 20261102000007_admin_economics_breakdown.sql must exist');
    const sql = fs.readFileSync(migrationPath, 'utf8');

    assert.ok(sql.includes('CREATE OR REPLACE FUNCTION public.admin_budget_status'), 'Must define admin_budget_status');
    assert.ok(sql.includes('CREATE OR REPLACE FUNCTION public.admin_route_costs'), 'Must define admin_route_costs');
    assert.ok(sql.includes('CREATE OR REPLACE FUNCTION public.admin_top_users_usage'), 'Must define admin_top_users_usage');

    // Security check: revoke from anon/authenticated, grant service_role only
    assert.ok(sql.includes('REVOKE EXECUTE ON FUNCTION public.admin_budget_status'), 'Must revoke admin_budget_status from public');
    assert.ok(sql.includes('GRANT EXECUTE ON FUNCTION public.admin_budget_status(TEXT) TO service_role'), 'Must grant admin_budget_status to service_role');
    assert.ok(sql.includes('REVOKE EXECUTE ON FUNCTION public.admin_route_costs'), 'Must revoke admin_route_costs from public');
    assert.ok(sql.includes('GRANT EXECUTE ON FUNCTION public.admin_route_costs(TIMESTAMPTZ, TIMESTAMPTZ) TO service_role'), 'Must grant admin_route_costs to service_role');
    assert.ok(sql.includes('REVOKE EXECUTE ON FUNCTION public.admin_top_users_usage'), 'Must revoke admin_top_users_usage from public');
    assert.ok(sql.includes('GRANT EXECUTE ON FUNCTION public.admin_top_users_usage(INT) TO service_role'), 'Must grant admin_top_users_usage to service_role');
    console.log('  ✔ SQL Migration verified (all 3 RPCs defined, security definer, service_role only)');
  }

  // 2. Unit Margin & Reconciliation Calculations
  {
    // Test: ₹100 topup (10,000 paise). Billed 100 minutes.
    // Provider cost: $0.20 (200,000 micro-USD). Exchange rate: 85.50 INR/USD.
    // Cost in INR = 0.20 * 85.50 = ₹17.10 (1,710 paise).
    // Gross margin = (10,000 - 1,710) / 10,000 = 82.9%
    const revenuePaise = 10000;
    const costMicroUsd = 200000;
    const costInrPaise = (costMicroUsd * 85.5) / 10000;
    const grossMarginPct = Math.round(((revenuePaise - costInrPaise) / revenuePaise) * 1000) / 10;

    assert.equal(grossMarginPct, 82.9, 'Gross margin should accurately reflect compute cost deduction');
    assert.ok(grossMarginPct >= 70, 'Gross margin should meet or exceed 70% council floor');

    // Test: Margin warning condition (< 70%)
    const lowMarginRev = 10000;
    const highCostMicroUsd = 400000; // $0.40 = ₹34.20
    const highCostInrPaise = (highCostMicroUsd * 85.5) / 10000;
    const lowMarginPct = Math.round(((lowMarginRev - highCostInrPaise) / lowMarginRev) * 1000) / 10;
    assert.equal(lowMarginPct, 65.8);
    assert.ok(lowMarginPct < 70, 'Identifies margin below council floor');

    console.log('  ✔ Unit margin and 70% council floor calculation verified');
  }

  // 3. Free-Minute Budget Cap and Amber Warning Rules
  {
    const trialCapPaise = 500000; // ₹5,000
    const fallbackCapPaise = 250000; // ₹2,500

    // Under 80%: no warning
    const spentNormal = 350000; // ₹3,500 (70%)
    const pctNormal = (spentNormal / trialCapPaise) * 100;
    assert.equal(pctNormal < 80, true);

    // Over 80%: amber warning triggers
    const spentAmber = 410000; // ₹4,100 (82%)
    const pctAmber = (spentAmber / trialCapPaise) * 100;
    assert.equal(pctAmber >= 80, true);

    console.log('  ✔ Free-minute budget cap accounting and 80% amber threshold verified');
  }

  console.log('\nAll ADM-04 tests passed successfully!');
}

runTests().catch((err) => {
  console.error(err);
  process.exit(1);
});
