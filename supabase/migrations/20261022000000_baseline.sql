-- Live Schema Baseline (Additions beyond 20261021133706_svaram_payg_schema)
-- Captures existing live database schema on project bphgqkpyuebnqaoosszg as of 2026-11-02

-- 1. Profiles additions (status, role, approval, platform)
ALTER TABLE public.profiles
    ADD COLUMN IF NOT EXISTS status TEXT DEFAULT 'pending_approval' NOT NULL,
    ADD COLUMN IF NOT EXISTS role TEXT DEFAULT 'user' NOT NULL,
    ADD COLUMN IF NOT EXISTS approved_at TIMESTAMPTZ,
    ADD COLUMN IF NOT EXISTS platform TEXT DEFAULT 'macOS';

CREATE INDEX IF NOT EXISTS idx_profiles_role ON public.profiles(role);
CREATE INDEX IF NOT EXISTS idx_profiles_status ON public.profiles(status);

-- 2. Wallets additions (free_transforms_left, total_transforms_count)
ALTER TABLE public.wallets
    ADD COLUMN IF NOT EXISTS free_transforms_left INT DEFAULT 20 NOT NULL,
    ADD COLUMN IF NOT EXISTS total_transforms_count INT DEFAULT 0 NOT NULL;

-- 3. Admin audit logs table
CREATE TABLE IF NOT EXISTS public.admin_audit_logs (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    admin_id UUID REFERENCES auth.users(id),
    target_user_id UUID REFERENCES public.profiles(id),
    action TEXT NOT NULL,
    details JSONB DEFAULT '{}'::jsonb NOT NULL,
    ip_address TEXT,
    created_at TIMESTAMPTZ DEFAULT NOW() NOT NULL
);

ALTER TABLE public.admin_audit_logs ENABLE ROW LEVEL SECURITY;

-- 4. Update handle_new_user trigger function to include free_transforms_left
CREATE OR REPLACE FUNCTION public.handle_new_user()
RETURNS trigger
LANGUAGE plpgsql
SECURITY DEFINER
AS $function$
DECLARE
    v_user_email TEXT;
BEGIN
    v_user_email := COALESCE(NEW.email, '');

    -- Insert into public.profiles
    INSERT INTO public.profiles (id, email, full_name, avatar_url)
    VALUES (
        NEW.id,
        v_user_email,
        COALESCE(NEW.raw_user_meta_data->>'full_name', NEW.raw_user_meta_data->>'name', ''),
        COALESCE(NEW.raw_user_meta_data->>'avatar_url', NEW.raw_user_meta_data->>'picture', '')
    )
    ON CONFLICT (id) DO NOTHING;

    -- Initialize Wallet with 10 Free Dictations, 20 Free Transforms, and 0.00 Credits
    INSERT INTO public.wallets (user_id, balance_credits, free_requests_left, free_transforms_left, total_audio_seconds_used, total_requests_count, total_transforms_count)
    VALUES (NEW.id, 0.00, 10, 20, 0, 0, 0)
    ON CONFLICT (user_id) DO NOTHING;

    -- Record signup welcome grant transaction
    INSERT INTO public.transactions (user_id, type, amount_credits, balance_after, free_requests_after, description)
    VALUES (NEW.id, 'signup_grant', 0.00, 0.00, 10, 'Welcome Grant: 10 Free Dictations + 20 Free Style Transforms');

    RETURN NEW;
END;
$function$;

-- 5. Admin functions
CREATE OR REPLACE FUNCTION public.admin_adjust_quota(p_admin_id uuid, p_target_user_id uuid, p_additional_requests integer DEFAULT 10)
RETURNS jsonb
LANGUAGE plpgsql
SECURITY DEFINER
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

CREATE OR REPLACE FUNCTION public.admin_approve_user(p_admin_id uuid, p_target_user_id uuid, p_quota_seconds integer DEFAULT 600)
RETURNS jsonb
LANGUAGE plpgsql
SECURITY DEFINER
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

CREATE OR REPLACE FUNCTION public.admin_reject_user(p_admin_id uuid, p_target_user_id uuid)
RETURNS jsonb
LANGUAGE plpgsql
SECURITY DEFINER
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

-- 6. Transform deduction function
CREATE OR REPLACE FUNCTION public.deduct_transform_usage(p_user_id uuid, p_mode text DEFAULT 'polish'::text, p_word_count integer DEFAULT 0, p_session_id text DEFAULT NULL::text)
RETURNS jsonb
LANGUAGE plpgsql
SECURITY DEFINER
AS $function$
DECLARE
    v_wallet RECORD;
    v_new_free_transforms INT;
    v_new_balance NUMERIC(12, 2);
    v_credits_to_deduct NUMERIC(12, 2);
    v_is_free BOOLEAN;
BEGIN
    -- Lock wallet row to prevent concurrent race conditions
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

    -- Priority 1: Use Free Transforms if available
    IF v_wallet.free_transforms_left > 0 THEN
        v_is_free := TRUE;
        v_credits_to_deduct := 0.00;
        v_new_free_transforms := v_wallet.free_transforms_left - 1;
        v_new_balance := v_wallet.balance_credits;
    ELSE
        -- Priority 2: Deduct 0.10 credits (10 paise = 6 seconds audio equivalent)
        v_is_free := FALSE;
        v_credits_to_deduct := 0.10;

        IF v_wallet.balance_credits < v_credits_to_deduct THEN
            RAISE EXCEPTION 'INSUFFICIENT_CREDITS: Balance is % credits, required % credits for transform',
                v_wallet.balance_credits, v_credits_to_deduct;
        END IF;

        v_new_free_transforms := 0;
        v_new_balance := v_wallet.balance_credits - v_credits_to_deduct;
    END IF;

    -- Update Wallet
    UPDATE public.wallets
    SET balance_credits = v_new_balance,
        free_transforms_left = v_new_free_transforms,
        total_transforms_count = total_transforms_count + 1,
        updated_at = NOW()
    WHERE user_id = p_user_id;

    -- Record Transaction in append-only ledger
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
