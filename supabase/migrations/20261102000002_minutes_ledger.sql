-- Migration 20261102000002_minutes_ledger.sql
-- FND-06: Minutes Ledger, Prepaid Wallet, Pricing, Topups, and Secure RPCs

-- 1. Update public.wallets to support seconds-based ledger & trial bucket
ALTER TABLE public.wallets
    ADD COLUMN IF NOT EXISTS trial_seconds INT DEFAULT 0 NOT NULL CHECK (trial_seconds >= 0),
    ADD COLUMN IF NOT EXISTS paid_seconds INT DEFAULT 0 NOT NULL,
    ADD COLUMN IF NOT EXISTS status TEXT DEFAULT 'active' NOT NULL CHECK (status IN ('active', 'suspended', 'closed')),
    ADD COLUMN IF NOT EXISTS trial_expires_at TIMESTAMPTZ;

-- 2. Create public.ledger_entries (Append-only)
CREATE TABLE IF NOT EXISTS public.ledger_entries (
    id BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    user_id UUID NOT NULL REFERENCES public.profiles(id) ON DELETE CASCADE,
    kind TEXT NOT NULL CHECK (kind IN (
        'trial_grant',
        'trial_expiry',
        'referral_grant',
        'founding_credit',
        'topup',
        'usage',
        'usage_reversal',
        'refund',
        'adjustment',
        'price_cut'
    )),
    bucket TEXT NOT NULL CHECK (bucket IN ('trial', 'paid')),
    seconds_delta INT NOT NULL,
    amount_paise INT,
    trial_balance_after INT NOT NULL DEFAULT 0,
    paid_balance_after INT NOT NULL DEFAULT 0,
    idempotency_key TEXT NOT NULL,
    reference_id TEXT,
    metadata JSONB DEFAULT '{}'::jsonb NOT NULL,
    actor_id UUID REFERENCES public.profiles(id),
    reason TEXT,
    created_at TIMESTAMPTZ DEFAULT NOW() NOT NULL,
    CONSTRAINT uq_ledger_entries_kind_bucket_key UNIQUE (kind, bucket, idempotency_key)
);

CREATE INDEX IF NOT EXISTS idx_ledger_entries_user_created ON public.ledger_entries(user_id, created_at DESC);
CREATE INDEX IF NOT EXISTS idx_ledger_entries_reference ON public.ledger_entries(reference_id);

-- 3. Create public.pricing table (Rupee & seconds rules as data, not hardcoded)
CREATE TABLE IF NOT EXISTS public.pricing (
    id TEXT PRIMARY KEY,
    seconds_per_rupee INT DEFAULT 60 NOT NULL CHECK (seconds_per_rupee > 0),
    min_topup_paise INT DEFAULT 1000 NOT NULL CHECK (min_topup_paise >= 1000),
    max_single_topup_paise INT DEFAULT 1000000 NOT NULL CHECK (max_single_topup_paise <= 1000000),
    price_lock_date DATE DEFAULT '2028-01-01' NOT NULL,
    transform_tokens_per_second INT DEFAULT 20 NOT NULL CHECK (transform_tokens_per_second > 0),
    is_active BOOLEAN DEFAULT TRUE NOT NULL,
    effective_from TIMESTAMPTZ DEFAULT NOW() NOT NULL,
    created_at TIMESTAMPTZ DEFAULT NOW() NOT NULL
);

-- Seed initial pricing row (1 INR = 60 seconds / ₹1 per minute locked to 2028-01-01)
INSERT INTO public.pricing (id, seconds_per_rupee, min_topup_paise, max_single_topup_paise, price_lock_date, transform_tokens_per_second, is_active)
VALUES ('v1_inr_1', 60, 1000, 1000000, '2028-01-01', 20, TRUE)
ON CONFLICT (id) DO NOTHING;

-- 4. Create public.topups table (Razorpay orders and payments)
CREATE TABLE IF NOT EXISTS public.topups (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id UUID NOT NULL REFERENCES public.profiles(id) ON DELETE CASCADE,
    amount_paise INT NOT NULL CHECK (amount_paise >= 1000),
    gst_portion_paise INT NOT NULL,
    seconds_to_credit INT NOT NULL CHECK (seconds_to_credit > 0),
    razorpay_order_id TEXT NOT NULL UNIQUE,
    razorpay_payment_id TEXT UNIQUE,
    status TEXT DEFAULT 'created' NOT NULL CHECK (status IN ('created', 'paid', 'failed', 'refunded')),
    metadata JSONB DEFAULT '{}'::jsonb NOT NULL,
    created_at TIMESTAMPTZ DEFAULT NOW() NOT NULL,
    updated_at TIMESTAMPTZ DEFAULT NOW() NOT NULL,
    paid_at TIMESTAMPTZ
);

CREATE INDEX IF NOT EXISTS idx_topups_user_created ON public.topups(user_id, created_at DESC);
CREATE INDEX IF NOT EXISTS idx_topups_order_id ON public.topups(razorpay_order_id);

-- 5. Enable Row-Level Security
ALTER TABLE public.ledger_entries ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.pricing ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.topups ENABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Users can view own ledger entries" ON public.ledger_entries;
CREATE POLICY "Users can view own ledger entries"
    ON public.ledger_entries FOR SELECT
    USING (auth.uid() = user_id);

DROP POLICY IF EXISTS "Anyone can read active pricing" ON public.pricing;
CREATE POLICY "Anyone can read active pricing"
    ON public.pricing FOR SELECT
    USING (is_active = TRUE);

DROP POLICY IF EXISTS "Users can view own topups" ON public.topups;
CREATE POLICY "Users can view own topups"
    ON public.topups FOR SELECT
    USING (auth.uid() = user_id);

-- 6. Backfill existing data (Q-02 Decision)
-- Convert existing balance_credits to paid_seconds (1 credit = 60 seconds)
UPDATE public.wallets
SET paid_seconds = ROUND(balance_credits * 60)
WHERE paid_seconds = 0 AND balance_credits > 0;

-- =========================================================================
-- 7. SECURE SERVICE_ROLE FUNCTIONS (search_path='', row locks, idempotency)
-- =========================================================================

-- Function 7.1: grant_trial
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
    v_grant_seconds INT := 3600; -- 60 minutes trial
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
        p_user_id::TEXT, 'initial_trial_grant', p_granted_by,
        jsonb_build_object('duration_minutes', 60, 'expires_at', v_expires_at)
    );

    RETURN jsonb_build_object(
        'status', 'granted',
        'trial_seconds', v_wallet.trial_seconds + v_grant_seconds,
        'trial_expires_at', v_expires_at
    );
END;
$$;

-- Function 7.2: begin_dictation
CREATE OR REPLACE FUNCTION public.begin_dictation(
    p_user_id UUID,
    p_dictation_id UUID,
    p_estimated_seconds INT,
    p_grace_seconds INT DEFAULT 60
)
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
    v_wallet RECORD;
    v_profile RECORD;
    v_from_trial INT := 0;
    v_from_paid INT := 0;
    v_new_trial INT;
    v_new_paid INT;
BEGIN
    IF p_estimated_seconds IS NULL OR p_estimated_seconds <= 0 THEN
        RETURN jsonb_build_object('status', 'refused', 'code', 'INVALID_SECONDS');
    END IF;

    SELECT * INTO v_profile FROM public.profiles WHERE id = p_user_id;
    IF NOT FOUND THEN
        RETURN jsonb_build_object('status', 'refused', 'code', 'USER_NOT_FOUND');
    END IF;

    IF v_profile.status = 'pending_approval' THEN
        RETURN jsonb_build_object('status', 'refused', 'code', 'ACCOUNT_PENDING');
    ELSIF v_profile.status = 'suspended' THEN
        RETURN jsonb_build_object('status', 'refused', 'code', 'ACCOUNT_SUSPENDED');
    END IF;

    -- Idempotency check: if dictation was already started, return original outcome without re-charging
    IF EXISTS (
        SELECT 1 FROM public.ledger_entries
        WHERE kind = 'usage' AND idempotency_key = p_dictation_id::TEXT
    ) THEN
        SELECT * INTO v_wallet FROM public.wallets WHERE user_id = p_user_id;
        RETURN jsonb_build_object(
            'status', 'proceed',
            'replayed', TRUE,
            'dictation_id', p_dictation_id,
            'available_seconds', GREATEST(v_wallet.trial_seconds + v_wallet.paid_seconds, 0)
        );
    END IF;

    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = p_user_id FOR UPDATE;
    IF NOT FOUND OR v_wallet.status <> 'active' THEN
        RETURN jsonb_build_object('status', 'refused', 'code', 'WALLET_INACTIVE');
    END IF;

    -- Check trial expiration
    IF v_wallet.trial_expires_at IS NOT NULL AND v_wallet.trial_expires_at < NOW() AND v_wallet.trial_seconds > 0 THEN
        INSERT INTO public.ledger_entries (
            user_id, kind, bucket, seconds_delta,
            trial_balance_after, paid_balance_after,
            idempotency_key, reference_id
        ) VALUES (
            p_user_id, 'trial_expiry', 'trial', -v_wallet.trial_seconds,
            0, v_wallet.paid_seconds,
            'expiry_' || p_dictation_id::TEXT, p_dictation_id::TEXT
        );
        v_wallet.trial_seconds := 0;
    END IF;

    -- Balance check including grace seconds
    IF (v_wallet.trial_seconds + v_wallet.paid_seconds + p_grace_seconds) < p_estimated_seconds THEN
        RETURN jsonb_build_object(
            'status', 'refused',
            'code', 'INSUFFICIENT_BALANCE',
            'available_seconds', GREATEST(v_wallet.trial_seconds + v_wallet.paid_seconds, 0)
        );
    END IF;

    -- Calculate bucket split: drain trial first, then paid
    v_from_trial := LEAST(v_wallet.trial_seconds, p_estimated_seconds);
    v_from_paid := p_estimated_seconds - v_from_trial;

    v_new_trial := v_wallet.trial_seconds - v_from_trial;
    v_new_paid := v_wallet.paid_seconds - v_from_paid;

    UPDATE public.wallets
    SET trial_seconds = v_new_trial,
        paid_seconds = v_new_paid,
        total_audio_seconds_used = total_audio_seconds_used + p_estimated_seconds,
        total_requests_count = total_requests_count + 1,
        updated_at = NOW()
    WHERE user_id = p_user_id;

    -- Record ledger entries
    IF v_from_trial > 0 THEN
        INSERT INTO public.ledger_entries (
            user_id, kind, bucket, seconds_delta,
            trial_balance_after, paid_balance_after,
            idempotency_key, reference_id, metadata
        ) VALUES (
            p_user_id, 'usage', 'trial', -v_from_trial,
            v_new_trial, v_wallet.paid_seconds,
            p_dictation_id::TEXT, p_dictation_id::TEXT,
            jsonb_build_object('estimated_seconds', p_estimated_seconds)
        );
    END IF;

    IF v_from_paid > 0 THEN
        INSERT INTO public.ledger_entries (
            user_id, kind, bucket, seconds_delta,
            trial_balance_after, paid_balance_after,
            idempotency_key, reference_id, metadata
        ) VALUES (
            p_user_id, 'usage', 'paid', -v_from_paid,
            v_new_trial, v_new_paid,
            p_dictation_id::TEXT, p_dictation_id::TEXT,
            jsonb_build_object('estimated_seconds', p_estimated_seconds)
        );
    END IF;

    RETURN jsonb_build_object(
        'status', 'proceed',
        'replayed', FALSE,
        'dictation_id', p_dictation_id,
        'billed_seconds', p_estimated_seconds,
        'from_trial', v_from_trial,
        'from_paid', v_from_paid,
        'remaining_trial', v_new_trial,
        'remaining_paid', v_new_paid,
        'available_seconds', v_new_trial + v_new_paid
    );
END;
$$;

-- Function 7.3: reverse_dictation
CREATE OR REPLACE FUNCTION public.reverse_dictation(
    p_dictation_id UUID,
    p_reason TEXT DEFAULT NULL
)
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
    v_usage RECORD;
    v_wallet RECORD;
    v_user_id UUID;
    v_reversed_total INT := 0;
BEGIN
    -- Idempotency check: if already reversed, return immediately
    IF EXISTS (
        SELECT 1 FROM public.ledger_entries
        WHERE kind = 'usage_reversal' AND idempotency_key = p_dictation_id::TEXT
    ) THEN
        RETURN jsonb_build_object('status', 'already_reversed', 'dictation_id', p_dictation_id);
    END IF;

    SELECT user_id INTO v_user_id
    FROM public.ledger_entries
    WHERE kind = 'usage' AND idempotency_key = p_dictation_id::TEXT
    LIMIT 1;

    IF NOT FOUND THEN
        RETURN jsonb_build_object('status', 'not_found', 'dictation_id', p_dictation_id);
    END IF;

    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = v_user_id FOR UPDATE;

    FOR v_usage IN
        SELECT bucket, seconds_delta
        FROM public.ledger_entries
        WHERE kind = 'usage' AND idempotency_key = p_dictation_id::TEXT
    LOOP
        IF v_usage.bucket = 'trial' THEN
            v_wallet.trial_seconds := v_wallet.trial_seconds + ABS(v_usage.seconds_delta);
            INSERT INTO public.ledger_entries (
                user_id, kind, bucket, seconds_delta,
                trial_balance_after, paid_balance_after,
                idempotency_key, reference_id, reason
            ) VALUES (
                v_user_id, 'usage_reversal', 'trial', ABS(v_usage.seconds_delta),
                v_wallet.trial_seconds, v_wallet.paid_seconds,
                p_dictation_id::TEXT, p_dictation_id::TEXT, p_reason
            );
        ELSE
            v_wallet.paid_seconds := v_wallet.paid_seconds + ABS(v_usage.seconds_delta);
            INSERT INTO public.ledger_entries (
                user_id, kind, bucket, seconds_delta,
                trial_balance_after, paid_balance_after,
                idempotency_key, reference_id, reason
            ) VALUES (
                v_user_id, 'usage_reversal', 'paid', ABS(v_usage.seconds_delta),
                v_wallet.trial_seconds, v_wallet.paid_seconds,
                p_dictation_id::TEXT, p_dictation_id::TEXT, p_reason
            );
        END IF;
        v_reversed_total := v_reversed_total + ABS(v_usage.seconds_delta);
    END LOOP;

    UPDATE public.wallets
    SET trial_seconds = v_wallet.trial_seconds,
        paid_seconds = v_wallet.paid_seconds,
        total_audio_seconds_used = GREATEST(0, total_audio_seconds_used - v_reversed_total),
        updated_at = NOW()
    WHERE user_id = v_user_id;

    RETURN jsonb_build_object(
        'status', 'reversed',
        'dictation_id', p_dictation_id,
        'reversed_seconds', v_reversed_total,
        'remaining_trial', v_wallet.trial_seconds,
        'remaining_paid', v_wallet.paid_seconds
    );
END;
$$;

-- Function 7.4: complete_dictation
CREATE OR REPLACE FUNCTION public.complete_dictation(
    p_dictation_id UUID,
    p_telemetry JSONB DEFAULT '{}'::jsonb
)
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
BEGIN
    UPDATE public.ledger_entries
    SET metadata = metadata || p_telemetry
    WHERE idempotency_key = p_dictation_id::TEXT;

    RETURN jsonb_build_object('status', 'completed', 'dictation_id', p_dictation_id);
END;
$$;

-- Function 7.5: charge_transform
CREATE OR REPLACE FUNCTION public.charge_transform(
    p_user_id UUID,
    p_transform_id UUID,
    p_output_tokens INT
)
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
    v_wallet RECORD;
    v_rate INT := 20;
    v_seconds INT;
BEGIN
    IF EXISTS (
        SELECT 1 FROM public.ledger_entries
        WHERE kind = 'usage' AND idempotency_key = p_transform_id::TEXT
    ) THEN
        RETURN jsonb_build_object('status', 'replayed', 'transform_id', p_transform_id);
    END IF;

    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = p_user_id FOR UPDATE;
    IF NOT FOUND OR v_wallet.status <> 'active' THEN
        RETURN jsonb_build_object('status', 'refused', 'code', 'WALLET_INACTIVE');
    END IF;

    -- Free while user still has trial seconds
    IF v_wallet.trial_seconds > 0 THEN
        UPDATE public.wallets
        SET total_transforms_count = total_transforms_count + 1,
            updated_at = NOW()
        WHERE user_id = p_user_id;

        RETURN jsonb_build_object('status', 'free_trial_transform', 'seconds_charged', 0);
    END IF;

    -- 1 second per 20 output tokens, minimum 1 second
    v_seconds := GREATEST(1, CEIL(COALESCE(p_output_tokens, 1)::NUMERIC / v_rate::NUMERIC)::INT);

    IF v_wallet.paid_seconds < v_seconds THEN
        RETURN jsonb_build_object('status', 'refused', 'code', 'INSUFFICIENT_BALANCE');
    END IF;

    UPDATE public.wallets
    SET paid_seconds = paid_seconds - v_seconds,
        total_transforms_count = total_transforms_count + 1,
        updated_at = NOW()
    WHERE user_id = p_user_id;

    INSERT INTO public.ledger_entries (
        user_id, kind, bucket, seconds_delta,
        trial_balance_after, paid_balance_after,
        idempotency_key, reference_id, metadata
    ) VALUES (
        p_user_id, 'usage', 'paid', -v_seconds,
        v_wallet.trial_seconds, v_wallet.paid_seconds - v_seconds,
        p_transform_id::TEXT, p_transform_id::TEXT,
        jsonb_build_object('type', 'transform', 'output_tokens', p_output_tokens)
    );

    RETURN jsonb_build_object(
        'status', 'charged',
        'seconds_charged', v_seconds,
        'remaining_paid', v_wallet.paid_seconds - v_seconds
    );
END;
$$;

-- Function 7.6: credit_topup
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
        jsonb_build_object('order_id', p_order_id, 'payment_id', p_payment_id)
    );

    RETURN jsonb_build_object(
        'status', 'credited',
        'seconds_credited', v_topup.seconds_to_credit,
        'paid_seconds', v_new_paid
    );
END;
$$;

-- Function 7.7: refund_topup
CREATE OR REPLACE FUNCTION public.refund_topup(
    p_payment_id TEXT,
    p_refund_id TEXT,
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
    v_seconds_to_debit INT;
    v_new_paid INT;
BEGIN
    SELECT * INTO v_topup FROM public.topups WHERE razorpay_payment_id = p_payment_id FOR UPDATE;
    IF NOT FOUND THEN
        RETURN jsonb_build_object('status', 'error', 'code', 'PAYMENT_NOT_FOUND');
    END IF;

    IF EXISTS (
        SELECT 1 FROM public.ledger_entries
        WHERE kind = 'refund' AND idempotency_key = p_refund_id
    ) THEN
        RETURN jsonb_build_object('status', 'already_refunded', 'refund_id', p_refund_id);
    END IF;

    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = v_topup.user_id FOR UPDATE;

    v_seconds_to_debit := ROUND((p_amount_paise::NUMERIC / v_topup.amount_paise::NUMERIC) * v_topup.seconds_to_credit::NUMERIC)::INT;
    v_new_paid := v_wallet.paid_seconds - v_seconds_to_debit;

    UPDATE public.wallets
    SET paid_seconds = v_new_paid,
        updated_at = NOW()
    WHERE user_id = v_topup.user_id;

    UPDATE public.topups
    SET status = 'refunded',
        updated_at = NOW()
    WHERE id = v_topup.id;

    INSERT INTO public.ledger_entries (
        user_id, kind, bucket, seconds_delta, amount_paise,
        trial_balance_after, paid_balance_after,
        idempotency_key, reference_id, metadata
    ) VALUES (
        v_topup.user_id, 'refund', 'paid', -v_seconds_to_debit, -p_amount_paise,
        v_wallet.trial_seconds, v_new_paid,
        p_refund_id, v_topup.id::TEXT,
        jsonb_build_object('payment_id', p_payment_id, 'refund_id', p_refund_id)
    );

    RETURN jsonb_build_object(
        'status', 'refunded',
        'seconds_debited', v_seconds_to_debit,
        'paid_seconds', v_new_paid
    );
END;
$$;

-- Function 7.8: admin_adjust
CREATE OR REPLACE FUNCTION public.admin_adjust(
    p_actor_id UUID,
    p_user_id UUID,
    p_seconds INT,
    p_reason TEXT,
    p_idempotency_key TEXT
)
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
    v_wallet RECORD;
    v_new_paid INT;
BEGIN
    IF p_reason IS NULL OR LENGTH(TRIM(p_reason)) < 3 THEN
        RETURN jsonb_build_object('status', 'error', 'code', 'REASON_REQUIRED');
    END IF;

    -- Strict cap: max 12,000 seconds (₹200 / 200 minutes) per adjustment call
    IF ABS(p_seconds) > 12000 THEN
        RETURN jsonb_build_object('status', 'error', 'code', 'EXCEEDS_MAX_ADJUSTMENT');
    END IF;

    IF EXISTS (
        SELECT 1 FROM public.ledger_entries
        WHERE kind = 'adjustment' AND idempotency_key = p_idempotency_key
    ) THEN
        SELECT * INTO v_wallet FROM public.wallets WHERE user_id = p_user_id;
        RETURN jsonb_build_object('status', 'already_applied', 'paid_seconds', v_wallet.paid_seconds);
    END IF;

    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = p_user_id FOR UPDATE;
    IF NOT FOUND THEN
        RETURN jsonb_build_object('status', 'error', 'code', 'WALLET_NOT_FOUND');
    END IF;

    v_new_paid := v_wallet.paid_seconds + p_seconds;

    UPDATE public.wallets
    SET paid_seconds = v_new_paid,
        updated_at = NOW()
    WHERE user_id = p_user_id;

    INSERT INTO public.ledger_entries (
        user_id, kind, bucket, seconds_delta,
        trial_balance_after, paid_balance_after,
        idempotency_key, actor_id, reason
    ) VALUES (
        p_user_id, 'adjustment', 'paid', p_seconds,
        v_wallet.trial_seconds, v_new_paid,
        p_idempotency_key, p_actor_id, p_reason
    );

    INSERT INTO public.admin_audit_logs (
        admin_id, target_user_id, action, details
    ) VALUES (
        p_actor_id, p_user_id, 'wallet_adjustment',
        jsonb_build_object('seconds', p_seconds, 'reason', p_reason, 'idempotency_key', p_idempotency_key)
    );

    RETURN jsonb_build_object('status', 'adjusted', 'seconds', p_seconds, 'paid_seconds', v_new_paid);
END;
$$;

-- Function 7.9: expire_trials
CREATE OR REPLACE FUNCTION public.expire_trials()
RETURNS INT
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
    v_wallet RECORD;
    v_count INT := 0;
BEGIN
    FOR v_wallet IN
        SELECT user_id, trial_seconds, paid_seconds
        FROM public.wallets
        WHERE trial_expires_at IS NOT NULL
          AND trial_expires_at < NOW()
          AND trial_seconds > 0
        FOR UPDATE
    LOOP
        INSERT INTO public.ledger_entries (
            user_id, kind, bucket, seconds_delta,
            trial_balance_after, paid_balance_after,
            idempotency_key, reference_id
        ) VALUES (
            v_wallet.user_id, 'trial_expiry', 'trial', -v_wallet.trial_seconds,
            0, v_wallet.paid_seconds,
            'daily_expiry_' || v_wallet.user_id::TEXT || '_' || TO_CHAR(NOW(), 'YYYY-MM-DD'),
            'trial_expired'
        );

        UPDATE public.wallets
        SET trial_seconds = 0,
            updated_at = NOW()
        WHERE user_id = v_wallet.user_id;

        v_count := v_count + 1;
    END LOOP;

    RETURN v_count;
END;
$$;

-- Function 7.10: apply_price_cut
CREATE OR REPLACE FUNCTION public.apply_price_cut(
    p_new_pricing_id TEXT
)
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
    v_new_pricing RECORD;
    v_current_pricing RECORD;
    v_wallet RECORD;
    v_bonus_seconds INT;
    v_users_affected INT := 0;
BEGIN
    SELECT * INTO v_new_pricing FROM public.pricing WHERE id = p_new_pricing_id;
    IF NOT FOUND THEN
        RETURN jsonb_build_object('status', 'error', 'code', 'PRICING_NOT_FOUND');
    END IF;

    SELECT * INTO v_current_pricing FROM public.pricing WHERE is_active = TRUE LIMIT 1;

    -- Before 1 Jan 2028: Price per minute cannot rise (seconds per rupee cannot decrease)
    IF NOW() < v_new_pricing.price_lock_date AND v_new_pricing.seconds_per_rupee < v_current_pricing.seconds_per_rupee THEN
        RAISE EXCEPTION 'PRICE_PROMISE_VIOLATION: seconds_per_rupee cannot decrease before %', v_new_pricing.price_lock_date;
    END IF;

    -- If seconds per rupee increased (a price cut), credit existing paid balances proportionally
    IF v_new_pricing.seconds_per_rupee > v_current_pricing.seconds_per_rupee THEN
        FOR v_wallet IN
            SELECT user_id, paid_seconds, trial_seconds
            FROM public.wallets
            WHERE paid_seconds > 0
            FOR UPDATE
        LOOP
            v_bonus_seconds := FLOOR(v_wallet.paid_seconds::NUMERIC * ((v_new_pricing.seconds_per_rupee::NUMERIC / v_current_pricing.seconds_per_rupee::NUMERIC) - 1.0))::INT;
            IF v_bonus_seconds > 0 THEN
                UPDATE public.wallets
                SET paid_seconds = paid_seconds + v_bonus_seconds,
                    updated_at = NOW()
                WHERE user_id = v_wallet.user_id;

                INSERT INTO public.ledger_entries (
                    user_id, kind, bucket, seconds_delta,
                    trial_balance_after, paid_balance_after,
                    idempotency_key, reference_id, metadata
                ) VALUES (
                    v_wallet.user_id, 'price_cut', 'paid', v_bonus_seconds,
                    v_wallet.trial_seconds, v_wallet.paid_seconds + v_bonus_seconds,
                    p_new_pricing_id || '_' || v_wallet.user_id::TEXT, p_new_pricing_id,
                    jsonb_build_object('old_rate', v_current_pricing.seconds_per_rupee, 'new_rate', v_new_pricing.seconds_per_rupee)
                );

                v_users_affected := v_users_affected + 1;
            END IF;
        END LOOP;
    END IF;

    UPDATE public.pricing SET is_active = FALSE;
    UPDATE public.pricing SET is_active = TRUE WHERE id = p_new_pricing_id;

    RETURN jsonb_build_object('status', 'applied', 'users_rebalanced', v_users_affected);
END;
$$;

-- Revoke execute from public, anon, authenticated; grant to service_role only
REVOKE EXECUTE ON FUNCTION public.grant_trial(UUID, UUID) FROM public, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.grant_trial(UUID, UUID) TO service_role;

REVOKE EXECUTE ON FUNCTION public.begin_dictation(UUID, UUID, INT, INT) FROM public, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.begin_dictation(UUID, UUID, INT, INT) TO service_role;

REVOKE EXECUTE ON FUNCTION public.reverse_dictation(UUID, TEXT) FROM public, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.reverse_dictation(UUID, TEXT) TO service_role;

REVOKE EXECUTE ON FUNCTION public.complete_dictation(UUID, JSONB) FROM public, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.complete_dictation(UUID, JSONB) TO service_role;

REVOKE EXECUTE ON FUNCTION public.charge_transform(UUID, UUID, INT) FROM public, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.charge_transform(UUID, UUID, INT) TO service_role;

REVOKE EXECUTE ON FUNCTION public.credit_topup(TEXT, TEXT, INT) FROM public, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.credit_topup(TEXT, TEXT, INT) TO service_role;

REVOKE EXECUTE ON FUNCTION public.refund_topup(TEXT, TEXT, INT) FROM public, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.refund_topup(TEXT, TEXT, INT) TO service_role;

REVOKE EXECUTE ON FUNCTION public.admin_adjust(UUID, UUID, INT, TEXT, TEXT) FROM public, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_adjust(UUID, UUID, INT, TEXT, TEXT) TO service_role;

REVOKE EXECUTE ON FUNCTION public.expire_trials() FROM public, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.expire_trials() TO service_role;

REVOKE EXECUTE ON FUNCTION public.apply_price_cut(TEXT) FROM public, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.apply_price_cut(TEXT) TO service_role;
