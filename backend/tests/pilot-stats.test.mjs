import test from 'node:test';
import assert from 'node:assert/strict';
import { summarizeUsage, inrFromUsdMicros, istDayKey } from '../lib/server/admin/pilot-stats.ts';

const NOW = Date.parse('2026-12-10T12:00:00+05:30');
const at = (iso) => new Date(Date.parse(iso)).toISOString();

const rows = [
  { user_id: 'a', http_status: 200, cost_usd_micros: 100, speech_seconds: 30, audio_seconds: 40, audio_tokens: 0, total_ms: 1000, created_at: at('2026-12-10T09:00:00+05:30') },
  { user_id: 'a', http_status: 200, cost_usd_micros: 200, speech_seconds: null, audio_seconds: 60, audio_tokens: 0, total_ms: 3000, created_at: at('2026-12-10T10:00:00+05:30') },
  { user_id: 'a', http_status: 500, cost_usd_micros: 0, speech_seconds: null, audio_seconds: 20, audio_tokens: 0, total_ms: 500, created_at: at('2026-12-09T10:00:00+05:30') },
  { user_id: 'a', http_status: 200, cost_usd_micros: 50, speech_seconds: null, audio_seconds: null, audio_tokens: 320, total_ms: 2000, created_at: at('2026-12-04T10:00:00+05:30') },
  { user_id: 'b', http_status: 200, cost_usd_micros: 10, speech_seconds: 6, audio_seconds: 6, audio_tokens: 0, total_ms: 800, created_at: at('2026-12-01T10:00:00+05:30') },
];

test('istDayKey uses the India calendar day', () => {
  assert.equal(istDayKey('2026-12-09T20:00:00Z'), '2026-12-10');
  assert.equal(istDayKey('2026-12-09T18:00:00Z'), '2026-12-09');
});

test('summarizeUsage builds per-user and total stats', () => {
  const s = summarizeUsage(rows, NOW);
  const a = s.users.get('a');
  assert.equal(a.dictations, 4);
  assert.equal(a.failures, 1);
  assert.equal(a.costUsdMicros, 350);
  // 30 + 60 + 10 (320 audio tokens / 32); failed calls do not count as minutes.
  assert.equal(a.speechSeconds, 100);
  assert.equal(a.todaySeconds, 90);
  assert.equal(a.medianMs, 2000);
  assert.equal(a.activeDays7, 2);
  assert.equal(a.lastAt, rows[1].created_at);

  assert.equal(s.users.get('b').activeDays7, 0);
  assert.equal(s.totals.dictations, 5);
  assert.equal(s.totals.failures, 1);
  assert.equal(s.totals.today, 2);
  assert.equal(s.totals.costUsdMicros, 360);
  assert.equal(s.totals.activeUsers7, 1);
  assert.equal(s.totals.medianMs, 1000);
});

test('summarizeUsage counts successful dictations per IST day, ending today', () => {
  const s = summarizeUsage(rows, NOW);
  assert.equal(s.daily.length, 30);
  assert.deepEqual(s.daily.at(-1), { day: '2026-12-10', count: 2 });
  assert.equal(s.daily.find((d) => d.day === '2026-12-09').count, 0);
  assert.equal(s.daily.find((d) => d.day === '2026-12-04').count, 1);
  assert.equal(s.daily.find((d) => d.day === '2026-12-01').count, 1);
  assert.equal(s.daily[0].day, '2026-11-11');
});

test('summarizeUsage handles no rows', () => {
  const s = summarizeUsage([], NOW);
  assert.equal(s.users.size, 0);
  assert.equal(s.totals.medianMs, null);
});

test('inrFromUsdMicros converts at the given rate', () => {
  assert.equal(inrFromUsdMicros(23_000_000, 86.5), 1989.5);
});
