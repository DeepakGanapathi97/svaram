-- Migration: 20261102000001_lockdown.sql
-- Fixes SEC-01, SEC-02, SEC-03 (Lock down grants, search_paths, and profile writes)

-- 1. Close default privileges for future functions in public schema
ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE EXECUTE ON FUNCTIONS FROM public, anon, authenticated;

-- 2. Revoke execute on all sensitive wallet and admin functions from public, anon, authenticated
REVOKE EXECUTE ON FUNCTION public.credit_wallet_topup(uuid, numeric, text, numeric, text) FROM public, anon, authenticated;
REVOKE EXECUTE ON FUNCTION public.deduct_wallet_usage(uuid, integer, text)                FROM public, anon, authenticated;
REVOKE EXECUTE ON FUNCTION public.deduct_transform_usage(uuid, text, integer, text)       FROM public, anon, authenticated;
REVOKE EXECUTE ON FUNCTION public.handle_new_user()                                       FROM public, anon, authenticated;
REVOKE EXECUTE ON FUNCTION public.admin_adjust_quota(uuid, uuid, integer)                  FROM public, anon, authenticated;
REVOKE EXECUTE ON FUNCTION public.admin_approve_user(uuid, uuid, integer)                  FROM public, anon, authenticated;
REVOKE EXECUTE ON FUNCTION public.admin_reject_user(uuid, uuid)                           FROM public, anon, authenticated;

-- 3. Grant execute exclusively to service_role
GRANT EXECUTE ON FUNCTION public.credit_wallet_topup(uuid, numeric, text, numeric, text) TO service_role;
GRANT EXECUTE ON FUNCTION public.deduct_wallet_usage(uuid, integer, text)                TO service_role;
GRANT EXECUTE ON FUNCTION public.deduct_transform_usage(uuid, text, integer, text)       TO service_role;
GRANT EXECUTE ON FUNCTION public.handle_new_user()                                       TO service_role;
GRANT EXECUTE ON FUNCTION public.admin_adjust_quota(uuid, uuid, integer)                  TO service_role;
GRANT EXECUTE ON FUNCTION public.admin_approve_user(uuid, uuid, integer)                  TO service_role;
GRANT EXECUTE ON FUNCTION public.admin_reject_user(uuid, uuid)                           TO service_role;

-- 4. Harden functions with SET search_path = '' and fully qualified names
CREATE OR REPLACE FUNCTION public.handle_new_user()
RETURNS trigger
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $function$
DECLARE
    v_user_email TEXT;
BEGIN
    v_user_email := COALESCE(NEW.email, '');

    INSERT INTO public.profiles (id, email, full_name, avatar_url)
    VALUES (
        NEW.id,
        v_user_email,
        COALESCE(NEW.raw_user_meta_data->>'full_name', NEW.raw_user_meta_data->>'name', ''),
        COALESCE(NEW.raw_user_meta_data->>'avatar_url', NEW.raw_user_meta_data->>'picture', '')
    )
    ON CONFLICT (id) DO NOTHING;

    INSERT INTO public.wallets (user_id, balance_credits, free_requests_left, free_transforms_left, total_audio_seconds_used, total_requests_count, total_transforms_count)
    VALUES (NEW.id, 0.00, 10, 20, 0, 0, 0)
    ON CONFLICT (user_id) DO NOTHING;

    INSERT INTO public.transactions (user_id, type, amount_credits, balance_after, free_requests_after, description)
    VALUES (NEW.id, 'signup_grant', 0.00, 0.00, 10, 'Welcome Grant: 10 Free Dictations + 20 Free Style Transforms');

    RETURN NEW;
END;
$function$;

CREATE OR REPLACE FUNCTION public.credit_wallet_topup(
    p_user_id uuid,
    p_credits_to_add numeric,
    p_payment_id text,
    p_amount_inr numeric,
    p_pack_name text DEFAULT 'Top-up'::text
)
RETURNS jsonb
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $function$
DECLARE
    v_wallet RECORD;
    v_existing_tx RECORD;
    v_new_balance NUMERIC(12, 2);
BEGIN
    SELECT * INTO v_existing_tx
    FROM public.transactions
    WHERE reference_id = p_payment_id AND type = 'topup'
    LIMIT 1;

    IF FOUND THEN
        SELECT * INTO v_wallet FROM public.wallets WHERE user_id = p_user_id;
        RETURN jsonb_build_object(
            'success', TRUE,
            'status', 'already_credited',
            'balance_credits', v_wallet.balance_credits,
            'free_requests_left', v_wallet.free_requests_left
        );
    END IF;

    SELECT * INTO v_wallet
    FROM public.wallets
    WHERE user_id = p_user_id
    FOR UPDATE;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Wallet not found for user %', p_user_id;
    END IF;

    v_new_balance := v_wallet.balance_credits + p_credits_to_add;

    UPDATE public.wallets
    SET balance_credits = v_new_balance,
        updated_at = NOW()
    WHERE user_id = p_user_id;

    INSERT INTO public.transactions (
        user_id,
        type,
        amount_credits,
        balance_after,
        free_requests_after,
        reference_id,
        description,
        metadata
    )
    VALUES (
        p_user_id,
        'topup',
        p_credits_to_add,
        v_new_balance,
        v_wallet.free_requests_left,
        p_payment_id,
        p_pack_name || ' (+ ' || p_credits_to_add || ' credits)',
        jsonb_build_object(
            'amount_inr', p_amount_inr,
            'payment_id', p_payment_id,
            'pack_name', p_pack_name
        )
    );

    RETURN jsonb_build_object(
        'success', TRUE,
        'status', 'credited',
        'credits_added', p_credits_to_add,
        'balance_credits', v_new_balance,
        'free_requests_left', v_wallet.free_requests_left
    );
END;
$function$;

CREATE OR REPLACE FUNCTION public.deduct_wallet_usage(
    p_user_id uuid,
    p_audio_seconds integer,
    p_session_id text DEFAULT NULL::text
)
RETURNS jsonb
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $function$
DECLARE
    v_wallet RECORD;
    v_new_free_requests INT;
    v_new_balance NUMERIC(12, 2);
    v_credits_to_deduct NUMERIC(12, 2);
    v_is_free_request BOOLEAN;
BEGIN
    SELECT * INTO v_wallet
    FROM public.wallets
    WHERE user_id = p_user_id
    FOR UPDATE;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Wallet not found for user %', p_user_id;
    END IF;

    IF NOT v_wallet.is_active THEN
        RAISE EXCEPTION 'Wallet is deactivated';
    END IF;

    IF v_wallet.free_requests_left > 0 THEN
        v_is_free_request := TRUE;
        v_credits_to_deduct := 0.00;
        v_new_free_requests := v_wallet.free_requests_left - 1;
        v_new_balance := v_wallet.balance_credits;
    ELSE
        v_is_free_request := FALSE;
        v_credits_to_deduct := ROUND(GREATEST(0.10, (p_audio_seconds::NUMERIC / 60.0)), 2);

        IF v_wallet.balance_credits < v_credits_to_deduct THEN
            RAISE EXCEPTION 'INSUFFICIENT_CREDITS: Balance is % credits, required % credits',
                v_wallet.balance_credits, v_credits_to_deduct;
        END IF;

        v_new_free_requests := 0;
        v_new_balance := v_wallet.balance_credits - v_credits_to_deduct;
    END IF;

    UPDATE public.wallets
    SET balance_credits = v_new_balance,
        free_requests_left = v_new_free_requests,
        total_audio_seconds_used = total_audio_seconds_used + p_audio_seconds,
        total_requests_count = total_requests_count + 1,
        updated_at = NOW()
    WHERE user_id = p_user_id;

    INSERT INTO public.transactions (
        user_id,
        type,
        amount_credits,
        balance_after,
        free_requests_after,
        reference_id,
        description,
        metadata
    )
    VALUES (
        p_user_id,
        'usage_deduction',
        -v_credits_to_deduct,
        v_new_balance,
        v_new_free_requests,
        p_session_id,
        CASE
            WHEN v_is_free_request THEN 'Dictation session (Used free request)'
            ELSE 'Dictation session (' || p_audio_seconds || 's audio)'
        END,
        jsonb_build_object(
            'audio_seconds', p_audio_seconds,
            'is_free_request', v_is_free_request
        )
    );

    RETURN jsonb_build_object(
        'success', TRUE,
        'credits_deducted', v_credits_to_deduct,
        'balance_credits', v_new_balance,
        'free_requests_left', v_new_free_requests,
        'is_free_request', v_is_free_request
    );
END;
$function$;

CREATE OR REPLACE FUNCTION public.deduct_transform_usage(
    p_user_id uuid,
    p_mode text DEFAULT 'polish'::text,
    p_word_count integer DEFAULT 0,
    p_session_id text DEFAULT NULL::text
)
RETURNS jsonb
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $function$
DECLARE
    v_wallet RECORD;
    v_new_free_transforms INT;
    v_new_balance NUMERIC(12, 2);
    v_credits_to_deduct NUMERIC(12, 2);
    v_is_free BOOLEAN;
BEGIN
    SELECT * INTO v_wallet
    FROM public.wallets
    WHERE user_id = p_user_id
    FOR UPDATE;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Wallet not found for user %', p_user_id;
    END IF;

    IF NOT v_wallet.is_active THEN
        RAISE EXCEPTION 'Wallet is deactivated';
    END IF;

    IF v_wallet.free_transforms_left > 0 THEN
        v_is_free := TRUE;
        v_credits_to_deduct := 0.00;
        v_new_free_transforms := v_wallet.free_transforms_left - 1;
        v_new_balance := v_wallet.balance_credits;
    ELSE
        v_is_free := FALSE;
        v_credits_to_deduct := 0.10;

        IF v_wallet.balance_credits < v_credits_to_deduct THEN
            RAISE EXCEPTION 'INSUFFICIENT_CREDITS: Balance is % credits, required % credits for transform',
                v_wallet.balance_credits, v_credits_to_deduct;
        END IF;

        v_new_free_transforms := 0;
        v_new_balance := v_wallet.balance_credits - v_credits_to_deduct;
    END IF;

    UPDATE public.wallets
    SET balance_credits = v_new_balance,
        free_transforms_left = v_new_free_transforms,
        total_transforms_count = total_transforms_count + 1,
        updated_at = NOW()
    WHERE user_id = p_user_id;

    INSERT INTO public.transactions (
        user_id,
        type,
        amount_credits,
        balance_after,
        free_requests_after,
        reference_id,
        description,
        metadata
    )
    VALUES (
        p_user_id,
        'usage_deduction',
        -v_credits_to_deduct,
        v_new_balance,
        v_wallet.free_requests_left,
        p_session_id,
        CASE
            WHEN v_is_free THEN 'Style rewrite: ' || p_mode || ' (Free trial transform)'
            ELSE 'Style rewrite: ' || p_mode || ' (0.10 credits)'
        END,
        jsonb_build_object(
            'target_mode', p_mode,
            'word_count', p_word_count,
            'is_transform', TRUE,
            'is_free_transform', v_is_free
        )
    );

    RETURN jsonb_build_object(
        'success', TRUE,
        'credits_deducted', v_credits_to_deduct,
        'balance_credits', v_new_balance,
        'free_transforms_left', v_new_free_transforms,
        'free_requests_left', v_wallet.free_requests_left,
        'is_free_transform', v_is_free
    );
END;
$function$;

CREATE OR REPLACE FUNCTION public.admin_adjust_quota(
    p_admin_id uuid,
    p_target_user_id uuid,
    p_additional_requests integer DEFAULT 10
)
RETURNS jsonb
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $function$
BEGIN
    UPDATE public.wallets
    SET free_requests_left = free_requests_left + p_additional_requests,
        updated_at = NOW()
    WHERE user_id = p_target_user_id;

    INSERT INTO public.admin_audit_logs (admin_id, target_user_id, action, details)
    VALUES (p_admin_id, p_target_user_id, 'adjust_quota', jsonb_build_object('additional_requests', p_additional_requests));

    RETURN jsonb_build_object('success', TRUE, 'target_user_id', p_target_user_id);
END;
$function$;

CREATE OR REPLACE FUNCTION public.admin_approve_user(
    p_admin_id uuid,
    p_target_user_id uuid,
    p_quota_seconds integer DEFAULT 600
)
RETURNS jsonb
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $function$
BEGIN
    UPDATE public.profiles
    SET status = 'approved',
        approved_at = NOW(),
        updated_at = NOW()
    WHERE id = p_target_user_id;

    UPDATE public.wallets
    SET is_active = TRUE,
        free_requests_left = GREATEST(free_requests_left, 10),
        free_transforms_left = GREATEST(free_transforms_left, 25),
        updated_at = NOW()
    WHERE user_id = p_target_user_id;

    INSERT INTO public.admin_audit_logs (admin_id, target_user_id, action, details)
    VALUES (p_admin_id, p_target_user_id, 'approve_demo_access', jsonb_build_object('quota_seconds', p_quota_seconds));

    RETURN jsonb_build_object('success', TRUE, 'target_user_id', p_target_user_id, 'status', 'approved');
END;
$function$;

CREATE OR REPLACE FUNCTION public.admin_reject_user(
    p_admin_id uuid,
    p_target_user_id uuid
)
RETURNS jsonb
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $function$
BEGIN
    UPDATE public.profiles
    SET status = 'restricted',
        updated_at = NOW()
    WHERE id = p_target_user_id;

    UPDATE public.wallets
    SET is_active = FALSE,
        updated_at = NOW()
    WHERE user_id = p_target_user_id;

    INSERT INTO public.admin_audit_logs (admin_id, target_user_id, action, details)
    VALUES (p_admin_id, p_target_user_id, 'restrict_user', jsonb_build_object('status', 'restricted'));

    RETURN jsonb_build_object('success', TRUE, 'target_user_id', p_target_user_id, 'status', 'restricted');
END;
$function$;

-- 5. Revoke direct write access on wallets, transactions, admin_audit_logs from client roles
REVOKE INSERT, UPDATE, DELETE, TRUNCATE ON public.wallets FROM anon, authenticated;
REVOKE INSERT, UPDATE, DELETE, TRUNCATE ON public.transactions FROM anon, authenticated;
REVOKE INSERT, UPDATE, DELETE, TRUNCATE ON public.admin_audit_logs FROM anon, authenticated;

-- Ensure read access remains granted to authenticated users (row filtering enforced by RLS)
GRANT SELECT ON public.wallets TO authenticated;
GRANT SELECT ON public.transactions TO authenticated;

-- 6. Restrict profile writes to non-sensitive fields (SEC-02)
REVOKE UPDATE ON public.profiles FROM anon, authenticated;
GRANT UPDATE (full_name, avatar_url) ON public.profiles TO authenticated;

-- 7. Add defense-in-depth trigger preventing privilege escalation on profiles
CREATE OR REPLACE FUNCTION public.protect_profile_fields()
RETURNS TRIGGER
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $function$
BEGIN
    IF auth.role() IS NOT NULL AND auth.role() <> 'service_role' THEN
        IF NEW.role IS DISTINCT FROM OLD.role THEN
            RAISE EXCEPTION 'Permission denied: cannot modify profile role column';
        END IF;
        IF NEW.status IS DISTINCT FROM OLD.status THEN
            RAISE EXCEPTION 'Permission denied: cannot modify profile status column';
        END IF;
        IF NEW.approved_at IS DISTINCT FROM OLD.approved_at THEN
            RAISE EXCEPTION 'Permission denied: cannot modify profile approved_at column';
        END IF;
        IF NEW.id IS DISTINCT FROM OLD.id THEN
            RAISE EXCEPTION 'Permission denied: cannot modify profile id column';
        END IF;
        IF NEW.email IS DISTINCT FROM OLD.email THEN
            RAISE EXCEPTION 'Permission denied: cannot modify profile email column directly';
        END IF;
    END IF;
    NEW.updated_at := NOW();
    RETURN NEW;
END;
$function$;

DROP TRIGGER IF EXISTS protect_profile_fields_trigger ON public.profiles;
CREATE TRIGGER protect_profile_fields_trigger
    BEFORE UPDATE ON public.profiles
    FOR EACH ROW
    EXECUTE FUNCTION public.protect_profile_fields();

-- 8. Restrict RLS update policy on profiles
DROP POLICY IF EXISTS "Users can update own profile" ON public.profiles;
CREATE POLICY "Users can update own profile"
    ON public.profiles FOR UPDATE
    TO authenticated
    USING (auth.uid() = id)
    WITH CHECK (auth.uid() = id);
