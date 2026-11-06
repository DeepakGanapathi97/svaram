-- Migration 20261103000001_standardize_gemini_35_flash_lite.sql
-- Standardize all routes and default pricing on single-pass gemini-3.5-flash-lite

-- 1. Insert gemini-3.5-flash-lite pricing into provider_prices
INSERT INTO public.provider_prices (id, model_id, price_text_input_per_million, price_audio_input_per_million, price_output_per_million, usd_to_inr_rate, effective_from, created_at)
VALUES (
    gen_random_uuid(),
    'gemini-3.5-flash-lite',
    0.3000,
    0.3000,
    2.5000,
    88.00,
    NOW(),
    NOW()
);

-- 2. Update model_routes to standardize on gemini-3.5-flash-lite
UPDATE public.model_routes
SET 
    kind = 'single-pass',
    provider_models = '{"primary": "gemini-3.5-flash-lite"}'::jsonb,
    generation_settings = '{"temperature": 0.2, "max_output_tokens": 2048, "minimal_thinking": true}'::jsonb,
    updated_at = NOW()
WHERE id = 'route_single_pass_v1' OR id = 'route_two_pass_v1';

UPDATE public.model_routes
SET 
    kind = 'single-pass',
    provider_models = '{"primary": "gemini-3.5-flash-lite"}'::jsonb,
    generation_settings = '{"temperature": 0.0, "max_output_tokens": 2048}'::jsonb,
    updated_at = NOW()
WHERE id = 'route_direct_v1';
