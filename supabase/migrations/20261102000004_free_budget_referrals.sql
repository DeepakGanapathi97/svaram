-- Migration 20261102000004_free_budget_referrals.sql
-- FND-07: Free-minute budget caps and referral accounting

-- 1. Table: free_minute_budget (One row per calendar month in Asia/Kolkata)
CREATE TABLE IF NOT EXISTS public.free_minute_budget (
    month_key TEXT PRIMARY KEY, -- 'YYYY-MM'
    trial_referral_cap_paise INT DEFAULT 500000 NOT NULL CHECK (trial_referral_cap_paise >= 0), -- ₹5,000 cap
    trial_referral_committed_paise INT DEFAULT 0 NOT NULL CHECK (trial_referral_committed_paise >= 0),
    trial_referral_spent_paise INT DEFAULT 0 NOT NULL CHECK (trial_referral_spent_paise >= 0),
    fallback_cap_paise INT DEFAULT 250000 NOT NULL CHECK (fallback_cap_paise >= 0), -- ₹2,500 fallback cap
    fallback_committed_paise INT DEFAULT 0 NOT NULL CHECK (fallback_committed_paise >= 0),
    fallback_spent_paise INT DEFAULT 0 NOT NULL CHECK (fallback_spent_paise >= 0),
    created_at TIMESTAMPTZ DEFAULT NOW() NOT NULL,
    updated_at TIMESTAMPTZ DEFAULT NOW() NOT NULL
);

-- 2. Profiles additions (referral code and referred_by attribution)
ALTER TABLE public.profiles
    ADD COLUMN IF NOT EXISTS referral_code TEXT UNIQUE,
    ADD COLUMN IF NOT EXISTS referred_by TEXT;

-- Generate unique 6-character referral code for existing profiles without one
CREATE OR REPLACE FUNCTION public.generate_referral_code()
RETURNS TEXT
LANGUAGE plpgsql
AS $$
DECLARE
    v_chars TEXT := '23456789ABCDEFGHJKLMNPQRSTUVWXYZ';
    v_code TEXT := '';
    v_i INT;
BEGIN
    FOR v_i IN 1..6 LOOP
        v_code := v_code || SUBSTR(v_chars, FLOOR(RANDOM() * LENGTH(v_chars) + 1)::INT, 1);
    END LOOP;
    RETURN v_code;
END;
$$;

UPDATE public.profiles
SET referral_code = public.generate_referral_code()
WHERE referral_code IS NULL;

-- 3. Table: referrals
CREATE TABLE IF NOT EXISTS public.referrals (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    referrer_id UUID NOT NULL REFERENCES public.profiles(id) ON DELETE CASCADE,
    referred_user_id UUID NOT NULL REFERENCES public.profiles(id) ON DELETE CASCADE,
    code_used TEXT NOT NULL,
    status TEXT DEFAULT 'signed_up' NOT NULL CHECK (status IN ('signed_up', 'rewarded', 'rejected')),
    reward_entry_id BIGINT REFERENCES public.ledger_entries(id),
    created_at TIMESTAMPTZ DEFAULT NOW() NOT NULL,
    rewarded_at TIMESTAMPTZ,
    CONSTRAINT uq_referrals_referred_user UNIQUE (referred_user_id)
);

CREATE INDEX IF NOT EXISTS idx_referrals_referrer_month ON public.referrals(referrer_id, created_at DESC);

-- 4. Enable Row Level Security
ALTER TABLE public.free_minute_budget ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.referrals ENABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Users can view own referral rows" ON public.referrals;
CREATE POLICY "Users can view own referral rows"
    ON public.referrals FOR SELECT
    USING (auth.uid() = referrer_id OR auth.uid() = referred_user_id);

-- 5. Helper function: get_or_create_monthly_budget
CREATE OR REPLACE FUNCTION public.get_or_create_monthly_budget(
    p_timestamp TIMESTAMPTZ DEFAULT NOW()
)
RETURNS public.free_minute_budget
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
    v_month_key TEXT;
    v_budget public.free_minute_budget;
BEGIN
    v_month_key := TO_CHAR(p_timestamp AT TIME ZONE 'Asia/Kolkata', 'YYYY-MM');

    SELECT * INTO v_budget FROM public.free_minute_budget WHERE month_key = v_month_key FOR UPDATE;
    IF NOT FOUND THEN
        INSERT INTO public.free_minute_budget (month_key)
        VALUES (v_month_key)
        ON CONFLICT (month_key) DO NOTHING;

        SELECT * INTO v_budget FROM public.free_minute_budget WHERE month_key = v_month_key FOR UPDATE;
    END IF;

    RETURN v_budget;
END;
$$;

-- 6. Updated grant_trial with budget cap enforcement
CREATE OR REPLACE FUNCTION public.grant_trial(
    p_user_id UUID,
    p_granted_by UUID DEFAULT NULL
)
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
    v_wallet RECORD;
    v_budget public.free_minute_budget;
    v_grant_seconds INT := 3600; -- 60 minutes trial standard
    v_cost_paise INT := 300;     -- Projected compute cost: 300 paise (₹3.00)
    v_is_fallback BOOLEAN := FALSE;
    v_expires_at TIMESTAMPTZ;
BEGIN
    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = p_user_id FOR UPDATE;
    IF NOT FOUND THEN
        RETURN jsonb_build_object('status', 'error', 'code', 'WALLET_NOT_FOUND');
    END IF;

    -- Idempotency check: grant trial only once per user
    IF EXISTS (
        SELECT 1 FROM public.ledger_entries
        WHERE user_id = p_user_id AND kind = 'trial_grant'
    ) THEN
        RETURN jsonb_build_object(
            'status', 'already_granted',
            'trial_seconds', v_wallet.trial_seconds,
            'trial_expires_at', v_wallet.trial_expires_at
        );
    END IF;

    -- Check and commit monthly budget
    v_budget := public.get_or_create_monthly_budget(NOW());

    IF (v_budget.trial_referral_committed_paise + v_budget.trial_referral_spent_paise + v_cost_paise) <= v_budget.trial_referral_cap_paise THEN
        -- Standard 60-minute grant
        v_grant_seconds := 3600;
        v_cost_paise := 300;
        UPDATE public.free_minute_budget
        SET trial_referral_committed_paise = trial_referral_committed_paise + v_cost_paise,
            updated_at = NOW()
        WHERE month_key = v_budget.month_key;
    ELSIF (v_budget.fallback_committed_paise + v_budget.fallback_spent_paise + 50) <= v_budget.fallback_cap_paise THEN
        -- Fallback 10-minute grant
        v_grant_seconds := 600;
        v_cost_paise := 50;
        v_is_fallback := TRUE;
        UPDATE public.free_minute_budget
        SET fallback_committed_paise = fallback_committed_paise + v_cost_paise,
            updated_at = NOW()
        WHERE month_key = v_budget.month_key;
    ELSE
        -- Both budget caps exhausted
        RETURN jsonb_build_object(
            'status', 'refused',
            'code', 'BUDGET_EXHAUSTED',
            'reason', 'Monthly trial budget cap reached'
        );
    END IF;

    v_expires_at := NOW() + INTERVAL '30 days';

    UPDATE public.wallets
    SET trial_seconds = trial_seconds + v_grant_seconds,
        trial_expires_at = v_expires_at,
        updated_at = NOW()
    WHERE user_id = p_user_id;

    INSERT INTO public.ledger_entries (
        user_id, kind, bucket, seconds_delta,
        trial_balance_after, paid_balance_after,
        idempotency_key, reference_id, actor_id, metadata
    ) VALUES (
        p_user_id, 'trial_grant', 'trial', v_grant_seconds,
        v_wallet.trial_seconds + v_grant_seconds, v_wallet.paid_seconds,
        p_user_id::TEXT, 'trial_grant', p_granted_by,
        jsonb_build_object(
            'duration_minutes', v_grant_seconds / 60,
            'is_fallback', v_is_fallback,
            'committed_paise', v_cost_paise,
            'expires_at', v_expires_at
        )
    );

    RETURN jsonb_build_object(
        'status', 'granted',
        'trial_seconds', v_wallet.trial_seconds + v_grant_seconds,
        'is_fallback', v_is_fallback,
        'trial_expires_at', v_expires_at
    );
END;
$$;

-- 7. Referral reward function
CREATE OR REPLACE FUNCTION public.reward_referral(
    p_referred_user_id UUID
)
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
    v_ref RECORD;
    v_referrer_wallet RECORD;
    v_budget public.free_minute_budget;
    v_month_start TIMESTAMPTZ;
    v_month_rewards_count INT;
    v_reward_seconds INT := 900; -- 15 minutes
    v_cost_paise INT := 75;      -- 75 paise projected compute cost
    v_entry_id BIGINT;
BEGIN
    SELECT * INTO v_ref FROM public.referrals WHERE referred_user_id = p_referred_user_id FOR UPDATE;
    IF NOT FOUND THEN
        RETURN jsonb_build_object('status', 'none', 'reason', 'Not a referred user');
    END IF;

    IF v_ref.status = 'rewarded' THEN
        RETURN jsonb_build_object('status', 'already_rewarded');
    END IF;

    -- Check referrer monthly limit (max 20 rewards per referrer per month in IST)
    v_month_start := DATE_TRUNC('month', NOW() AT TIME ZONE 'Asia/Kolkata') AT TIME ZONE 'Asia/Kolkata';

    SELECT COUNT(*) INTO v_month_rewards_count
    FROM public.referrals
    WHERE referrer_id = v_ref.referrer_id
      AND status = 'rewarded'
      AND rewarded_at >= v_month_start;

    IF v_month_rewards_count >= 20 THEN
        UPDATE public.referrals SET status = 'rejected' WHERE id = v_ref.id;
        RETURN jsonb_build_object('status', 'refused', 'code', 'REFERRER_MONTHLY_LIMIT');
    END IF;

    -- Check budget commitment
    v_budget := public.get_or_create_monthly_budget(NOW());
    IF (v_budget.trial_referral_committed_paise + v_budget.trial_referral_spent_paise + v_cost_paise) > v_budget.trial_referral_cap_paise THEN
        RETURN jsonb_build_object('status', 'refused', 'code', 'BUDGET_EXHAUSTED');
    END IF;

    SELECT * INTO v_referrer_wallet FROM public.wallets WHERE user_id = v_ref.referrer_id FOR UPDATE;
    IF NOT FOUND THEN
        RETURN jsonb_build_object('status', 'error', 'code', 'REFERRER_WALLET_NOT_FOUND');
    END IF;

    -- Commit budget
    UPDATE public.free_minute_budget
    SET trial_referral_committed_paise = trial_referral_committed_paise + v_cost_paise,
        updated_at = NOW()
    WHERE month_key = v_budget.month_key;

    -- Grant 15 minutes to referrer
    UPDATE public.wallets
    SET trial_seconds = trial_seconds + v_reward_seconds,
        updated_at = NOW()
    WHERE user_id = v_ref.referrer_id;

    INSERT INTO public.ledger_entries (
        user_id, kind, bucket, seconds_delta,
        trial_balance_after, paid_balance_after,
        idempotency_key, reference_id, metadata
    ) VALUES (
        v_ref.referrer_id, 'referral_grant', 'trial', v_reward_seconds,
        v_referrer_wallet.trial_seconds + v_reward_seconds, v_referrer_wallet.paid_seconds,
        'ref_reward_' || p_referred_user_id::TEXT, v_ref.id::TEXT,
        jsonb_build_object('referred_user_id', p_referred_user_id, 'reward_minutes', 15)
    )
    RETURNING id INTO v_entry_id;

    UPDATE public.referrals
    SET status = 'rewarded',
        reward_entry_id = v_entry_id,
        rewarded_at = NOW()
    WHERE id = v_ref.id;

    RETURN jsonb_build_object(
        'status', 'rewarded',
        'referrer_id', v_ref.referrer_id,
        'reward_seconds', v_reward_seconds
    );
END;
$$;

-- Connect credit_topup to trigger referral reward on first paid topup
CREATE OR REPLACE FUNCTION public.credit_topup(
    p_order_id TEXT,
    p_payment_id TEXT,
    p_amount_paise INT
)
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
    v_topup RECORD;
    v_wallet RECORD;
    v_new_paid INT;
    v_is_first_topup BOOLEAN := FALSE;
BEGIN
    SELECT * INTO v_topup FROM public.topups WHERE razorpay_order_id = p_order_id FOR UPDATE;
    IF NOT FOUND THEN
        RETURN jsonb_build_object('status', 'error', 'code', 'TOPUP_NOT_FOUND');
    END IF;

    IF v_topup.status = 'paid' THEN
        RETURN jsonb_build_object('status', 'already_credited', 'order_id', p_order_id);
    END IF;

    IF v_topup.amount_paise <> p_amount_paise THEN
        RETURN jsonb_build_object('status', 'error', 'code', 'AMOUNT_MISMATCH');
    END IF;

    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = v_topup.user_id FOR UPDATE;
    IF NOT FOUND THEN
        RETURN jsonb_build_object('status', 'error', 'code', 'WALLET_NOT_FOUND');
    END IF;

    -- Check if this is the user's first paid topup
    IF NOT EXISTS (
        SELECT 1 FROM public.topups
        WHERE user_id = v_topup.user_id AND status = 'paid' AND id <> v_topup.id
    ) THEN
        v_is_first_topup := TRUE;
    END IF;

    v_new_paid := v_wallet.paid_seconds + v_topup.seconds_to_credit;

    UPDATE public.wallets
    SET paid_seconds = v_new_paid,
        updated_at = NOW()
    WHERE user_id = v_topup.user_id;

    UPDATE public.topups
    SET status = 'paid',
        razorpay_payment_id = p_payment_id,
        paid_at = NOW(),
        updated_at = NOW()
    WHERE id = v_topup.id;

    INSERT INTO public.ledger_entries (
        user_id, kind, bucket, seconds_delta, amount_paise,
        trial_balance_after, paid_balance_after,
        idempotency_key, reference_id, metadata
    ) VALUES (
        v_topup.user_id, 'topup', 'paid', v_topup.seconds_to_credit, p_amount_paise,
        v_wallet.trial_seconds, v_new_paid,
        p_payment_id, v_topup.id::TEXT,
        jsonb_build_object('order_id', p_order_id, 'payment_id', p_payment_id, 'first_topup', v_is_first_topup)
    );

    -- If this is the referred user's first paid top-up, trigger referral reward
    IF v_is_first_topup THEN
        PERFORM public.reward_referral(v_topup.user_id);
    END IF;

    RETURN jsonb_build_object(
        'status', 'credited',
        'seconds_credited', v_topup.seconds_to_credit,
        'paid_seconds', v_new_paid
    );
END;
$$;

-- Revoke execute from public, anon, authenticated; grant to service_role only
REVOKE EXECUTE ON FUNCTION public.get_or_create_monthly_budget(TIMESTAMPTZ) FROM public, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.get_or_create_monthly_budget(TIMESTAMPTZ) TO service_role;

REVOKE EXECUTE ON FUNCTION public.reward_referral(UUID) FROM public, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.reward_referral(UUID) TO service_role;
