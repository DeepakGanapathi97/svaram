-- Migration 20261102000008_admin_growth.sql
-- ADM-07: Growth reporting RPCs for referrals summary and founding cohort tracking

-- 1. admin_referrals_summary: Aggregated referral performance and top referrers
CREATE OR REPLACE FUNCTION public.admin_referrals_summary()
RETURNS JSONB
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_total BIGINT;
    v_rewarded BIGINT;
    v_pending BIGINT;
    v_top_referrers JSONB;
BEGIN
    SELECT
        COUNT(*),
        COUNT(*) FILTER (WHERE status = 'rewarded'),
        COUNT(*) FILTER (WHERE status = 'signed_up')
    INTO
        v_total,
        v_rewarded,
        v_pending
    FROM public.referrals;

    SELECT COALESCE(jsonb_agg(r), '[]'::JSONB) INTO v_top_referrers
    FROM (
        SELECT
            p.id AS referrer_id,
            p.email,
            COALESCE(p.full_name, 'Unknown') AS full_name,
            p.referral_code,
            COUNT(ref.id) AS total_referrals,
            COUNT(ref.id) FILTER (WHERE ref.status = 'rewarded') AS rewarded_referrals
        FROM public.referrals ref
        JOIN public.profiles p ON p.id = ref.referrer_id
        GROUP BY p.id, p.email, p.full_name, p.referral_code
        ORDER BY total_referrals DESC, rewarded_referrals DESC
        LIMIT 10
    ) r;

    RETURN jsonb_build_object(
        'total_referrals', v_total,
        'rewarded_referrals', v_rewarded,
        'pending_referrals', v_pending,
        'top_referrers', v_top_referrers
    );
END;
$$;

-- 2. admin_founding_cohort: Status of first 25 founding users and activation rate
CREATE OR REPLACE FUNCTION public.admin_founding_cohort(p_limit INT DEFAULT 25)
RETURNS TABLE (
    user_id UUID,
    email TEXT,
    full_name TEXT,
    created_at TIMESTAMPTZ,
    status TEXT,
    founding_credit_granted BOOLEAN,
    dictation_count BIGINT,
    total_minutes NUMERIC,
    paid_seconds BIGINT,
    trial_seconds BIGINT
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
        p.created_at,
        p.status,
        EXISTS (
            SELECT 1 FROM public.ledger_entries l
            WHERE l.user_id = p.id AND l.kind = 'founding_credit'
        ) AS founding_credit_granted,
        COUNT(de.id)::BIGINT AS dictation_count,
        ROUND((COALESCE(SUM(de.billed_seconds), 0) / 60.0)::NUMERIC, 1) AS total_minutes,
        COALESCE(w.paid_seconds, 0)::BIGINT AS paid_seconds,
        COALESCE(w.trial_seconds, 0)::BIGINT AS trial_seconds
    FROM public.profiles p
    LEFT JOIN public.wallets w ON w.user_id = p.id
    LEFT JOIN public.dictation_events de ON de.user_id = p.id
    GROUP BY p.id, p.email, p.full_name, p.created_at, p.status, w.paid_seconds, w.trial_seconds
    ORDER BY p.created_at ASC
    LIMIT p_limit;
END;
$$;

-- 3. Grants: service_role only
REVOKE EXECUTE ON FUNCTION public.admin_referrals_summary FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_referrals_summary TO service_role;

REVOKE EXECUTE ON FUNCTION public.admin_founding_cohort FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.admin_founding_cohort TO service_role;
