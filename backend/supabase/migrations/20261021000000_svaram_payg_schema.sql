-- Svaram Pay-As-You-Go Database Schema & Wallet Ledger
-- Migration: 20261021000000_svaram_payg_schema.sql

-- Enable UUID extension if not already enabled
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";

-- 1. User Profiles Table (Linked to Supabase Auth)
CREATE TABLE IF NOT EXISTS public.profiles (
    id UUID PRIMARY KEY REFERENCES auth.users(id) ON DELETE CASCADE,
    email TEXT NOT NULL,
    full_name TEXT,
    avatar_url TEXT,
    created_at TIMESTAMPTZ DEFAULT NOW() NOT NULL,
    updated_at TIMESTAMPTZ DEFAULT NOW() NOT NULL
);

-- 2. Wallets Table (Atomic balance & free trial tracking)
CREATE TABLE IF NOT EXISTS public.wallets (
    user_id UUID PRIMARY KEY REFERENCES public.profiles(id) ON DELETE CASCADE,
    balance_credits NUMERIC(12, 2) DEFAULT 0.00 NOT NULL,
    free_requests_left INT DEFAULT 10 NOT NULL,
    free_transforms_left INT DEFAULT 20 NOT NULL,
    total_audio_seconds_used INT DEFAULT 0 NOT NULL,
    total_requests_count INT DEFAULT 0 NOT NULL,
    total_transforms_count INT DEFAULT 0 NOT NULL,
    is_active BOOLEAN DEFAULT TRUE NOT NULL,
    updated_at TIMESTAMPTZ DEFAULT NOW() NOT NULL
);

-- 3. Append-Only Ledger for Auditability & Zero Balance Discrepancies
CREATE TABLE IF NOT EXISTS public.transactions (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    user_id UUID NOT NULL REFERENCES public.profiles(id) ON DELETE CASCADE,
    type TEXT NOT NULL CHECK (type IN ('signup_grant', 'topup', 'usage_deduction', 'refund', 'adjustment')),
    amount_credits NUMERIC(12, 2) NOT NULL,
    balance_after NUMERIC(12, 2) NOT NULL,
    free_requests_after INT NOT NULL,
    reference_id TEXT, -- E.g. Razorpay payment ID or internal session ID
    description TEXT,
    metadata JSONB DEFAULT '{}'::jsonb,
    created_at TIMESTAMPTZ DEFAULT NOW() NOT NULL
);

-- Index transactions for fast historical lookup by user and reference
CREATE INDEX IF NOT EXISTS idx_transactions_user_id ON public.transactions(user_id, created_at DESC);
CREATE INDEX IF NOT EXISTS idx_transactions_reference_id ON public.transactions(reference_id);

-- 4. Enable Row Level Security (RLS)
ALTER TABLE public.profiles ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.wallets ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.transactions ENABLE ROW LEVEL SECURITY;

-- Profiles: Users can read and update their own profile
CREATE POLICY "Users can view own profile"
    ON public.profiles FOR SELECT
    USING (auth.uid() = id);

CREATE POLICY "Users can update own profile"
    ON public.profiles FOR UPDATE
    USING (auth.uid() = id);

-- Wallets: Users can view their own wallet
CREATE POLICY "Users can view own wallet"
    ON public.wallets FOR SELECT
    USING (auth.uid() = user_id);

-- Transactions: Users can view their own transaction history
CREATE POLICY "Users can view own transactions"
    ON public.transactions FOR SELECT
    USING (auth.uid() = user_id);

-- 5. Trigger: Automatically initialize Profile & Wallet with 10 Free Requests on Signup
CREATE OR REPLACE FUNCTION public.handle_new_user()
RETURNS TRIGGER AS $$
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
$$ LANGUAGE plpgsql SECURITY DEFINER;

DROP TRIGGER IF EXISTS on_auth_user_created ON auth.users;
CREATE TRIGGER on_auth_user_created
    AFTER INSERT ON auth.users
    FOR EACH ROW EXECUTE FUNCTION public.handle_new_user();

-- 6. Atomic Function: Deduct Usage from Wallet
-- Handles free requests first. If free requests are exhausted, deducts credits.
-- Race-condition safe via SELECT ... FOR UPDATE.
CREATE OR REPLACE FUNCTION public.deduct_wallet_usage(
    p_user_id UUID,
    p_audio_seconds INT,
    p_session_id TEXT DEFAULT NULL
)
RETURNS JSONB AS $$
DECLARE
    v_wallet RECORD;
    v_new_free_requests INT;
    v_new_balance NUMERIC(12, 2);
    v_credits_to_deduct NUMERIC(12, 2);
    v_is_free_request BOOLEAN;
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

    -- Priority 1: Use Free Requests if available
    IF v_wallet.free_requests_left > 0 THEN
        v_is_free_request := TRUE;
        v_credits_to_deduct := 0.00;
        v_new_free_requests := v_wallet.free_requests_left - 1;
        v_new_balance := v_wallet.balance_credits;
    ELSE
        -- Priority 2: Deduct from paid credits (1 Credit per 60 seconds of audio)
        v_is_free_request := FALSE;
        -- Minimum charge is 0.10 credits (6 seconds), otherwise exact proportional duration
        v_credits_to_deduct := ROUND(GREATEST(0.10, (p_audio_seconds::NUMERIC / 60.0)), 2);

        IF v_wallet.balance_credits < v_credits_to_deduct THEN
            RAISE EXCEPTION 'INSUFFICIENT_CREDITS: Balance is % credits, required % credits',
                v_wallet.balance_credits, v_credits_to_deduct;
        END IF;

        v_new_free_requests := 0;
        v_new_balance := v_wallet.balance_credits - v_credits_to_deduct;
    END IF;

    -- Update Wallet
    UPDATE public.wallets
    SET balance_credits = v_new_balance,
        free_requests_left = v_new_free_requests,
        total_audio_seconds_used = total_audio_seconds_used + p_audio_seconds,
        total_requests_count = total_requests_count + 1,
        updated_at = NOW()
    WHERE user_id = p_user_id;

    -- Record Transaction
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
$$ LANGUAGE plpgsql SECURITY DEFINER;

-- 7. Atomic Function: Credit Wallet upon Successful Payment (Razorpay)
-- Idempotent: If reference_id (e.g. payment_id) was already applied, returns existing state without double crediting.
CREATE OR REPLACE FUNCTION public.credit_wallet_topup(
    p_user_id UUID,
    p_credits_to_add NUMERIC(12, 2),
    p_payment_id TEXT,
    p_amount_inr NUMERIC(12, 2),
    p_pack_name TEXT DEFAULT 'Top-up'
)
RETURNS JSONB AS $$
DECLARE
    v_wallet RECORD;
    v_existing_tx RECORD;
    v_new_balance NUMERIC(12, 2);
BEGIN
    -- Idempotency check: Have we already processed this payment?
    SELECT * INTO v_existing_tx
    FROM public.transactions
    WHERE reference_id = p_payment_id AND type = 'topup'
    LIMIT 1;

    IF FOUND THEN
        -- Already processed, return current balance safely without crediting again
        SELECT * INTO v_wallet FROM public.wallets WHERE user_id = p_user_id;
        RETURN jsonb_build_object(
            'success', TRUE,
            'status', 'already_credited',
            'balance_credits', v_wallet.balance_credits,
            'free_requests_left', v_wallet.free_requests_left
        );
    END IF;

    -- Lock wallet row
    SELECT * INTO v_wallet
    FROM public.wallets
    WHERE user_id = p_user_id
    FOR UPDATE;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Wallet not found for user %', p_user_id;
    END IF;

    v_new_balance := v_wallet.balance_credits + p_credits_to_add;

    -- Update wallet balance
    UPDATE public.wallets
    SET balance_credits = v_new_balance,
        updated_at = NOW()
    WHERE user_id = p_user_id;

    -- Record transaction ledger entry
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
$$ LANGUAGE plpgsql SECURITY DEFINER;


-- 8. Atomic Function: Deduct Style Transform Usage from Wallet
-- Uses free transforms first. When exhausted, deducts 0.10 credits (10 paise = 6s audio equivalent).
-- Race-condition safe via SELECT ... FOR UPDATE.
CREATE OR REPLACE FUNCTION public.deduct_transform_usage(
    p_user_id UUID,
    p_mode TEXT DEFAULT 'polish',
    p_word_count INT DEFAULT 0,
    p_session_id TEXT DEFAULT NULL
)
RETURNS JSONB AS $$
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
$$ LANGUAGE plpgsql SECURITY DEFINER;
