-- supabase/tests/ledger.test.sql
-- Test suite for FND-06 Minutes Ledger, Wallets, Pricing, Topups, and RPCs

BEGIN;

-- Helper assertions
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
    v_user_id UUID := '00000000-0000-0000-0000-000000000001'::UUID;
    v_actor_id UUID := '00000000-0000-0000-0000-000000000002'::UUID;
    v_res JSONB;
    v_dictation_id UUID := gen_random_uuid();
    v_dictation_id_2 UUID := gen_random_uuid();
    v_transform_id UUID := gen_random_uuid();
    v_topup_id UUID;
    v_wallet RECORD;
    v_i INT;
    v_success_count INT := 0;
    v_refused_count INT := 0;
BEGIN
    -- 1. Setup mock user profile and wallet
    INSERT INTO public.profiles (id, email, full_name, status, role)
    VALUES (v_user_id, 'tester@svaram.in', 'Test User', 'approved', 'user')
    ON CONFLICT (id) DO UPDATE SET status = 'approved';

    INSERT INTO public.wallets (user_id, trial_seconds, paid_seconds, status)
    VALUES (v_user_id, 0, 0, 'active')
    ON CONFLICT (user_id) DO UPDATE SET trial_seconds = 0, paid_seconds = 0, status = 'active';

    -- 2. Test grant_trial
    v_res := public.grant_trial(v_user_id);
    PERFORM test_assert((v_res->>'status') = 'granted', 'grant_trial status is granted');
    PERFORM test_assert((v_res->>'trial_seconds')::INT = 3600, 'grant_trial granted 3600 seconds');

    -- Idempotency of grant_trial
    v_res := public.grant_trial(v_user_id);
    PERFORM test_assert((v_res->>'status') = 'already_granted', 'grant_trial is idempotent on repeat');

    -- 3. Test begin_dictation with trial bucket
    v_res := public.begin_dictation(v_user_id, v_dictation_id, 120);
    PERFORM test_assert((v_res->>'status') = 'proceed', 'begin_dictation proceeds');
    PERFORM test_assert((v_res->>'from_trial')::INT = 120, 'begin_dictation drew from trial');
    PERFORM test_assert((v_res->>'from_paid')::INT = 0, 'begin_dictation paid was untouched');
    PERFORM test_assert((v_res->>'remaining_trial')::INT = 3480, 'trial balance deducted correctly (3480 left)');

    -- Idempotency of begin_dictation (replayed dictation ID)
    v_res := public.begin_dictation(v_user_id, v_dictation_id, 120);
    PERFORM test_assert((v_res->>'status') = 'proceed' AND (v_res->>'replayed')::BOOLEAN = TRUE, 'begin_dictation replay does not recharge');

    -- 4. Test reverse_dictation
    v_res := public.reverse_dictation(v_dictation_id, 'audio_failed');
    PERFORM test_assert((v_res->>'status') = 'reversed', 'reverse_dictation successfully reverses');
    PERFORM test_assert((v_res->>'reversed_seconds')::INT = 120, 'reverse_dictation reversed 120 seconds');

    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = v_user_id;
    PERFORM test_assert(v_wallet.trial_seconds = 3600, 'trial_seconds restored back to 3600 after reversal');

    -- Reversal idempotency
    v_res := public.reverse_dictation(v_dictation_id, 'duplicate_reversal');
    PERFORM test_assert((v_res->>'status') = 'already_reversed', 'reverse_dictation is idempotent');

    -- 5. Test charge_transform
    -- Free during trial
    v_res := public.charge_transform(v_user_id, v_transform_id, 500);
    PERFORM test_assert((v_res->>'status') = 'free_trial_transform', 'transform is free during trial');

    -- 6. Test dictation draining trial and dipping into paid
    -- Reset wallet to trial=10s, paid=50s (total 60s)
    UPDATE public.wallets SET trial_seconds = 10, paid_seconds = 50 WHERE user_id = v_user_id;

    v_res := public.begin_dictation(v_user_id, v_dictation_id_2, 30);
    PERFORM test_assert((v_res->>'status') = 'proceed', 'split dictation proceeds');
    PERFORM test_assert((v_res->>'from_trial')::INT = 10, 'split dictation drew 10s from trial');
    PERFORM test_assert((v_res->>'from_paid')::INT = 20, 'split dictation drew 20s from paid');
    PERFORM test_assert((v_res->>'remaining_trial')::INT = 0, 'trial is now 0');
    PERFORM test_assert((v_res->>'remaining_paid')::INT = 30, 'paid is now 30');

    -- 7. Test capacity & refusal: wallet with 30s paid, grace=60s (90s max allowable)
    -- Attempting 100s dictation should refuse
    v_res := public.begin_dictation(v_user_id, gen_random_uuid(), 100, 60);
    PERFORM test_assert((v_res->>'status') = 'refused' AND (v_res->>'code') = 'INSUFFICIENT_BALANCE', 'insufficient balance refused');

    -- 8. Test 20 successive begin_dictation calls
    -- User has 30s paid, grace 60s = 90s allowable.
    -- Calling 20 times with 10s each: first 9 should proceed (9 * 10s = 90s, dipping into -60 grace), next 11 must be refused!
    FOR v_i IN 1..20 LOOP
        v_res := public.begin_dictation(v_user_id, gen_random_uuid(), 10, 60);
        IF (v_res->>'status') = 'proceed' THEN
            v_success_count := v_success_count + 1;
        ELSE
            v_refused_count := v_refused_count + 1;
        END IF;
    END LOOP;

    PERFORM test_assert(v_success_count = 9, 'Exactly 9 requests proceeded before hitting grace cap (got ' || v_success_count || ')');
    PERFORM test_assert(v_refused_count = 11, 'Exactly 11 requests were refused due to grace cap (got ' || v_refused_count || ')');

    -- Check wallet paid_seconds dipped down to exactly -60 grace
    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = v_user_id;
    PERFORM test_assert(v_wallet.paid_seconds = -60, 'paid_seconds reached -60 grace floor');

    -- 9. Test topup and repayment of negative balance
    INSERT INTO public.topups (user_id, amount_paise, gst_portion_paise, seconds_to_credit, razorpay_order_id, status)
    VALUES (v_user_id, 10000, 1525, 6000, 'order_test_123', 'created')
    RETURNING id INTO v_topup_id;

    v_res := public.credit_topup('order_test_123', 'pay_test_999', 10000);
    PERFORM test_assert((v_res->>'status') = 'credited', 'credit_topup succeeds');
    PERFORM test_assert((v_res->>'paid_seconds')::INT = 5940, 'topup repaid -60 grace first (6000 - 60 = 5940)');

    -- Topup idempotency
    v_res := public.credit_topup('order_test_123', 'pay_test_999', 10000);
    PERFORM test_assert((v_res->>'status') = 'already_credited', 'credit_topup is idempotent');

    -- 10. Test refund
    v_res := public.refund_topup('pay_test_999', 'ref_test_001', 5000); -- 50% refund
    PERFORM test_assert((v_res->>'status') = 'refunded', 'refund_topup succeeds');
    PERFORM test_assert((v_res->>'seconds_debited')::INT = 3000, 'refund debited pro-rata 3000 seconds');

    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = v_user_id;
    PERFORM test_assert(v_wallet.paid_seconds = 2940, 'paid balance is 2940 after 50% refund');

    -- 11. Test admin adjustment
    INSERT INTO public.profiles (id, email, full_name, status, role)
    VALUES (v_actor_id, 'admin@svaram.in', 'Admin User', 'approved', 'admin')
    ON CONFLICT (id) DO NOTHING;

    -- Rejects empty reason
    v_res := public.admin_adjust(v_actor_id, v_user_id, 60, '', 'adj_001');
    PERFORM test_assert((v_res->>'status') = 'error' AND (v_res->>'code') = 'REASON_REQUIRED', 'admin_adjust requires reason');

    -- Rejects over-cap adjustment (>12,000s)
    v_res := public.admin_adjust(v_actor_id, v_user_id, 15000, 'Too large', 'adj_002');
    PERFORM test_assert((v_res->>'status') = 'error' AND (v_res->>'code') = 'EXCEEDS_MAX_ADJUSTMENT', 'admin_adjust rejects over 12000s');

    -- Valid adjustment
    v_res := public.admin_adjust(v_actor_id, v_user_id, 600, 'Goodwill credit', 'adj_003');
    PERFORM test_assert((v_res->>'status') = 'adjusted', 'admin_adjust succeeds');

    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = v_user_id;
    PERFORM test_assert(v_wallet.paid_seconds = 3540, 'paid balance updated to 3540');

    -- Audit log recorded
    PERFORM test_assert(EXISTS(
        SELECT 1 FROM public.admin_audit_logs
        WHERE admin_id = v_actor_id AND target_user_id = v_user_id AND action = 'wallet_adjustment'
    ), 'admin_audit_logs entry written');

    -- 12. Test price promise protection
    -- Trying to increase price before 2028 should raise exception
    INSERT INTO public.pricing (id, seconds_per_rupee, min_topup_paise, max_single_topup_paise, price_lock_date, is_active)
    VALUES ('v1_price_hike', 50, 1000, 1000000, '2028-01-01', FALSE)
    ON CONFLICT (id) DO NOTHING;

    BEGIN
        PERFORM public.apply_price_cut('v1_price_hike');
        RAISE EXCEPTION 'PRICE HIKE SHOULD HAVE BEEN REJECTED!';
    EXCEPTION
        WHEN OTHERS THEN
            IF SQLERRM LIKE '%PRICE_PROMISE_VIOLATION%' THEN
                RAISE NOTICE 'TEST PASSED: Price increase rejected before lock date';
            ELSE
                RAISE;
            END IF;
    END;

    -- Price cut (e.g. rate changes from 60 to 75 seconds per rupee: +25% bonus)
    INSERT INTO public.pricing (id, seconds_per_rupee, min_topup_paise, max_single_topup_paise, price_lock_date, is_active)
    VALUES ('v1_price_cut', 75, 1000, 1000000, '2028-01-01', FALSE)
    ON CONFLICT (id) DO NOTHING;

    v_res := public.apply_price_cut('v1_price_cut');
    PERFORM test_assert((v_res->>'status') = 'applied', 'apply_price_cut applies');

    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = v_user_id;
    -- Previous paid: 3540. +25% = floor(3540 * 0.25) = 885. New = 4425
    PERFORM test_assert(v_wallet.paid_seconds = 4425, 'price cut credited +25% bonus to existing balance (4425s)');

    RAISE NOTICE 'ALL LEDGER TESTS COMPLETED SUCCESSFULLY!';
END;
$$;

ROLLBACK;
