-- supabase/tests/admin_reporting.test.sql
-- Test suite for ADM-02: Admin Reporting RPC Functions & Security Restrictions

BEGIN;
SELECT plan(12);

-- 1. Security Tests: Prove anon and authenticated cannot execute admin reporting functions
SET LOCAL ROLE anon;

SELECT throws_ok(
    $$ SELECT * FROM public.admin_user_list() $$,
    '42501',
    NULL,
    'anon must not be permitted to execute admin_user_list'
);

SELECT throws_ok(
    $$ SELECT public.admin_user_detail('00000000-0000-0000-0000-000000000001'::uuid) $$,
    '42501',
    NULL,
    'anon must not be permitted to execute admin_user_detail'
);

SELECT throws_ok(
    $$ SELECT public.admin_overview() $$,
    '42501',
    NULL,
    'anon must not be permitted to execute admin_overview'
);

SELECT throws_ok(
    $$ SELECT * FROM public.admin_economics() $$,
    '42501',
    NULL,
    'anon must not be permitted to execute admin_economics'
);

SELECT throws_ok(
    $$ SELECT * FROM public.admin_reliability() $$,
    '42501',
    NULL,
    'anon must not be permitted to execute admin_reliability'
);

SELECT throws_ok(
    $$ SELECT * FROM public.admin_growth() $$,
    '42501',
    NULL,
    'anon must not be permitted to execute admin_growth'
);

SET LOCAL ROLE authenticated;

SELECT throws_ok(
    $$ SELECT * FROM public.admin_user_list() $$,
    '42501',
    NULL,
    'authenticated must not be permitted to execute admin_user_list'
);

SELECT throws_ok(
    $$ SELECT public.admin_overview() $$,
    '42501',
    NULL,
    'authenticated must not be permitted to execute admin_overview'
);

-- 2. Service Role Tests: Verify execution and return shapes
SET LOCAL ROLE service_role;

SELECT lives_ok(
    $$ SELECT * FROM public.admin_user_list(NULL, NULL, NULL, NULL, 10) $$,
    'service_role can execute admin_user_list'
);

SELECT lives_ok(
    $$ SELECT public.admin_overview() $$,
    'service_role can execute admin_overview'
);

SELECT lives_ok(
    $$ SELECT * FROM public.admin_economics(NOW() - INTERVAL '7 days', NOW()) $$,
    'service_role can execute admin_economics'
);

SELECT lives_ok(
    $$ SELECT * FROM public.admin_reliability(NOW() - INTERVAL '7 days', NOW()) $$,
    'service_role can execute admin_reliability'
);

SELECT * FROM finish();
ROLLBACK;
