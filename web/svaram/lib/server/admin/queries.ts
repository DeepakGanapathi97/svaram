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
}

export interface AdminGrowthWeek {
  week_start: string;
  signups: number;
  approvals: number;
  first_dictations: number;
  topups: number;
  referrals_awarded: number;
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
