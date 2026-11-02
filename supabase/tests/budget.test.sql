-- supabase/tests/budget.test.sql
-- Test suite for FND-07: Free-minute budget caps and referral accounting

BEGIN;

CREATE OR REPLACE FUNCTION test_assert(p_condition BOOLEAN, p_name TEXT)
RETURNS VOID AS $$
BEGIN
    IF NOT p_condition THEN
        RAISE EXCEPTION 'TEST FAILED: %', p_name;
    END IF;
    RAISE NOTICE 'TEST PASSED: %', p_name;
END;
$$ LANGUAGE plpgsql;

DO $$
DECLARE
    v_ref_user_1 UUID := '00000000-0000-0000-0000-000000000010'::UUID;
    v_ref_user_2 UUID := '00000000-0000-0000-0000-000000000011'::UUID;
    v_ref_user_3 UUID := '00000000-0000-0000-0000-000000000012'::UUID;
    v_referrer UUID := '00000000-0000-0000-0000-000000000020'::UUID;
    v_month_key TEXT;
    v_res JSONB;
    v_budget public.free_minute_budget;
    v_wallet RECORD;
BEGIN
    v_month_key := TO_CHAR(NOW() AT TIME ZONE 'Asia/Kolkata', 'YYYY-MM');

    -- 1. Initialize budget for current month with near-exhausted trial cap
    -- trial_referral_cap_paise = 500,000. Set committed to 499,800 (only 200 left, but 60min requires 300)
    INSERT INTO public.free_minute_budget (
        month_key, trial_referral_cap_paise, trial_referral_committed_paise,
        fallback_cap_paise, fallback_committed_paise
    ) VALUES (
        v_month_key, 500000, 499800,
        250000, 0
    )
    ON CONFLICT (month_key) DO UPDATE
    SET trial_referral_committed_paise = 499800,
        fallback_committed_paise = 0;

    -- 2. Setup user profiles and wallets
    INSERT INTO public.profiles (id, email, full_name, status, role)
    VALUES (v_ref_user_1, 'test1@svaram.in', 'Test 1', 'approved', 'user')
    ON CONFLICT (id) DO NOTHING;

    INSERT INTO public.wallets (user_id, trial_seconds, paid_seconds)
    VALUES (v_ref_user_1, 0, 0)
    ON CONFLICT (user_id) DO UPDATE SET trial_seconds = 0, paid_seconds = 0;

    -- 3. Attempt grant_trial: Standard 60m (300 paise) doesn't fit in remaining 200 paise,
    -- but Fallback 10m (50 paise) fits in fallback cap!
    v_res := public.grant_trial(v_ref_user_1);
    PERFORM test_assert((v_res->>'status') = 'granted', 'grant_trial succeeds under fallback');
    PERFORM test_assert((v_res->>'is_fallback')::BOOLEAN = TRUE, 'grant_trial used fallback grant');
    PERFORM test_assert((v_res->>'trial_seconds')::INT = 600, 'grant_trial granted 600 seconds (10 min)');

    -- 4. Exhaust the fallback budget as well (set fallback_committed to 250,000)
    UPDATE public.free_minute_budget
    SET fallback_committed_paise = 250000
    WHERE month_key = v_month_key;

    INSERT INTO public.profiles (id, email, full_name, status, role)
    VALUES (v_ref_user_2, 'test2@svaram.in', 'Test 2', 'approved', 'user')
    ON CONFLICT (id) DO NOTHING;

    INSERT INTO public.wallets (user_id, trial_seconds, paid_seconds)
    VALUES (v_ref_user_2, 0, 0)
    ON CONFLICT (user_id) DO NOTHING;

    -- Now both caps are exhausted: should refuse trial grant
    v_res := public.grant_trial(v_ref_user_2);
    PERFORM test_assert((v_res->>'status') = 'refused' AND (v_res->>'code') = 'BUDGET_EXHAUSTED', 'grant_trial refused when both budgets exhausted');

    -- 5. Test Referral Rewards on first paid topup
    -- Setup referrer and referred user
    INSERT INTO public.profiles (id, email, full_name, status, role, referral_code)
    VALUES (v_referrer, 'referrer@svaram.in', 'Referrer User', 'approved', 'user', 'REF999')
    ON CONFLICT (id) DO NOTHING;

    INSERT INTO public.wallets (user_id, trial_seconds, paid_seconds)
    VALUES (v_referrer, 0, 0)
    ON CONFLICT (user_id) DO UPDATE SET trial_seconds = 0, paid_seconds = 0;

    INSERT INTO public.profiles (id, email, full_name, status, role, referred_by)
    VALUES (v_ref_user_3, 'referred@svaram.in', 'Referred User', 'approved', 'user', 'REF999')
    ON CONFLICT (id) DO NOTHING;

    INSERT INTO public.wallets (user_id, trial_seconds, paid_seconds)
    VALUES (v_ref_user_3, 0, 0)
    ON CONFLICT (user_id) DO UPDATE SET trial_seconds = 0, paid_seconds = 0;

    INSERT INTO public.referrals (referrer_id, referred_user_id, code_used, status)
    VALUES (v_referrer, v_ref_user_3, 'REF999', 'signed_up');

    -- Reset trial_referral_committed to have space for reward
    UPDATE public.free_minute_budget
    SET trial_referral_committed_paise = 1000
    WHERE month_key = v_month_key;

    -- First top-up for referred user
    INSERT INTO public.topups (user_id, amount_paise, gst_portion_paise, seconds_to_credit, razorpay_order_id, status)
    VALUES (v_ref_user_3, 10000, 1525, 6000, 'order_ref_001', 'created');

    v_res := public.credit_topup('order_ref_001', 'pay_ref_001', 10000);
    PERFORM test_assert((v_res->>'status') = 'credited', 'first topup credited for referred user');

    -- Check referrer received 15 minutes (900s) reward
    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = v_referrer;
    PERFORM test_assert(v_wallet.trial_seconds = 900, 'referrer received 900 seconds (15 min) reward on first topup');

    -- 6. Second top-up for same referred user must NOT reward again
    INSERT INTO public.topups (user_id, amount_paise, gst_portion_paise, seconds_to_credit, razorpay_order_id, status)
    VALUES (v_ref_user_3, 10000, 1525, 6000, 'order_ref_002', 'created');

    v_res := public.credit_topup('order_ref_002', 'pay_ref_002', 10000);
    PERFORM test_assert((v_res->>'status') = 'credited', 'second topup credited for referred user');

    -- Referrer trial seconds must still be 900 (no second reward!)
    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = v_referrer;
    PERFORM test_assert(v_wallet.trial_seconds = 900, 'referrer was NOT rewarded again on second topup');

    RAISE NOTICE 'ALL BUDGET AND REFERRAL TESTS COMPLETED SUCCESSFULLY!';
END;
$$;

ROLLBACK;
