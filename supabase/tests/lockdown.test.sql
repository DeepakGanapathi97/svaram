-- pgTAP test suite for FND-02 lockdown migration
-- Verifies SEC-01, SEC-02, SEC-03 privilege revocations and protections

BEGIN;

CREATE EXTENSION IF NOT EXISTS pgtap;

SELECT plan(26);

-- 1. Verify function execution privileges for anon (should be revoked)
SELECT hasnt_function_privilege(
    'anon',
    'public.credit_wallet_topup(uuid, numeric, text, numeric, text)',
    'EXECUTE',
    'anon cannot execute credit_wallet_topup'
);
SELECT hasnt_function_privilege(
    'anon',
    'public.deduct_wallet_usage(uuid, integer, text)',
    'EXECUTE',
    'anon cannot execute deduct_wallet_usage'
);
SELECT hasnt_function_privilege(
    'anon',
    'public.deduct_transform_usage(uuid, text, integer, text)',
    'EXECUTE',
    'anon cannot execute deduct_transform_usage'
);
SELECT hasnt_function_privilege(
    'anon',
    'public.admin_adjust_quota(uuid, uuid, integer)',
    'EXECUTE',
    'anon cannot execute admin_adjust_quota'
);
SELECT hasnt_function_privilege(
    'anon',
    'public.admin_approve_user(uuid, uuid, integer)',
    'EXECUTE',
    'anon cannot execute admin_approve_user'
);
SELECT hasnt_function_privilege(
    'anon',
    'public.admin_reject_user(uuid, uuid)',
    'EXECUTE',
    'anon cannot execute admin_reject_user'
);

-- 2. Verify function execution privileges for authenticated (should be revoked)
SELECT hasnt_function_privilege(
    'authenticated',
    'public.credit_wallet_topup(uuid, numeric, text, numeric, text)',
    'EXECUTE',
    'authenticated cannot execute credit_wallet_topup'
);
SELECT hasnt_function_privilege(
    'authenticated',
    'public.deduct_wallet_usage(uuid, integer, text)',
    'EXECUTE',
    'authenticated cannot execute deduct_wallet_usage'
);
SELECT hasnt_function_privilege(
    'authenticated',
    'public.deduct_transform_usage(uuid, text, integer, text)',
    'EXECUTE',
    'authenticated cannot execute deduct_transform_usage'
);
SELECT hasnt_function_privilege(
    'authenticated',
    'public.admin_adjust_quota(uuid, uuid, integer)',
    'EXECUTE',
    'authenticated cannot execute admin_adjust_quota'
);
SELECT hasnt_function_privilege(
    'authenticated',
    'public.admin_approve_user(uuid, uuid, integer)',
    'EXECUTE',
    'authenticated cannot execute admin_approve_user'
);
SELECT hasnt_function_privilege(
    'authenticated',
    'public.admin_reject_user(uuid, uuid)',
    'EXECUTE',
    'authenticated cannot execute admin_reject_user'
);

-- 3. Verify function execution privileges for service_role (must be preserved)
SELECT has_function_privilege(
    'service_role',
    'public.credit_wallet_topup(uuid, numeric, text, numeric, text)',
    'EXECUTE',
    'service_role can execute credit_wallet_topup'
);
SELECT has_function_privilege(
    'service_role',
    'public.deduct_wallet_usage(uuid, integer, text)',
    'EXECUTE',
    'service_role can execute deduct_wallet_usage'
);
SELECT has_function_privilege(
    'service_role',
    'public.deduct_transform_usage(uuid, text, integer, text)',
    'EXECUTE',
    'service_role can execute deduct_transform_usage'
);
SELECT has_function_privilege(
    'service_role',
    'public.admin_adjust_quota(uuid, uuid, integer)',
    'EXECUTE',
    'service_role can execute admin_adjust_quota'
);
SELECT has_function_privilege(
    'service_role',
    'public.admin_approve_user(uuid, uuid, integer)',
    'EXECUTE',
    'service_role can execute admin_approve_user'
);
SELECT has_function_privilege(
    'service_role',
    'public.admin_reject_user(uuid, uuid)',
    'EXECUTE',
    'service_role can execute admin_reject_user'
);

-- 4. Verify table write access revoked on sensitive financial/audit tables
SELECT hasnt_table_privilege(
    'authenticated',
    'public.wallets',
    'INSERT',
    'authenticated cannot insert into wallets'
);
SELECT hasnt_table_privilege(
    'authenticated',
    'public.wallets',
    'UPDATE',
    'authenticated cannot update wallets'
);
SELECT hasnt_table_privilege(
    'authenticated',
    'public.transactions',
    'INSERT',
    'authenticated cannot insert into transactions'
);
SELECT hasnt_table_privilege(
    'authenticated',
    'public.admin_audit_logs',
    'INSERT',
    'authenticated cannot insert into admin_audit_logs'
);

-- 5. Verify column-level privileges on profiles (SEC-02)
SELECT hasnt_column_privilege(
    'authenticated',
    'public.profiles',
    'role',
    'UPDATE',
    'authenticated cannot update profiles.role'
);
SELECT hasnt_column_privilege(
    'authenticated',
    'public.profiles',
    'status',
    'UPDATE',
    'authenticated cannot update profiles.status'
);
SELECT has_column_privilege(
    'authenticated',
    'public.profiles',
    'full_name',
    'UPDATE',
    'authenticated can update profiles.full_name'
);
SELECT has_column_privilege(
    'authenticated',
    'public.profiles',
    'avatar_url',
    'UPDATE',
    'authenticated can update profiles.avatar_url'
);

SELECT * FROM finish();

ROLLBACK;
