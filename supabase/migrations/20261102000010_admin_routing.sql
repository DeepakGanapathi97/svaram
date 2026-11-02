-- Migration 20261102000010_admin_routing.sql
-- ADM-06: Audited administration of model routes, provider prices (append-only), and kill switch flags

-- 1. Adjust provider_prices to be append-only with effective dates
ALTER TABLE public.provider_prices DROP CONSTRAINT IF EXISTS provider_prices_pkey;
ALTER TABLE public.provider_prices ADD COLUMN IF NOT EXISTS id UUID DEFAULT gen_random_uuid();
ALTER TABLE public.provider_prices ADD PRIMARY KEY (id);
CREATE INDEX IF NOT EXISTS idx_provider_prices_model_effective ON public.provider_prices(model_id, effective_from DESC);

-- 2. admin_set_route: Configure or toggle a model route with audit logging
CREATE OR REPLACE FUNCTION public.admin_set_route(
    p_actor_id UUID,
    p_route_id TEXT,
    p_mode TEXT,
    p_kind TEXT,
    p_provider_models JSONB,
    p_generation_settings JSONB DEFAULT '{}'::jsonb,
    p_prompt_version TEXT DEFAULT 'p_v1',
    p_fallback_route_id TEXT DEFAULT NULL,
    p_is_enabled BOOLEAN DEFAULT TRUE
)
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
    v_actor RECORD;
BEGIN
    SELECT * INTO v_actor FROM public.profiles WHERE id = p_actor_id;
    IF NOT FOUND OR v_actor.role <> 'admin' THEN
        RETURN jsonb_build_object('ok', FALSE, 'error', 'UNAUTHORIZED');
    END IF;

    IF p_kind NOT IN ('single-pass', 'two-pass', 'transcription-only') THEN
        RETURN jsonb_build_object('ok', FALSE, 'error', 'INVALID_KIND');
    END IF;

    INSERT INTO public.model_routes (
        id, mode, kind, provider_models, generation_settings,
        prompt_version, fallback_route_id, is_enabled, updated_at
    ) VALUES (
        p_route_id, p_mode, p_kind, p_provider_models, p_generation_settings,
        p_prompt_version, p_fallback_route_id, p_is_enabled, NOW()
    )
    ON CONFLICT (id) DO UPDATE SET
        mode = EXCLUDED.mode,
        kind = EXCLUDED.kind,
        provider_models = EXCLUDED.provider_models,
        generation_settings = EXCLUDED.generation_settings,
        prompt_version = EXCLUDED.prompt_version,
        fallback_route_id = EXCLUDED.fallback_route_id,
        is_enabled = EXCLUDED.is_enabled,
        updated_at = NOW();

    INSERT INTO public.audit_logs (
        actor_id, action, target_id, target_table, details
    ) VALUES (
        p_actor_id,
        'set_route',
        p_route_id,
        'model_routes',
        jsonb_build_object(
            'mode', p_mode,
            'kind', p_kind,
            'provider_models', p_provider_models,
            'generation_settings', p_generation_settings,
            'prompt_version', p_prompt_version,
            'is_enabled', p_is_enabled
        )
    );

    RETURN jsonb_build_object('ok', TRUE, 'route_id', p_route_id);
END;
$$;

-- 3. admin_set_flag: Update system flags (kill switch, min client versions) with audit logging
CREATE OR REPLACE FUNCTION public.admin_set_flag(
    p_actor_id UUID,
    p_key TEXT,
    p_value JSONB,
    p_description TEXT DEFAULT NULL
)
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
    v_actor RECORD;
BEGIN
    SELECT * INTO v_actor FROM public.profiles WHERE id = p_actor_id;
    IF NOT FOUND OR v_actor.role <> 'admin' THEN
        RETURN jsonb_build_object('ok', FALSE, 'error', 'UNAUTHORIZED');
    END IF;

    INSERT INTO public.app_flags (key, value, description, updated_at)
    VALUES (p_key, p_value, p_description, NOW())
    ON CONFLICT (key) DO UPDATE SET
        value = EXCLUDED.value,
        description = COALESCE(EXCLUDED.description, public.app_flags.description),
        updated_at = NOW();

    INSERT INTO public.audit_logs (
        actor_id, action, target_id, target_table, details
    ) VALUES (
        p_actor_id,
        'set_flag',
        p_key,
        'app_flags',
        jsonb_build_object('key', p_key, 'value', p_value)
    );

    RETURN jsonb_build_object('ok', TRUE, 'key', p_key);
END;
$$;

-- 4. admin_add_provider_price: Append-only provider price entry with effective timestamp
CREATE OR REPLACE FUNCTION public.admin_add_provider_price(
    p_actor_id UUID,
    p_model_id TEXT,
    p_text_input NUMERIC,
    p_audio_input NUMERIC,
    p_output NUMERIC,
    p_usd_to_inr NUMERIC DEFAULT 88.00,
    p_effective_from TIMESTAMPTZ DEFAULT NOW()
)
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
    v_actor RECORD;
    v_id UUID := gen_random_uuid();
BEGIN
    SELECT * INTO v_actor FROM public.profiles WHERE id = p_actor_id;
    IF NOT FOUND OR v_actor.role <> 'admin' THEN
        RETURN jsonb_build_object('ok', FALSE, 'error', 'UNAUTHORIZED');
    END IF;

    IF p_text_input < 0 OR p_audio_input < 0 OR p_output < 0 OR p_usd_to_inr <= 0 THEN
        RETURN jsonb_build_object('ok', FALSE, 'error', 'INVALID_PRICE_VALUES');
    END IF;

    INSERT INTO public.provider_prices (
        id, model_id, price_text_input_per_million, price_audio_input_per_million,
        price_output_per_million, usd_to_inr_rate, effective_from, created_at
    ) VALUES (
        v_id, p_model_id, p_text_input, p_audio_input,
        p_output, p_usd_to_inr, p_effective_from, NOW()
    );

    INSERT INTO public.audit_logs (
        actor_id, action, target_id, target_table, details
    ) VALUES (
        p_actor_id,
        'add_provider_price',
        p_model_id,
        'provider_prices',
        jsonb_build_object(
            'model_id', p_model_id,
            'price_text_input_per_million', p_text_input,
            'price_audio_input_per_million', p_audio_input,
            'price_output_per_million', p_output,
            'usd_to_inr_rate', p_usd_to_inr,
            'effective_from', p_effective_from
        )
    );

    RETURN jsonb_build_object('ok', TRUE, 'id', v_id, 'model_id', p_model_id);
END;
$$;

-- 5. admin_routing_overview: Retrieves full routing config, flag statuses, and price history
CREATE OR REPLACE FUNCTION public.admin_routing_overview()
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
    v_routes JSONB;
    v_prices JSONB;
    v_flags JSONB;
BEGIN
    SELECT jsonb_agg(r ORDER BY r.mode, r.id) INTO v_routes
    FROM public.model_routes r;

    SELECT jsonb_agg(p ORDER BY p.effective_from DESC, p.model_id) INTO v_prices
    FROM public.provider_prices p;

    SELECT jsonb_object_agg(f.key, f.value) INTO v_flags
    FROM public.app_flags f;

    RETURN jsonb_build_object(
        'routes', COALESCE(v_routes, '[]'::jsonb),
        'prices', COALESCE(v_prices, '[]'::jsonb),
        'flags', COALESCE(v_flags, '{}'::jsonb)
    );
END;
$$;

-- Access Control: Revoke from all public/anon/authenticated roles, grant to service_role only
REVOKE ALL ON FUNCTION public.admin_set_route(UUID, TEXT, TEXT, TEXT, JSONB, JSONB, TEXT, TEXT, BOOLEAN) FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_set_route(UUID, TEXT, TEXT, TEXT, JSONB, JSONB, TEXT, TEXT, BOOLEAN) TO service_role;

REVOKE ALL ON FUNCTION public.admin_set_flag(UUID, TEXT, JSONB, TEXT) FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_set_flag(UUID, TEXT, JSONB, TEXT) TO service_role;

REVOKE ALL ON FUNCTION public.admin_add_provider_price(UUID, TEXT, NUMERIC, NUMERIC, NUMERIC, NUMERIC, TIMESTAMPTZ) FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_add_provider_price(UUID, TEXT, NUMERIC, NUMERIC, NUMERIC, NUMERIC, TIMESTAMPTZ) TO service_role;

REVOKE ALL ON FUNCTION public.admin_routing_overview() FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_routing_overview() TO service_role;
