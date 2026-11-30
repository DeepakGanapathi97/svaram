import 'server-only';
import { getDbClient } from '../db';
import { summarizeUsage, type UsageRow, type UsageSummary } from './pilot-stats';

export const INR_PER_USD = 86.5;
export const SPEND_CEILING_USD_MICROS = Number(process.env.PILOT_SPEND_CEILING_USD_MICROS) || 23_000_000;

export type PilotProfile = {
  id: string;
  email: string | null;
  full_name: string | null;
  status: string;
  role: string;
  created_at: string;
  last_seen_at: string | null;
  client_version: string | null;
};

// Pilot scale (tens of users), so 30 days of rows fit in one query.
export async function loadUsage(days = 30): Promise<UsageSummary> {
  const since = new Date(Date.now() - days * 24 * 3600 * 1000).toISOString();
  const { data, error } = await getDbClient()
    .from('usage_events')
    .select('user_id, http_status, cost_usd_micros, speech_seconds, audio_seconds, audio_tokens, total_ms, created_at')
    .gte('created_at', since)
    .order('created_at', { ascending: false })
    .limit(50_000);
  if (error) throw error;
  return summarizeUsage((data ?? []) as UsageRow[], Date.now());
}

export async function monthSpendUsdMicros(): Promise<number> {
  const now = new Date(Date.now() + 330 * 60 * 1000);
  const monthStartIst = Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), 1) - 330 * 60 * 1000;
  const { data, error } = await getDbClient()
    .from('usage_events')
    .select('cost_usd_micros')
    .gte('created_at', new Date(monthStartIst).toISOString())
    .limit(100_000);
  if (error) throw error;
  return (data ?? []).reduce((sum, r) => sum + (Number(r.cost_usd_micros) || 0), 0);
}

export async function listProfiles(search?: string, status?: string): Promise<PilotProfile[]> {
  let query = getDbClient()
    .from('profiles')
    .select('id, email, full_name, status, role, created_at, last_seen_at, client_version')
    .order('created_at', { ascending: false })
    .limit(500);
  if (status) query = query.eq('status', status);
  if (search) query = query.ilike('email', `%${search.replace(/[%_,()]/g, '')}%`);
  const { data, error } = await query;
  if (error) throw error;
  return (data ?? []) as PilotProfile[];
}

export async function emailsById(ids: string[]): Promise<Map<string, string>> {
  if (ids.length === 0) return new Map();
  const { data } = await getDbClient().from('profiles').select('id, email').in('id', ids);
  return new Map((data ?? []).map((p) => [p.id as string, (p.email as string) ?? '']));
}

export async function listFeedback(status: 'open' | 'resolved') {
  const { data, error } = await getDbClient()
    .from('feedback')
    .select('*')
    .eq('status', status)
    .order('created_at', { ascending: false })
    .limit(200);
  if (error) throw error;
  return data ?? [];
}

export async function listReleases() {
  const { data, error } = await getDbClient()
    .from('app_releases')
    .select('*')
    .order('published_at', { ascending: false })
    .limit(30);
  if (error) throw error;
  return data ?? [];
}

export async function listNotices() {
  const { data, error } = await getDbClient()
    .from('notices')
    .select('*')
    .order('created_at', { ascending: false })
    .limit(50);
  if (error) throw error;
  return data ?? [];
}

export async function openFeedbackCount(): Promise<number> {
  const { count } = await getDbClient().from('feedback').select('id', { count: 'exact', head: true }).eq('status', 'open');
  return count ?? 0;
}
