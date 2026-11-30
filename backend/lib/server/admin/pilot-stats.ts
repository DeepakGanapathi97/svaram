// Pure aggregation for the pilot admin dashboard. No imports, so tests load it directly.

export type UsageRow = {
  user_id: string;
  http_status: number;
  cost_usd_micros: number | string;
  speech_seconds: number | string | null;
  audio_seconds: number | string | null;
  audio_tokens: number | null;
  total_ms: number;
  created_at: string;
};

export type UserStats = {
  dictations: number;
  failures: number;
  speechSeconds: number;
  todaySeconds: number;
  costUsdMicros: number;
  medianMs: number | null;
  // Days in the last 7 (IST) with at least one successful dictation.
  activeDays7: number;
  // Days in the last 7 with 3 or more successful dictations (the pilot's "active day").
  engagedDays7: number;
  lastAt: string | null;
};

export type UsageSummary = {
  users: Map<string, UserStats>;
  totals: {
    dictations: number;
    failures: number;
    today: number;
    costUsdMicros: number;
    medianMs: number | null;
    activeUsers7: number;
  };
  // Successful dictations per IST day, oldest first, ending today.
  daily: { day: string; count: number }[];
};

const IST_OFFSET_MS = 330 * 60 * 1000;
const DAY_MS = 24 * 3600 * 1000;

export function istDayKey(iso: string | number): string {
  const t = typeof iso === 'number' ? iso : Date.parse(iso);
  return new Date(t + IST_OFFSET_MS).toISOString().slice(0, 10);
}

function lowerMedian(values: number[]): number | null {
  if (values.length === 0) return null;
  const sorted = [...values].sort((a, b) => a - b);
  return sorted[Math.floor((sorted.length - 1) / 2)];
}

function seconds(row: UsageRow): number {
  if (row.speech_seconds !== null) return Number(row.speech_seconds);
  if (row.audio_seconds !== null) return Number(row.audio_seconds);
  return (row.audio_tokens ?? 0) / 32;
}

export function summarizeUsage(rows: UsageRow[], now: number, days = 30): UsageSummary {
  const today = istDayKey(now);
  const daily = Array.from({ length: days }, (_, i) => ({ day: istDayKey(now - (days - 1 - i) * DAY_MS), count: 0 }));
  const dayIndex = new Map(daily.map((d, i) => [d.day, i]));
  const window = new Set(Array.from({ length: 7 }, (_, i) => istDayKey(now - i * DAY_MS)));
  const perUser = new Map<string, { stats: UserStats; ms: number[]; days: Map<string, number> }>();
  const allMs: number[] = [];
  const totals = { dictations: 0, failures: 0, today: 0, costUsdMicros: 0, medianMs: null as number | null, activeUsers7: 0 };

  for (const row of rows) {
    let entry = perUser.get(row.user_id);
    if (!entry) {
      entry = {
        stats: { dictations: 0, failures: 0, speechSeconds: 0, todaySeconds: 0, costUsdMicros: 0, medianMs: null, activeDays7: 0, engagedDays7: 0, lastAt: null },
        ms: [],
        days: new Map(),
      };
      perUser.set(row.user_id, entry);
    }
    const s = entry.stats;
    const ok = row.http_status < 400;
    const day = istDayKey(row.created_at);
    const cost = Number(row.cost_usd_micros) || 0;

    s.dictations += 1;
    totals.dictations += 1;
    s.costUsdMicros += cost;
    totals.costUsdMicros += cost;
    if (day === today) totals.today += 1;
    if (!s.lastAt || row.created_at > s.lastAt) s.lastAt = row.created_at;

    if (!ok) {
      s.failures += 1;
      totals.failures += 1;
      continue;
    }
    const slot = dayIndex.get(day);
    if (slot !== undefined) daily[slot].count += 1;
    const secs = seconds(row);
    s.speechSeconds += secs;
    if (day === today) s.todaySeconds += secs;
    entry.ms.push(row.total_ms);
    allMs.push(row.total_ms);
    if (window.has(day)) entry.days.set(day, (entry.days.get(day) ?? 0) + 1);
  }

  const users = new Map<string, UserStats>();
  perUser.forEach((entry, id) => {
    entry.stats.medianMs = lowerMedian(entry.ms);
    entry.stats.activeDays7 = entry.days.size;
    entry.stats.engagedDays7 = Array.from(entry.days.values()).filter((n) => n >= 3).length;
    if (entry.stats.activeDays7 > 0) totals.activeUsers7 += 1;
    users.set(id, entry.stats);
  });
  totals.medianMs = lowerMedian(allMs);
  return { users, totals, daily };
}

export function inrFromUsdMicros(micros: number, inrPerUsd: number): number {
  return Math.round((micros / 1_000_000) * inrPerUsd * 100) / 100;
}
