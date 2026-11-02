-- Migration 20261102000007_admin_economics_breakdown.sql
-- ADM-04: Economics reporting RPCs for budget status, route costs, and top users

-- 1. admin_budget_status: Returns current month's free-minute budget caps and commitments
CREATE OR REPLACE FUNCTION public.admin_budget_status(p_month_key TEXT DEFAULT TO_CHAR((NOW() AT TIME ZONE 'Asia/Kolkata'), 'YYYY-MM'))
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_row RECORD;
    v_result JSONB;
BEGIN
    SELECT * INTO v_row
    FROM public.free_minute_budget
    WHERE month_key = p_month_key;

    IF NOT FOUND THEN
        RETURN jsonb_build_object(
            'month_key', p_month_key,
            'trial_referral_cap_paise', 500000,
            'trial_referral_committed_paise', 0,
            'trial_referral_spent_paise', 0,
            'fallback_cap_paise', 250000,
            'fallback_committed_paise', 0,
            'fallback_spent_paise', 0,
            'trial_referral_pct', 0.0,
            'fallback_pct', 0.0
        );
    END IF;

    v_result := jsonb_build_object(
        'month_key', v_row.month_key,
        'trial_referral_cap_paise', v_row.trial_referral_cap_paise,
        'trial_referral_committed_paise', v_row.trial_referral_committed_paise,
        'trial_referral_spent_paise', v_row.trial_referral_spent_paise,
        'fallback_cap_paise', v_row.fallback_cap_paise,
        'fallback_committed_paise', v_row.fallback_committed_paise,
        'fallback_spent_paise', v_row.fallback_spent_paise,
        'trial_referral_pct', ROUND(
            ((v_row.trial_referral_spent_paise + v_row.trial_referral_committed_paise)::NUMERIC / 
             NULLIF(v_row.trial_referral_cap_paise, 0)::NUMERIC) * 100.0,
            1
        ),
        'fallback_pct', ROUND(
            ((v_row.fallback_spent_paise + v_row.fallback_committed_paise)::NUMERIC / 
             NULLIF(v_row.fallback_cap_paise, 0)::NUMERIC) * 100.0,
            1
        )
    );

    RETURN v_result;
END;
$$;

-- 2. admin_route_costs: Breakdown of usage and cost by model route
CREATE OR REPLACE FUNCTION public.admin_route_costs(
    p_from TIMESTAMPTZ DEFAULT (NOW() - INTERVAL '30 days'),
    p_to TIMESTAMPTZ DEFAULT NOW()
)
RETURNS TABLE (
    route_id TEXT,
    event_count BIGINT,
    billed_seconds BIGINT,
    cost_micro_usd BIGINT,
    avg_latency_ms NUMERIC,
    cost_inr NUMERIC
)
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
    RETURN QUERY
    SELECT
        COALESCE(de.route_id, 'unassigned') AS route_id,
        COUNT(*)::BIGINT AS event_count,
        COALESCE(SUM(de.billed_seconds), 0)::BIGINT AS billed_seconds,
        COALESCE(SUM(de.cost_micro_usd), 0)::BIGINT AS cost_micro_usd,
        ROUND(AVG((de.server_timings_ms->>'total')::NUMERIC), 0) AS avg_latency_ms,
        ROUND((COALESCE(SUM(de.cost_micro_usd), 0) * 85.5 / 1000000.0)::NUMERIC, 2) AS cost_inr
    FROM public.dictation_events de
    WHERE de.created_at >= p_from AND de.created_at <= p_to
    GROUP BY de.route_id
    ORDER BY billed_seconds DESC;
END;
$$;

-- 3. admin_top_users_usage: Top heaviest users by usage seconds
CREATE OR REPLACE FUNCTION public.admin_top_users_usage(
    p_limit INT DEFAULT 20
)
RETURNS TABLE (
    user_id UUID,
    email TEXT,
    full_name TEXT,
    total_seconds BIGINT,
    total_minutes NUMERIC,
    paid_seconds BIGINT,
    trial_seconds BIGINT,
    cost_micro_usd BIGINT,
    dictation_count BIGINT
)
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
    RETURN QUERY
    SELECT
        p.id AS user_id,
        p.email,
        COALESCE(p.full_name, 'Unknown') AS full_name,
        COALESCE(SUM(de.billed_seconds), 0)::BIGINT AS total_seconds,
        ROUND((COALESCE(SUM(de.billed_seconds), 0) / 60.0)::NUMERIC, 1) AS total_minutes,
        COALESCE(w.paid_seconds, 0)::BIGINT AS paid_seconds,
        COALESCE(w.trial_seconds, 0)::BIGINT AS trial_seconds,
        COALESCE(SUM(de.cost_micro_usd), 0)::BIGINT AS cost_micro_usd,
        COUNT(de.id)::BIGINT AS dictation_count
    FROM public.profiles p
    LEFT JOIN public.wallets w ON w.user_id = p.id
    LEFT JOIN public.dictation_events de ON de.user_id = p.id
    GROUP BY p.id, p.email, p.full_name, w.paid_seconds, w.trial_seconds
    ORDER BY total_seconds DESC
    LIMIT p_limit;
END;
$$;

-- 4. Restrict grants to service_role only
REVOKE EXECUTE ON FUNCTION public.admin_budget_status(TEXT) FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_budget_status(TEXT) TO service_role;

REVOKE EXECUTE ON FUNCTION public.admin_route_costs(TIMESTAMPTZ, TIMESTAMPTZ) FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_route_costs(TIMESTAMPTZ, TIMESTAMPTZ) TO service_role;

REVOKE EXECUTE ON FUNCTION public.admin_top_users_usage(INT) FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_top_users_usage(INT) TO service_role;
