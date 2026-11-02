-- supabase/tests/events.test.sql
-- Test suite for FND-08: Telemetry, Routes, Prices, Flags, and RLS lockdown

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
    v_user_id UUID := '00000000-0000-0000-0000-000000000001'::UUID;
    v_dictation_id UUID := gen_random_uuid();
    v_event_count INT;
    v_route_count INT;
    v_price_count INT;
    v_flags_count INT;
BEGIN
    -- 1. Setup mock user and insert sample event as service_role
    INSERT INTO public.profiles (id, email, full_name, status, role)
    VALUES (v_user_id, 'tester@svaram.in', 'Test User', 'approved', 'user')
    ON CONFLICT (id) DO NOTHING;

    INSERT INTO public.dictation_events (
        id, user_id, platform, client_version, mode, route_id, prompt_version,
        audio_format, audio_bytes, server_duration_seconds, status
    ) VALUES (
        v_dictation_id, v_user_id, 'macOS', '1.0.0', 'smart', 'route_two_pass_v1', 'p_v1',
        'aac', 32000, 15, 'ok'
    );

    -- 2. Verify rows exist in DB
    SELECT COUNT(*) INTO v_event_count FROM public.dictation_events WHERE id = v_dictation_id;
    PERFORM test_assert(v_event_count = 1, 'dictation_event inserted successfully');

    SELECT COUNT(*) INTO v_route_count FROM public.model_routes;
    PERFORM test_assert(v_route_count >= 3, 'initial model_routes seeded');

    SELECT COUNT(*) INTO v_price_count FROM public.provider_prices;
    PERFORM test_assert(v_price_count >= 2, 'initial provider_prices seeded');

    SELECT COUNT(*) INTO v_flags_count FROM public.app_flags;
    PERFORM test_assert(v_flags_count >= 3, 'initial app_flags seeded');

    -- 3. Test RLS for authenticated role (simulate normal client)
    -- As authenticated user:
    PERFORM set_config('role', 'authenticated', true);
    PERFORM set_config('request.jwt.claim.sub', v_user_id::text, true);

    -- Should return 0 rows for dictation_events (default deny, no SELECT policy)
    SELECT COUNT(*) INTO v_event_count FROM public.dictation_events;
    PERFORM test_assert(v_event_count = 0, 'authenticated role cannot read dictation_events');

    -- Should return 0 rows for model_routes (internal routing is private)
    SELECT COUNT(*) INTO v_route_count FROM public.model_routes;
    PERFORM test_assert(v_route_count = 0, 'authenticated role cannot read model_routes');

    -- Should return 0 rows for provider_prices (internal pricing is private)
    SELECT COUNT(*) INTO v_price_count FROM public.provider_prices;
    PERFORM test_assert(v_price_count = 0, 'authenticated role cannot read provider_prices');

    -- Should be able to read app_flags (public config)
    SELECT COUNT(*) INTO v_flags_count FROM public.app_flags;
    PERFORM test_assert(v_flags_count >= 3, 'authenticated role can read app_flags');

    -- 4. Test RLS for anon role (unauthenticated visitor)
    PERFORM set_config('role', 'anon', true);

    SELECT COUNT(*) INTO v_event_count FROM public.dictation_events;
    PERFORM test_assert(v_event_count = 0, 'anon role cannot read dictation_events');

    SELECT COUNT(*) INTO v_route_count FROM public.model_routes;
    PERFORM test_assert(v_route_count = 0, 'anon role cannot read model_routes');

    SELECT COUNT(*) INTO v_price_count FROM public.provider_prices;
    PERFORM test_assert(v_price_count = 0, 'anon role cannot read provider_prices');

    SELECT COUNT(*) INTO v_flags_count FROM public.app_flags;
    PERFORM test_assert(v_flags_count >= 3, 'anon role can read app_flags');

    RAISE NOTICE 'ALL TELEMETRY, ROUTE, AND SECURITY TESTS COMPLETED SUCCESSFULLY!';
END;
$$;

ROLLBACK;
