-- Migration 20261102000009_admin_reliability.sql
-- ADM-05: Enhanced reliability telemetry, NFR-01 target tracking, and slow dictation inspection

-- 1. Update admin_reliability with both server and client latency percentiles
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
    p95_latency_ms NUMERIC,
    client_p50_ms NUMERIC,
    client_p95_ms NUMERIC
)
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
BEGIN
    RETURN QUERY
    SELECT
        COALESCE(e.platform, 'unknown') AS platform,
        COALESCE(e.route_id, 'default') AS route_id,
        COALESCE(e.client_version, 'unknown') AS client_version,
        COUNT(*)::BIGINT AS total_events,
        COUNT(*) FILTER (WHERE e.status IN ('failed', 'refused', 'error'))::BIGINT AS error_count,
        ROUND(COALESCE(PERCENTILE_CONT(0.50) WITHIN GROUP (ORDER BY COALESCE((e.timings_server->>'total')::NUMERIC, (e.timings_server->>'total_ms')::NUMERIC, 0)), 0), 0) AS p50_latency_ms,
        ROUND(COALESCE(PERCENTILE_CONT(0.95) WITHIN GROUP (ORDER BY COALESCE((e.timings_server->>'total')::NUMERIC, (e.timings_server->>'total_ms')::NUMERIC, 0)), 0), 0) AS p95_latency_ms,
        ROUND(COALESCE(PERCENTILE_CONT(0.50) WITHIN GROUP (ORDER BY COALESCE((e.timings_client->>'inserted_ms')::NUMERIC, 0)), 0), 0) AS client_p50_ms,
        ROUND(COALESCE(PERCENTILE_CONT(0.95) WITHIN GROUP (ORDER BY COALESCE((e.timings_client->>'inserted_ms')::NUMERIC, 0)), 0), 0) AS client_p95_ms
    FROM public.dictation_events e
    WHERE e.created_at >= p_from AND e.created_at <= p_to
    GROUP BY e.platform, e.route_id, e.client_version
    ORDER BY total_events DESC;
END;
$$;

-- 2. Recent slow or failed dictations for Vercel log tracing
CREATE OR REPLACE FUNCTION public.admin_recent_slow_dictations(
    p_limit INT DEFAULT 25
)
RETURNS TABLE (
    id UUID,
    created_at TIMESTAMPTZ,
    platform TEXT,
    route_id TEXT,
    client_version TEXT,
    status TEXT,
    error_code TEXT,
    server_total_ms NUMERIC,
    client_inserted_ms NUMERIC,
    insertion_outcome TEXT,
    network_type TEXT,
    fraud_flag BOOLEAN
)
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
BEGIN
    RETURN QUERY
    SELECT
        e.id,
        e.created_at,
        e.platform,
        e.route_id,
        e.client_version,
        e.status,
        e.error_code,
        ROUND(COALESCE((e.timings_server->>'total')::NUMERIC, (e.timings_server->>'total_ms')::NUMERIC, 0), 0) AS server_total_ms,
        ROUND(COALESCE((e.timings_client->>'inserted_ms')::NUMERIC, 0), 0) AS client_inserted_ms,
        e.insertion_outcome,
        e.network_type,
        e.fraud_flag
    FROM public.dictation_events e
    WHERE e.status IN ('failed', 'refused', 'reversed')
       OR COALESCE((e.timings_server->>'total')::NUMERIC, 0) > 1500
       OR COALESCE((e.timings_client->>'inserted_ms')::NUMERIC, 0) > 1500
    ORDER BY e.created_at DESC
    LIMIT p_limit;
END;
$$;

-- 3. Error code frequency breakdown
CREATE OR REPLACE FUNCTION public.admin_errors_breakdown(
    p_days INT DEFAULT 7
)
RETURNS TABLE (
    error_code TEXT,
    platform TEXT,
    occurrences BIGINT
)
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
BEGIN
    RETURN QUERY
    SELECT
        COALESCE(e.error_code, 'UNKNOWN') AS error_code,
        COALESCE(e.platform, 'unknown') AS platform,
        COUNT(*)::BIGINT AS occurrences
    FROM public.dictation_events e
    WHERE e.created_at >= (NOW() - (p_days || ' days')::INTERVAL)
      AND (e.status IN ('failed', 'refused', 'reversed') OR e.error_code IS NOT NULL)
    GROUP BY e.error_code, e.platform
    ORDER BY occurrences DESC;
END;
$$;

-- Access Control: Revoke public and grant service_role only
REVOKE ALL ON FUNCTION public.admin_reliability(TIMESTAMPTZ, TIMESTAMPTZ) FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_reliability(TIMESTAMPTZ, TIMESTAMPTZ) TO service_role;

REVOKE ALL ON FUNCTION public.admin_recent_slow_dictations(INT) FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_recent_slow_dictations(INT) TO service_role;

REVOKE ALL ON FUNCTION public.admin_errors_breakdown(INT) FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_errors_breakdown(INT) TO service_role;
