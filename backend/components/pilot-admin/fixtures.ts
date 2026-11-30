// Sample data for the development-only admin preview. Not imported by production pages.
import type { FeedbackItemView, NoticeView, OverviewData, ReleaseView, UserRowView } from './views';

const iso = (hoursAgo: number) => new Date(Date.now() - hoursAgo * 3600_000).toISOString();

export function fixtures(empty: boolean) {
  const users: UserRowView[] = [
    { id: '1', email: 'ananya.krishnan@example.com', status: 'approved', created_at: iso(300), last_seen_at: iso(1), client_version: '1.4.0', stats: { dictations: 412, failures: 3, speechSeconds: 9840, todaySeconds: 1260, costInr: 61.4, medianMs: 1180, activeDays7: 6, engagedDays7: 5 } },
    { id: '2', email: 'rahul.v@example.in', status: 'approved', created_at: iso(280), last_seen_at: iso(30), client_version: '1.3.2', stats: { dictations: 58, failures: 0, speechSeconds: 1430, todaySeconds: 0, costInr: 8.9, medianMs: 1320, activeDays7: 2, engagedDays7: 0 } },
    { id: '3', email: 'meera.subramaniam.longname.for.testing@example-company.co.in', status: 'pending_approval', created_at: iso(5), last_seen_at: null, client_version: null, stats: null },
    { id: '4', email: 'kiran@example.dev', status: 'restricted', created_at: iso(200), last_seen_at: iso(90), client_version: '1.2.0', stats: { dictations: 9, failures: 4, speechSeconds: 120, todaySeconds: 0, costInr: 0.6, medianMs: 2400, activeDays7: 1, engagedDays7: 0 } },
  ];
  const overview: OverviewData = {
    pending: users.filter((u) => u.status === 'pending_approval'),
    approvedCount: 2,
    activeUsers7: 2,
    today: 37,
    dictations: 479,
    failures: 7,
    medianMs: 1210,
    spendInr: 412,
    ceilingInr: 1990,
    openFeedback: 2,
    daily: Array.from({ length: 30 }, (_, i) => ({
      day: new Date(Date.now() + 330 * 60_000 - (29 - i) * 86_400_000).toISOString().slice(0, 10),
      count: i < 8 ? 0 : Math.round(6 + (i - 8) * 0.9 + ((i * 7) % 5) * 2 - (i % 7 === 5 || i % 7 === 6 ? 6 : 0)),
    })),
  };
  const feedback: FeedbackItemView[] = [
    { id: 1, email: 'ananya.krishnan@example.com', message: 'Tanglish mostly works but it wrote "romba" as "Rumba" twice in Slack. Otherwise the Smart mode for Cursor is excellent.', created_at: iso(3), app_version: '1.4.0', os_version: '15.2', app_category: 'chat', error_codes: [], recent_latency_ms: [1100, 1240, 980], last_dictation: 'romba nalla irukku, let us ship the build tomorrow morning' },
    { id: 2, email: 'kiran@example.dev', message: 'Pill froze after I unplugged my AirPods mid dictation.', created_at: iso(26), app_version: '1.2.0', os_version: '14.6', app_category: 'code', error_codes: ['AUDIO_ROUTE_LOST', 'ENGINE_UNAVAILABLE'], recent_latency_ms: [], last_dictation: null },
  ];
  const releases: ReleaseView[] = [
    { id: 3, version: '1.4.0', min_supported: '1.3.0', platform: 'macos', download_url: 'https://example.com/Svaram-1.4.0.dmg', published_at: iso(48) },
    { id: 2, version: '1.3.2', min_supported: '1.3.0', platform: 'macos', download_url: 'https://example.com/Svaram-1.3.2.dmg', published_at: iso(200) },
  ];
  const notices: NoticeView[] = [
    { id: 1, audience: null, title: 'Version 1.4.0 is out', body: 'Hold to talk is here. Download it from the website when you get a minute.', created_at: iso(47), expires_at: iso(-120) },
  ];
  return empty
    ? { overview: { ...overview, pending: [], approvedCount: 0, activeUsers7: 0, today: 0, dictations: 0, failures: 0, medianMs: null, spendInr: 0, openFeedback: 0, daily: overview.daily.map((d) => ({ ...d, count: 0 })) }, users: [], feedback: [], releases: [], notices: [] }
    : { overview, users, feedback, releases, notices };
}
