-- Migration 20261102000006_admin_reporting.sql
-- ADM-02: Admin reporting SQL functions and analytical performance indexes

-- 1. Create Performance Indexes for Reporting
CREATE INDEX IF NOT EXISTS idx_dictation_events_created_at
    ON public.dictation_events(created_at);

CREATE INDEX IF NOT EXISTS idx_dictation_events_user_created
    ON public.dictation_events(user_id, created_at);

CREATE INDEX IF NOT EXISTS idx_dictation_events_status_created
    ON public.dictation_events(status, created_at);

CREATE INDEX IF NOT EXISTS idx_ledger_entries_user_created
    ON public.ledger_entries(user_id, created_at);

CREATE INDEX IF NOT EXISTS idx_ledger_entries_kind_created
    ON public.ledger_entries(kind, created_at);

-- 2. admin_user_list: Keyset pagination for fast admin user browsing
CREATE OR REPLACE FUNCTION public.admin_user_list(
    p_search TEXT DEFAULT NULL,
    p_status TEXT DEFAULT NULL,
    p_after_created_at TIMESTAMPTZ DEFAULT NULL,
    p_after_id UUID DEFAULT NULL,
    p_limit INT DEFAULT 50
)
RETURNS TABLE (
    id UUID,
    email TEXT,
    full_name TEXT,
    avatar_url TEXT,
    status TEXT,
    role TEXT,
    platform TEXT,
    platform_interest TEXT,
    trial_seconds INT,
    paid_seconds INT,
    created_at TIMESTAMPTZ
)
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_limit INT := LEAST(GREATEST(p_limit, 1), 100);
BEGIN
    RETURN QUERY
    SELECT
        p.id,
        p.email,
        p.full_name,
        p.avatar_url,
        p.status,
        p.role,
        p.platform,
        p.platform_interest,
        COALESCE(w.trial_seconds, 0) AS trial_seconds,
        COALESCE(w.paid_seconds, 0) AS paid_seconds,
        p.created_at
    FROM public.profiles p
    LEFT JOIN public.wallets w ON w.user_id = p.id
    WHERE
        (p_status IS NULL OR p.status = p_status)
        AND (
            p_search IS NULL
            OR p.email ILIKE ('%' || p_search || '%')
            OR p.full_name ILIKE ('%' || p_search || '%')
        )
        AND (
            p_after_created_at IS NULL
            OR (p.created_at, p.id) < (p_after_created_at, p_after_id)
        )
    ORDER BY p.created_at DESC, p.id DESC
    LIMIT v_limit;
END;
$$;

-- 3. admin_user_detail: Comprehensive profile, wallet, referral, and usage summary
CREATE OR REPLACE FUNCTION public.admin_user_detail(p_user_id UUID)
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_profile RECORD;
    v_wallet RECORD;
    v_referrals_count INT;
    v_dictations_count INT;
    v_total_seconds_dictated INT;
    v_result JSONB;
BEGIN
    SELECT * INTO v_profile FROM public.profiles WHERE id = p_user_id;
    IF NOT FOUND THEN
        RETURN NULL;
    END IF;

    SELECT * INTO v_wallet FROM public.wallets WHERE user_id = p_user_id;

    SELECT COUNT(*) INTO v_referrals_count
    FROM public.referrals
    WHERE referrer_id = p_user_id;

    SELECT
        COUNT(*),
        COALESCE(SUM(server_duration_seconds), 0)
    INTO
        v_dictations_count,
        v_total_seconds_dictated
    FROM public.dictation_events
    WHERE user_id = p_user_id;

    v_result := jsonb_build_object(
        'profile', jsonb_build_object(
            'id', v_profile.id,
            'email', v_profile.email,
            'full_name', v_profile.full_name,
            'avatar_url', v_profile.avatar_url,
            'status', v_profile.status,
            'role', v_profile.role,
            'platform', v_profile.platform,
            'platform_interest', v_profile.platform_interest,
            'referral_code', v_profile.referral_code,
            'referred_by', v_profile.referred_by,
            'created_at', v_profile.created_at
        ),
        'wallet', jsonb_build_object(
            'trial_seconds', COALESCE(v_wallet.trial_seconds, 0),
            'paid_seconds', COALESCE(v_wallet.paid_seconds, 0),
            'status', COALESCE(v_wallet.status, 'active'),
            'trial_expires_at', v_wallet.trial_expires_at
        ),
        'metrics', jsonb_build_object(
            'referrals_count', v_referrals_count,
            'dictations_count', v_dictations_count,
            'total_seconds_dictated', v_total_seconds_dictated,
            'total_minutes_dictated', ROUND(v_total_seconds_dictated / 60.0, 1)
        )
    );

    RETURN v_result;
END;
$$;

-- 4. admin_overview: At-a-glance dashboard metrics for operator
CREATE OR REPLACE FUNCTION public.admin_overview(p_day DATE DEFAULT (NOW() AT TIME ZONE 'Asia/Kolkata')::DATE)
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_day_start TIMESTAMPTZ;
    v_day_end TIMESTAMPTZ;
    v_month_start TIMESTAMPTZ;
    v_month_key TEXT;

    v_pending_approvals INT;
    v_dictations_today INT;
    v_errors_today INT;
    v_error_rate NUMERIC;

    v_p50_latency_ms NUMERIC;
    v_p95_latency_ms NUMERIC;

    v_revenue_month_paise BIGINT;
    v_cost_month_micro_usd BIGINT;
    v_budget_used_paise BIGINT;

    v_kill_switch_row RECORD;
    v_kill_switch_enabled BOOLEAN := FALSE;
BEGIN
    -- Time boundaries in IST
    v_day_start := (p_day::TEXT || ' 00:00:00 Asia/Kolkata')::TIMESTAMPTZ;
    v_day_end := v_day_start + INTERVAL '1 day';
    v_month_start := DATE_TRUNC('month', v_day_start AT TIME ZONE 'Asia/Kolkata') AT TIME ZONE 'Asia/Kolkata';
    v_month_key := TO_CHAR(v_day_start AT TIME ZONE 'Asia/Kolkata', 'YYYY-MM');

    -- 1. Pending approvals count
    SELECT COUNT(*) INTO v_pending_approvals
    FROM public.profiles
    WHERE status = 'pending_approval';

    -- 2. Dictations today & errors today
    SELECT
        COUNT(*),
        COUNT(*) FILTER (WHERE status = 'error')
    INTO
        v_dictations_today,
        v_errors_today
    FROM public.dictation_events
    WHERE created_at >= v_day_start AND created_at < v_day_end;

    IF v_dictations_today > 0 THEN
        v_error_rate := ROUND((v_errors_today::NUMERIC / v_dictations_today::NUMERIC) * 100.0, 2);
    ELSE
        v_error_rate := 0.00;
    END IF;

    -- 3. Latency p50 and p95 today (from total server timing if available)
    SELECT
        COALESCE(PERCENTILE_CONT(0.50) WITHIN GROUP (ORDER BY (server_timings_ms->>'total')::NUMERIC), 0),
        COALESCE(PERCENTILE_CONT(0.95) WITHIN GROUP (ORDER BY (server_timings_ms->>'total')::NUMERIC), 0)
    INTO
        v_p50_latency_ms,
        v_p95_latency_ms
    FROM public.dictation_events
    WHERE created_at >= v_day_start AND created_at < v_day_end
      AND (server_timings_ms->>'total') IS NOT NULL;

    -- 4. Revenue this month net of GST (from paid top-ups minus refunds)
    SELECT
        COALESCE(SUM(amount_paise), 0)
    INTO
        v_revenue_month_paise
    FROM public.ledger_entries
    WHERE created_at >= v_month_start
      AND kind IN ('topup', 'refund');

    -- 5. Provider cost this month
    SELECT
        COALESCE(SUM(cost_micro_usd), 0)
    INTO
        v_cost_month_micro_usd
    FROM public.dictation_events
    WHERE created_at >= v_month_start;

    -- 6. Free-minute budget spent this month
    SELECT
        COALESCE(spent_paise, 0)
    INTO
        v_budget_used_paise
    FROM public.free_minute_budget
    WHERE month_key = v_month_key;

    -- 7. Kill-switch state
    SELECT (value->>'enabled')::BOOLEAN AS enabled INTO v_kill_switch_row
    FROM public.app_flags
    WHERE key = 'kill_switch';

    IF FOUND AND v_kill_switch_row.enabled IS NOT NULL THEN
        v_kill_switch_enabled := v_kill_switch_row.enabled;
    END IF;

    RETURN jsonb_build_object(
        'pending_approvals', v_pending_approvals,
        'dictations_today', v_dictations_today,
        'errors_today', v_errors_today,
        'error_rate_pct', v_error_rate,
        'p50_latency_ms', ROUND(v_p50_latency_ms, 0),
        'p95_latency_ms', ROUND(v_p95_latency_ms, 0),
        'revenue_month_inr', ROUND(v_revenue_month_paise / 100.0, 2),
        'cost_month_usd', ROUND(v_cost_month_micro_usd / 1000000.0, 4),
        'budget_used_inr', ROUND(COALESCE(v_budget_used_paise, 0) / 100.0, 2),
        'kill_switch_enabled', v_kill_switch_enabled
    );
END;
$$;

-- 5. admin_economics: Daily breakdown of revenue, provider costs, and gross margins
CREATE OR REPLACE FUNCTION public.admin_economics(
    p_from TIMESTAMPTZ DEFAULT (NOW() - INTERVAL '30 days'),
    p_to TIMESTAMPTZ DEFAULT NOW()
)
RETURNS TABLE (
    day DATE,
    revenue_paise BIGINT,
    provider_cost_micro_usd BIGINT,
    paid_seconds_consumed BIGINT,
    free_seconds_consumed BIGINT,
    gross_margin_pct NUMERIC
)
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
    RETURN QUERY
    WITH daily_rev AS (
        SELECT
            (created_at AT TIME ZONE 'Asia/Kolkata')::DATE AS d,
            SUM(amount_paise) AS rev_paise
        FROM public.ledger_entries
        WHERE created_at >= p_from AND created_at <= p_to
          AND kind IN ('topup', 'refund')
        GROUP BY 1
    ),
    daily_usage AS (
        SELECT
            (created_at AT TIME ZONE 'Asia/Kolkata')::DATE AS d,
            SUM(cost_micro_usd) AS cost_usd,
            SUM(billed_seconds) FILTER (WHERE user_id IS NOT NULL) AS billed_sec
        FROM public.dictation_events
        WHERE created_at >= p_from AND created_at <= p_to
        GROUP BY 1
    ),
    daily_buckets AS (
        SELECT
            (created_at AT TIME ZONE 'Asia/Kolkata')::DATE AS d,
            SUM(ABS(seconds_delta)) FILTER (WHERE bucket = 'paid' AND kind = 'usage') AS paid_sec,
            SUM(ABS(seconds_delta)) FILTER (WHERE bucket = 'trial' AND kind = 'usage') AS free_sec
        FROM public.ledger_entries
        WHERE created_at >= p_from AND created_at <= p_to
        GROUP BY 1
    )
    SELECT
        series.day,
        COALESCE(r.rev_paise, 0) AS revenue_paise,
        COALESCE(u.cost_usd, 0) AS provider_cost_micro_usd,
        COALESCE(b.paid_sec, 0) AS paid_seconds_consumed,
        COALESCE(b.free_sec, 0) AS free_seconds_consumed,
        CASE
            WHEN COALESCE(r.rev_paise, 0) > 0 THEN
                ROUND(
                    ((r.rev_paise - (COALESCE(u.cost_usd, 0) * 85.5 / 10000.0))::NUMERIC / r.rev_paise::NUMERIC) * 100.0,
                    2
                )
            ELSE 0.00
        END AS gross_margin_pct
    FROM (
        SELECT generate_series(
            (p_from AT TIME ZONE 'Asia/Kolkata')::DATE,
            (p_to AT TIME ZONE 'Asia/Kolkata')::DATE,
            '1 day'::INTERVAL
        )::DATE AS day
    ) series
    LEFT JOIN daily_rev r ON r.d = series.day
    LEFT JOIN daily_usage u ON u.d = series.day
    LEFT JOIN daily_buckets b ON b.d = series.day
    ORDER BY series.day DESC;
END;
$$;

-- 6. admin_reliability: Grouped latency and error analytics
CREATE OR REPLACE FUNCTION public.admin_reliability(
    p_from TIMESTAMPTZ DEFAULT (NOW() - INTERVAL '7 days'),
    p_to TIMESTAMPTZ DEFAULT NOW()
)
RETURNS TABLE (
    platform TEXT,
    route_id TEXT,
    client_version TEXT,
    total_events BIGINT,
    error_count BIGINT,
    p50_latency_ms NUMERIC,
    p95_latency_ms NUMERIC
)
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
    RETURN QUERY
    SELECT
        COALESCE(e.platform, 'unknown') AS platform,
        COALESCE(e.route_id, 'default') AS route_id,
        COALESCE(e.client_version, 'unknown') AS client_version,
        COUNT(*)::BIGINT AS total_events,
        COUNT(*) FILTER (WHERE e.status = 'error')::BIGINT AS error_count,
        ROUND(COALESCE(PERCENTILE_CONT(0.50) WITHIN GROUP (ORDER BY (e.server_timings_ms->>'total')::NUMERIC), 0), 0) AS p50_latency_ms,
        ROUND(COALESCE(PERCENTILE_CONT(0.95) WITHIN GROUP (ORDER BY (e.server_timings_ms->>'total')::NUMERIC), 0), 0) AS p95_latency_ms
    FROM public.dictation_events e
    WHERE e.created_at >= p_from AND e.created_at <= p_to
    GROUP BY e.platform, e.route_id, e.client_version
    ORDER BY total_events DESC;
END;
$$;

-- 7. admin_growth: Weekly cohort and funnel progression
CREATE OR REPLACE FUNCTION public.admin_growth(
    p_from TIMESTAMPTZ DEFAULT (NOW() - INTERVAL '60 days'),
    p_to TIMESTAMPTZ DEFAULT NOW()
)
RETURNS TABLE (
    week_start DATE,
    signups BIGINT,
    approvals BIGINT,
    first_dictations BIGINT,
    topups BIGINT,
    referrals_awarded BIGINT
)
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
    RETURN QUERY
    SELECT
        DATE_TRUNC('week', p.created_at AT TIME ZONE 'Asia/Kolkata')::DATE AS week_start,
        COUNT(*)::BIGINT AS signups,
        COUNT(*) FILTER (WHERE p.status = 'approved')::BIGINT AS approvals,
        (
            SELECT COUNT(DISTINCT d.user_id)::BIGINT
            FROM public.dictation_events d
            WHERE DATE_TRUNC('week', d.created_at AT TIME ZONE 'Asia/Kolkata')::DATE = DATE_TRUNC('week', p.created_at AT TIME ZONE 'Asia/Kolkata')::DATE
        ) AS first_dictations,
        (
            SELECT COUNT(DISTINCT l.user_id)::BIGINT
            FROM public.ledger_entries l
            WHERE l.kind = 'topup'
              AND DATE_TRUNC('week', l.created_at AT TIME ZONE 'Asia/Kolkata')::DATE = DATE_TRUNC('week', p.created_at AT TIME ZONE 'Asia/Kolkata')::DATE
        ) AS topups,
        (
            SELECT COUNT(*)::BIGINT
            FROM public.referrals r
            WHERE r.status = 'rewarded'
              AND DATE_TRUNC('week', r.created_at AT TIME ZONE 'Asia/Kolkata')::DATE = DATE_TRUNC('week', p.created_at AT TIME ZONE 'Asia/Kolkata')::DATE
        ) AS referrals_awarded
    FROM public.profiles p
    WHERE p.created_at >= p_from AND p.created_at <= p_to
    GROUP BY 1
    ORDER BY 1 DESC;
END;
$$;

-- 8. Restrict access: Only service_role can execute reporting functions
REVOKE EXECUTE ON FUNCTION public.admin_user_list FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_user_list TO service_role;

REVOKE EXECUTE ON FUNCTION public.admin_user_detail FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_user_detail TO service_role;

REVOKE EXECUTE ON FUNCTION public.admin_overview FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_overview TO service_role;

REVOKE EXECUTE ON FUNCTION public.admin_economics FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_economics TO service_role;

REVOKE EXECUTE ON FUNCTION public.admin_reliability FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_reliability TO service_role;

REVOKE EXECUTE ON FUNCTION public.admin_growth FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_growth TO service_role;
