-- Migration 20261102000003_events_routes_flags.sql
-- FND-08: Telemetry (dictation_events), model_routes, provider_prices, and app_flags

-- 1. Table: dictation_events (No transcripts or audio, ever)
CREATE TABLE IF NOT EXISTS public.dictation_events (
    id UUID PRIMARY KEY, -- Client-supplied Idempotency-Key
    user_id UUID NOT NULL REFERENCES public.profiles(id) ON DELETE CASCADE,
    platform TEXT NOT NULL, -- 'macOS', 'Android', 'Windows', 'Web'
    client_version TEXT NOT NULL,
    mode TEXT NOT NULL, -- 'smart', 'polish', 'direct'
    route_id TEXT NOT NULL,
    prompt_version TEXT NOT NULL,
    audio_format TEXT NOT NULL, -- 'aac', 'opus', 'wav'
    audio_bytes INT NOT NULL,
    server_duration_seconds INT NOT NULL,
    client_estimated_seconds INT,
    fraud_flag BOOLEAN DEFAULT FALSE NOT NULL,
    billed_trial_seconds INT DEFAULT 0 NOT NULL,
    billed_paid_seconds INT DEFAULT 0 NOT NULL,
    input_tokens INT,
    audio_tokens INT,
    output_tokens INT,
    thinking_tokens INT,
    cost_micro_usd BIGINT,
    timings_server JSONB DEFAULT '{}'::jsonb NOT NULL,
    timings_client JSONB DEFAULT '{}'::jsonb NOT NULL,
    status TEXT NOT NULL CHECK (status IN ('ok', 'reversed', 'failed', 'refused')),
    error_code TEXT,
    insertion_outcome TEXT,
    network_type TEXT,
    connection_reused BOOLEAN,
    created_at TIMESTAMPTZ DEFAULT NOW() NOT NULL,
    updated_at TIMESTAMPTZ DEFAULT NOW() NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_dictation_events_user_created ON public.dictation_events(user_id, created_at DESC);
CREATE INDEX IF NOT EXISTS idx_dictation_events_route_created ON public.dictation_events(route_id, created_at DESC);
CREATE INDEX IF NOT EXISTS idx_dictation_events_status ON public.dictation_events(status);

-- 2. Table: model_routes
CREATE TABLE IF NOT EXISTS public.model_routes (
    id TEXT PRIMARY KEY,
    mode TEXT NOT NULL, -- 'default', 'smart', 'polish', 'direct'
    kind TEXT NOT NULL CHECK (kind IN ('single-pass', 'two-pass', 'transcription-only')),
    provider_models JSONB NOT NULL,
    generation_settings JSONB DEFAULT '{}'::jsonb NOT NULL,
    prompt_version TEXT NOT NULL,
    fallback_route_id TEXT REFERENCES public.model_routes(id),
    is_enabled BOOLEAN DEFAULT TRUE NOT NULL,
    created_at TIMESTAMPTZ DEFAULT NOW() NOT NULL,
    updated_at TIMESTAMPTZ DEFAULT NOW() NOT NULL
);

-- Seed initial routes (two-pass, single-pass, and transcription-only direct)
INSERT INTO public.model_routes (id, mode, kind, provider_models, generation_settings, prompt_version, is_enabled)
VALUES
    (
        'route_two_pass_v1',
        'default',
        'two-pass',
        '{"transcribe": "gemini-2.5-flash", "rewrite": "gemini-2.5-flash"}'::jsonb,
        '{"temperature": 0.2, "max_output_tokens": 2048, "minimal_thinking": true}'::jsonb,
        'p_v1',
        TRUE
    ),
    (
        'route_single_pass_v1',
        'smart',
        'single-pass',
        '{"primary": "gemini-2.5-flash"}'::jsonb,
        '{"temperature": 0.2, "max_output_tokens": 2048, "minimal_thinking": true}'::jsonb,
        'p_v1',
        TRUE
    ),
    (
        'route_direct_v1',
        'direct',
        'transcription-only',
        '{"transcribe": "gemini-2.5-flash"}'::jsonb,
        '{"temperature": 0.0, "max_output_tokens": 2048}'::jsonb,
        'p_v1',
        TRUE
    )
ON CONFLICT (id) DO NOTHING;

-- 3. Table: provider_prices (Admin-configurable token pricing & exchange rate)
CREATE TABLE IF NOT EXISTS public.provider_prices (
    model_id TEXT PRIMARY KEY,
    price_text_input_per_million NUMERIC(10, 4) NOT NULL,
    price_audio_input_per_million NUMERIC(10, 4) NOT NULL,
    price_output_per_million NUMERIC(10, 4) NOT NULL,
    usd_to_inr_rate NUMERIC(10, 2) DEFAULT 88.00 NOT NULL,
    effective_from TIMESTAMPTZ DEFAULT NOW() NOT NULL,
    created_at TIMESTAMPTZ DEFAULT NOW() NOT NULL
);

-- Seed standard enterprise Gemini Flash token pricing
INSERT INTO public.provider_prices (model_id, price_text_input_per_million, price_audio_input_per_million, price_output_per_million, usd_to_inr_rate)
VALUES
    ('gemini-2.5-flash', 0.0750, 0.0750, 0.3000, 88.00),
    ('gemini-2.5-flash-lite', 0.0375, 0.0375, 0.1500, 88.00)
ON CONFLICT (model_id) DO NOTHING;

-- 4. Table: app_flags (System flags, kill switch, minimum client versions)
CREATE TABLE IF NOT EXISTS public.app_flags (
    key TEXT PRIMARY KEY,
    value JSONB NOT NULL,
    description TEXT,
    updated_at TIMESTAMPTZ DEFAULT NOW() NOT NULL
);

INSERT INTO public.app_flags (key, value, description)
VALUES
    ('kill_switch', '{"enabled": false, "message": "Svaram service is temporarily paused for maintenance."}'::jsonb, 'Global kill switch for hosted dictations'),
    ('min_client_versions', '{"macOS": "1.0.0", "Android": "1.0.0", "Windows": "1.0.0"}'::jsonb, 'Minimum supported client application versions'),
    ('maintenance_banner', '{"active": false, "message": ""}'::jsonb, 'User-facing announcement or maintenance banner')
ON CONFLICT (key) DO NOTHING;

-- 5. Enable Row-Level Security on all tables
ALTER TABLE public.dictation_events ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.model_routes ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.provider_prices ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.app_flags ENABLE ROW LEVEL SECURITY;

-- Deny all client access (anon and authenticated) to internal telemetry and routing tables
-- Only service_role can read or write dictation_events, model_routes, and provider_prices
-- (No policies created for dictation_events, model_routes, or provider_prices means default-deny for all non-service_role callers)

-- app_flags: Publicly readable so /config and clients can safely check flags
DROP POLICY IF EXISTS "Public can read app flags" ON public.app_flags;
CREATE POLICY "Public can read app flags"
    ON public.app_flags FOR SELECT
    USING (TRUE);
