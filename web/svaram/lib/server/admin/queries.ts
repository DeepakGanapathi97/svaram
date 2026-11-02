import 'server-only';
import { getDbClient } from '../db';
import { AppError } from '../errors';

export interface AdminUserListItem {
  id: string;
  email: string;
  full_name: string | null;
  avatar_url: string | null;
  status: string;
  role: string;
  platform: string | null;
  platform_interest: string | null;
  trial_seconds: number;
  paid_seconds: number;
  created_at: string;
}

export interface AdminUserDetail {
  profile: {
    id: string;
    email: string;
    full_name: string | null;
    avatar_url: string | null;
    status: string;
    role: string;
    platform: string | null;
    platform_interest: string | null;
    referral_code: string | null;
    referred_by: string | null;
    created_at: string;
  };
  wallet: {
    trial_seconds: number;
    paid_seconds: number;
    status: string;
    trial_expires_at: string | null;
  };
  metrics: {
    referrals_count: number;
    dictations_count: number;
    total_seconds_dictated: number;
    total_minutes_dictated: number;
  };
}

export interface AdminOverviewMetrics {
  pending_approvals: number;
  dictations_today: number;
  errors_today: number;
  error_rate_pct: number;
  p50_latency_ms: number;
  p95_latency_ms: number;
  revenue_month_inr: number;
  cost_month_usd: number;
  budget_used_inr: number;
  kill_switch_enabled: boolean;
}

export interface AdminEconomicsDay {
  day: string;
  revenue_paise: number;
  provider_cost_micro_usd: number;
  paid_seconds_consumed: number;
  free_seconds_consumed: number;
  gross_margin_pct: number;
}

export interface AdminReliabilityGroup {
  platform: string;
  route_id: string;
  client_version: string;
  total_events: number;
  error_count: number;
  p50_latency_ms: number;
  p95_latency_ms: number;
  client_p50_ms?: number;
  client_p95_ms?: number;
}

export interface AdminSlowDictation {
  id: string;
  created_at: string;
  platform: string;
  route_id: string;
  client_version: string;
  status: string;
  error_code: string | null;
  server_total_ms: number;
  client_inserted_ms: number;
  insertion_outcome: string | null;
  network_type: string | null;
  fraud_flag: boolean;
}

export interface AdminErrorBreakdownItem {
  error_code: string;
  platform: string;
  occurrences: number;
}

export interface AdminGrowthWeek {
  week_start: string;
  signups: number;
  approvals: number;
  first_dictations: number;
  topups: number;
  referrals_awarded: number;
}

export interface AdminBudgetStatus {
  month_key: string;
  trial_referral_cap_paise: number;
  trial_referral_committed_paise: number;
  trial_referral_spent_paise: number;
  fallback_cap_paise: number;
  fallback_committed_paise: number;
  fallback_spent_paise: number;
  trial_referral_pct: number;
  fallback_pct: number;
}

export interface AdminRouteCost {
  route_id: string;
  event_count: number;
  billed_seconds: number;
  cost_micro_usd: number;
  avg_latency_ms: number;
  cost_inr: number;
}

export interface AdminTopUser {
  user_id: string;
  email: string;
  full_name: string;
  total_seconds: number;
  total_minutes: number;
  paid_seconds: number;
  trial_seconds: number;
  cost_micro_usd: number;
  dictation_count: number;
}

export interface AdminTopReferrer {
  referrer_id: string;
  email: string;
  full_name: string;
  referral_code: string;
  total_referrals: number;
  rewarded_referrals: number;
}

export interface AdminReferralsSummary {
  total_referrals: number;
  rewarded_referrals: number;
  pending_referrals: number;
  top_referrers: AdminTopReferrer[];
}

export interface AdminFoundingCohortUser {
  user_id: string;
  email: string;
  full_name: string;
  created_at: string;
  status: string;
  founding_credit_granted: boolean;
  dictation_count: number;
  total_minutes: number;
  paid_seconds: number;
  trial_seconds: number;
}

export async function fetchAdminUserList(params: {
  search?: string;
  status?: string;
  afterCreatedAt?: string;
  afterId?: string;
  limit?: number;
}): Promise<AdminUserListItem[]> {
  const db = getDbClient();
  const { data, error } = await db.rpc('admin_user_list', {
    p_search: params.search || null,
    p_status: params.status || null,
    p_after_created_at: params.afterCreatedAt || null,
    p_after_id: params.afterId || null,
    p_limit: params.limit || 50,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to fetch admin user list: ${error.message}`);
  }

  return (data as AdminUserListItem[]) || [];
}

export async function fetchAdminUserDetail(userId: string): Promise<AdminUserDetail | null> {
  const db = getDbClient();
  const { data, error } = await db.rpc('admin_user_detail', {
    p_user_id: userId,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to fetch admin user detail: ${error.message}`);
  }

  return (data as AdminUserDetail) || null;
}

export async function fetchAdminOverview(day?: string): Promise<AdminOverviewMetrics> {
  const db = getDbClient();
  const { data, error } = await db.rpc('admin_overview', {
    p_day: day || null,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to fetch admin overview metrics: ${error.message}`);
  }

  return data as AdminOverviewMetrics;
}

export async function fetchAdminEconomics(from?: string, to?: string): Promise<AdminEconomicsDay[]> {
  const db = getDbClient();
  const { data, error } = await db.rpc('admin_economics', {
    p_from: from || null,
    p_to: to || null,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to fetch admin economics: ${error.message}`);
  }

  return (data as AdminEconomicsDay[]) || [];
}

export async function fetchAdminReliability(from?: string, to?: string): Promise<AdminReliabilityGroup[]> {
  const db = getDbClient();
  const { data, error } = await db.rpc('admin_reliability', {
    p_from: from || null,
    p_to: to || null,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to fetch admin reliability: ${error.message}`);
  }

  return (data as AdminReliabilityGroup[]) || [];
}

export async function fetchAdminSlowDictations(limit?: number): Promise<AdminSlowDictation[]> {
  const db = getDbClient();
  const { data, error } = await db.rpc('admin_recent_slow_dictations', {
    p_limit: limit || 25,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to fetch admin slow dictations: ${error.message}`);
  }

  return (data as AdminSlowDictation[]) || [];
}

export async function fetchAdminErrorsBreakdown(days?: number): Promise<AdminErrorBreakdownItem[]> {
  const db = getDbClient();
  const { data, error } = await db.rpc('admin_errors_breakdown', {
    p_days: days || 7,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to fetch admin errors breakdown: ${error.message}`);
  }

  return (data as AdminErrorBreakdownItem[]) || [];
}

export interface AdminRoutingOverview {
  routes: Array<{
    id: string;
    mode: string;
    kind: string;
    provider_models: Record<string, string>;
    generation_settings: Record<string, unknown>;
    prompt_version: string;
    fallback_route_id: string | null;
    is_enabled: boolean;
    updated_at: string;
  }>;
  prices: Array<{
    id: string;
    model_id: string;
    price_text_input_per_million: number;
    price_audio_input_per_million: number;
    price_output_per_million: number;
    usd_to_inr_rate: number;
    effective_from: string;
    created_at: string;
  }>;
  flags: Record<string, any>;
}

export async function fetchAdminRoutingOverview(): Promise<AdminRoutingOverview> {
  const db = getDbClient();
  const { data, error } = await db.rpc('admin_routing_overview');

  if (error) {
    throw new AppError('INTERNAL', `Failed to fetch admin routing overview: ${error.message}`);
  }

  return data as AdminRoutingOverview;
}

export async function fetchAdminGrowth(from?: string, to?: string): Promise<AdminGrowthWeek[]> {
  const db = getDbClient();
  const { data, error } = await db.rpc('admin_growth', {
    p_from: from || null,
    p_to: to || null,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to fetch admin growth: ${error.message}`);
  }

  return (data as AdminGrowthWeek[]) || [];
}

export async function fetchAdminBudgetStatus(monthKey?: string): Promise<AdminBudgetStatus> {
  const db = getDbClient();
  const { data, error } = await db.rpc('admin_budget_status', {
    p_month_key: monthKey || null,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to fetch admin budget status: ${error.message}`);
  }

  return data as AdminBudgetStatus;
}

export async function fetchAdminRouteCosts(from?: string, to?: string): Promise<AdminRouteCost[]> {
  const db = getDbClient();
  const { data, error } = await db.rpc('admin_route_costs', {
    p_from: from || null,
    p_to: to || null,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to fetch admin route costs: ${error.message}`);
  }

  return (data as AdminRouteCost[]) || [];
}

export async function fetchAdminTopUsers(limit?: number): Promise<AdminTopUser[]> {
  const db = getDbClient();
  const { data, error } = await db.rpc('admin_top_users_usage', {
    p_limit: limit || 20,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to fetch admin top users: ${error.message}`);
  }

  return (data as AdminTopUser[]) || [];
}

export async function fetchAdminReferralsSummary(): Promise<AdminReferralsSummary> {
  const db = getDbClient();
  const { data, error } = await db.rpc('admin_referrals_summary');

  if (error) {
    throw new AppError('INTERNAL', `Failed to fetch admin referrals summary: ${error.message}`);
  }

  return data as AdminReferralsSummary;
}

export async function fetchAdminFoundingCohort(limit?: number): Promise<AdminFoundingCohortUser[]> {
  const db = getDbClient();
  const { data, error } = await db.rpc('admin_founding_cohort', {
    p_limit: limit || 25,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to fetch admin founding cohort: ${error.message}`);
  }

  return (data as AdminFoundingCohortUser[]) || [];
}
