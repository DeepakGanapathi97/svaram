import 'server-only';
import { after } from 'next/server';
import { getDbClient } from './db';
import { defaultDeps, type ProxyDeps, type ProxyUsers, type UsageEvent } from './gemini-proxy';
import { tokenConfig } from './session-user';
import { verifyUserToken } from './user-token';

// Alert in the logs once this IST month's model spend passes 80% of the ceiling.
// Default ceiling: about ₹2,000 at ₹86.5 per USD.
const DEFAULT_CEILING_USD_MICROS = 23_000_000;

function ceilingMicros(): number {
  const n = Number(process.env.PILOT_SPEND_CEILING_USD_MICROS);
  return Number.isFinite(n) && n > 0 ? n : DEFAULT_CEILING_USD_MICROS;
}

function toRow(e: UsageEvent) {
  return {
    request_id: e.requestId,
    user_id: e.userId,
    mode: e.mode,
    app_category: e.appCategory,
    model: e.model,
    prompt_tokens: e.promptTokens,
    output_tokens: e.outputTokens,
    thinking_tokens: e.thinkingTokens,
    audio_tokens: e.audioTokens,
    audio_seconds: e.audioSeconds,
    speech_seconds: e.speechSeconds,
    ttfb_ms: e.ttfbMs,
    total_ms: e.totalMs,
    http_status: e.httpStatus,
    cost_usd_micros: e.costUsdMicros,
    client_version: e.clientVersion,
  };
}

let users: ProxyUsers | null | undefined;

// Returns null when Supabase is not configured, so the proxy keeps serving
// client-key callers instead of failing every request.
function liveUsers(): ProxyUsers | null {
  if (users !== undefined) return users;
  try {
    const config = tokenConfig();
    const db = getDbClient();
    users = {
      verify: (token) => verifyUserToken(token, config),
      usedSecondsToday: async (userId) => {
        const { data, error } = await db.rpc('usage_today_seconds', { p_user_id: userId });
        if (error) throw error;
        return Number(data) || 0;
      },
      record: async (event) => {
        const { data, error } = await db.rpc('record_usage_event', { p_event: toRow(event) });
        if (error) {
          console.log(JSON.stringify({ event: 'usage_record_failed', code: error.code }));
          return;
        }
        const total = Number(data) || 0;
        const ceiling = ceilingMicros();
        if (total >= ceiling * 0.8) {
          console.log(JSON.stringify({ event: 'spend_alert', month_usd_micros: total, ceiling_usd_micros: ceiling }));
        }
      },
    };
  } catch {
    console.log(JSON.stringify({ event: 'user_auth_disabled', reason: 'supabase env missing' }));
    users = null;
  }
  return users;
}

export function proxyDeps(): ProxyDeps {
  const live = liveUsers();
  return {
    ...defaultDeps(),
    ...(live ? { users: live } : {}),
    defer: (task) => after(task),
  };
}
