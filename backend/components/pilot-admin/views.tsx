import React from 'react';
import { Search } from 'lucide-react';
import {
  Badge,
  DangerButton,
  EmptyState,
  Field,
  PageHeader,
  PrimaryButton,
  Section,
  SecondaryButton,
  SegmentedLinks,
  fieldClass,
  formatDate,
  formatInr,
  formatMinutes,
  formatMs,
  formatRelative,
} from './ui';

export type FormAction = (form: FormData) => void | Promise<void>;

type UserStatsView = {
  dictations: number;
  failures: number;
  speechSeconds: number;
  todaySeconds: number;
  costInr: number;
  medianMs: number | null;
  activeDays7: number;
  engagedDays7: number;
};

export type UserRowView = {
  id: string;
  email: string | null;
  status: string;
  created_at: string;
  last_seen_at: string | null;
  client_version: string | null;
  stats: UserStatsView | null;
};

const STATUS: Record<string, { label: string; tone: 'success' | 'attention' | 'error' }> = {
  approved: { label: 'Approved', tone: 'success' },
  pending_approval: { label: 'Waiting', tone: 'attention' },
  restricted: { label: 'Restricted', tone: 'error' },
};

function StatusBadge({ status }: { status: string }) {
  const s = STATUS[status] ?? { label: status, tone: 'error' as const };
  return <Badge tone={s.tone}>{s.label}</Badge>;
}

function StatusForm({ action, userId, status, label, primary }: { action: FormAction; userId: string; status: string; label: string; primary?: boolean }) {
  const Button = primary ? PrimaryButton : SecondaryButton;
  return (
    <form action={action}>
      <input type="hidden" name="user_id" value={userId} />
      <input type="hidden" name="status" value={status} />
      <Button type="submit">{label}</Button>
    </form>
  );
}

// ---------- Overview ----------

export type OverviewData = {
  pending: { id: string; email: string | null; created_at: string }[];
  approvedCount: number;
  activeUsers7: number;
  today: number;
  dictations: number;
  failures: number;
  medianMs: number | null;
  spendInr: number;
  ceilingInr: number;
  openFeedback: number;
  daily: { day: string; count: number }[];
};

function shortDay(day: string): string {
  return new Date(`${day}T00:00:00+05:30`).toLocaleDateString('en-IN', { timeZone: 'Asia/Kolkata', day: 'numeric', month: 'short' });
}

// Dictations per day drawn as rounded waveform bars; today is the only amber bar.
function DailyChart({ daily }: { daily: OverviewData['daily'] }) {
  const max = Math.max(1, ...daily.map((d) => d.count));
  const today = daily.at(-1);
  const peak = daily.reduce((a, b) => (b.count > a.count ? b : a), daily[0]);
  const label = `Dictations per day for the last ${daily.length} days. Peak ${peak?.count ?? 0} on ${peak ? shortDay(peak.day) : ''}, today ${today?.count ?? 0}`;
  return (
    <figure className="px-5 pb-5">
      <div className="relative h-36" role="img" aria-label={label}>
        <div className="absolute inset-x-0 top-0 border-t border-dashed border-sv-hairline" aria-hidden />
        <span className="sv-caption absolute left-0 top-1 bg-sv-surface pr-1 text-sv-muted tabular-nums" aria-hidden>{max} max</span>
        <div className="absolute inset-0 flex items-end gap-1" aria-hidden>
          {daily.map((d, i) => {
            const isToday = i === daily.length - 1;
            const height = d.count === 0 ? 4 : Math.max(6, (d.count / max) * 144);
            return (
              <div key={d.day} className="group relative flex h-full flex-1 items-end justify-center">
                <div
                  className={`w-full max-w-[10px] rounded-full transition-colors duration-150 ${isToday ? 'bg-sv-accent-strong' : 'bg-sv-strong group-hover:bg-sv-muted'}`}
                  style={{ height }}
                />
                <span className="sv-caption pointer-events-none absolute -top-6 z-10 hidden whitespace-nowrap rounded-sv-micro bg-sv-selected px-1.5 py-0.5 text-sv-on-selected group-hover:block">
                  {shortDay(d.day)} · {d.count}
                </span>
              </div>
            );
          })}
        </div>
      </div>
      <figcaption className="sv-caption mt-2 flex justify-between text-sv-muted">
        <span>{daily[0] ? shortDay(daily[0].day) : ''}</span>
        <span className="text-sv-accent-ink">Today</span>
      </figcaption>
    </figure>
  );
}

function Figure({ label, value, note, tone }: { label: string; value: string; note?: string; tone?: 'attention' }) {
  return (
    <div className="px-5 py-4">
      <dt className="sv-control text-sv-ink2">{label}</dt>
      <dd className={`sv-figure mt-1 ${tone === 'attention' ? 'text-sv-accent-ink' : 'text-sv-ink'}`}>{value}</dd>
      {note ? <dd className="sv-caption mt-0.5 text-sv-muted">{note}</dd> : null}
    </div>
  );
}

export function OverviewView({ data, base = '', approve }: { data: OverviewData; base?: string; approve: FormAction }) {
  const failureRate = data.dictations ? (data.failures / data.dictations) * 100 : 0;
  const spendShare = data.ceilingInr ? Math.min(1, data.spendInr / data.ceilingInr) : 0;
  const nearCeiling = spendShare >= 0.8;

  return (
    <div className="mx-auto max-w-5xl space-y-6">
      <PageHeader title="Pilot" description="The last 30 days of the pilot, in IST" />

      {data.pending.length > 0 ? (
        <Section title="Waiting for approval" description="They can sign in but cannot dictate until you approve them">
          <ul className="divide-y divide-sv-hairline border-t border-sv-hairline">
            {data.pending.map((p) => (
              <li key={p.id} className="flex items-center justify-between gap-4 px-5 py-3">
                <div className="min-w-0">
                  <div className="sv-body-strong truncate text-sv-ink">{p.email ?? 'No email'}</div>
                  <div className="sv-caption text-sv-muted">Signed up {formatDate(p.created_at)}</div>
                </div>
                <StatusForm action={approve} userId={p.id} status="approved" label="Approve" primary />
              </li>
            ))}
          </ul>
        </Section>
      ) : null}

      <Section>
        <dl className="grid grid-cols-2 gap-px overflow-hidden rounded-sv-card bg-sv-hairline md:grid-cols-4 [&>div]:bg-sv-surface">
          <Figure label="Approved users" value={String(data.approvedCount)} />
          <Figure label="Used Svaram this week" value={String(data.activeUsers7)} note="At least one dictation in 7 days" />
          <Figure
            label="Failed"
            value={`${failureRate.toFixed(1)}%`}
            note={`${data.failures} of ${data.dictations.toLocaleString('en-IN')}`}
            tone={failureRate > 2 ? 'attention' : undefined}
          />
          <Figure label="Median wait" value={formatMs(data.medianMs)} note="Stop speaking to text pasted" />
        </dl>
      </Section>

      <Section>
        <div className="flex flex-wrap items-baseline justify-between gap-2 px-5 pb-4 pt-4">
          <h2 className="sv-section-title text-sv-ink">Dictations per day</h2>
          <p className="sv-control text-sv-ink2">
            <span className="sv-control-strong text-sv-ink tabular-nums">{data.today}</span> today
            <span className="mx-2 text-sv-muted">·</span>
            <span className="sv-control-strong text-sv-ink tabular-nums">{data.dictations.toLocaleString('en-IN')}</span> in 30 days
          </p>
        </div>
        {data.dictations === 0 ? (
          <EmptyState title="No dictations yet">The chart fills in as approved users start dictating. Each bar is one day in IST</EmptyState>
        ) : (
          <DailyChart daily={data.daily} />
        )}
      </Section>

      <div className="grid gap-6 md:grid-cols-3">
        <Section title="Model spend this month" className="md:col-span-2">
          <div className="px-5 pb-5">
            <div className="flex items-baseline gap-2">
              <span className={`sv-figure ${nearCeiling ? 'text-sv-accent-ink' : 'text-sv-ink'}`}>{formatInr(data.spendInr)}</span>
              <span className="sv-control text-sv-muted">of {formatInr(data.ceilingInr)} pilot ceiling</span>
            </div>
            <div
              className="mt-3 h-1.5 overflow-hidden rounded-full bg-sv-raised"
              role="meter"
              aria-valuemin={0}
              aria-valuemax={data.ceilingInr}
              aria-valuenow={data.spendInr}
              aria-label="Model spend against the pilot ceiling"
            >
              <div className={`h-full rounded-full ${nearCeiling ? 'bg-sv-error' : 'bg-sv-ink2'}`} style={{ width: `${Math.max(2, spendShare * 100)}%` }} />
            </div>
            {nearCeiling ? <p className="sv-control mt-2 text-sv-error-ink">Past 80% of the ceiling. Consider lowering the daily limit</p> : null}
          </div>
        </Section>
        <Section title="Feedback">
          <div className="px-5 pb-5">
            <p className="sv-body text-sv-ink2">
              {data.openFeedback === 0 ? 'No open reports' : `${data.openFeedback} open ${data.openFeedback === 1 ? 'report' : 'reports'}`}
            </p>
            <a href={`${base}/admin/feedback`} className="sv-control-strong mt-2 inline-block text-sv-accent-ink underline">
              Open the inbox
            </a>
          </div>
        </Section>
      </div>
    </div>
  );
}

// ---------- Users ----------

export function UsersView({
  rows,
  search,
  status,
  setStatus,
  remove,
}: {
  rows: UserRowView[];
  search?: string;
  status?: string;
  setStatus: FormAction;
  remove: FormAction;
}) {
  const filtered = Boolean(search || status);
  return (
    <div className="mx-auto max-w-7xl">
      <PageHeader title="Users" description="Approve, restrict or delete accounts. Usage covers the last 30 days">
        <form method="GET" className="flex flex-wrap items-center gap-2" role="search">
          <div className="relative">
            <Search size={14} strokeWidth={1.5} className="pointer-events-none absolute left-2.5 top-1/2 -translate-y-1/2 text-sv-muted" aria-hidden />
            <input name="search" defaultValue={search} placeholder="Search by email" aria-label="Search by email" className={`${fieldClass} w-56 pl-8`} />
          </div>
          <select name="status" defaultValue={status ?? ''} aria-label="Status" className={`${fieldClass} w-36`}>
            <option value="">All statuses</option>
            <option value="pending_approval">Waiting</option>
            <option value="approved">Approved</option>
            <option value="restricted">Restricted</option>
          </select>
          <SecondaryButton type="submit">Apply</SecondaryButton>
        </form>
      </PageHeader>

      <Section className="overflow-hidden">
        {rows.length === 0 ? (
          filtered ? (
            <EmptyState title="No users match">Clear the search or pick another status</EmptyState>
          ) : (
            <EmptyState title="No one has signed up yet">
              Share the download link with the pilot group. New accounts appear here as Waiting until you approve them
            </EmptyState>
          )
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[900px] text-left [&_td]:whitespace-nowrap [&_th]:whitespace-nowrap">
              <thead>
                <tr className="sv-caption-strong border-b border-sv-hairline text-sv-muted">
                  <th scope="col" className="px-5 py-2.5 font-medium">User</th>
                  <th scope="col" className="px-3 py-2.5 font-medium">Status</th>
                  <th scope="col" className="px-3 py-2.5 font-medium">Last seen</th>
                  <th scope="col" className="px-3 py-2.5 text-right font-medium">Minutes</th>
                  <th scope="col" className="px-3 py-2.5 text-right font-medium">Dictations</th>
                  <th scope="col" className="px-3 py-2.5 text-right font-medium">Median wait</th>
                  <th scope="col" className="px-3 py-2.5 text-right font-medium" title="Days in the last 7 with 3 or more dictations, out of days with any">Active days</th>
                  <th scope="col" className="px-3 py-2.5 text-right font-medium">Cost</th>
                  <th scope="col" className="px-5 py-2.5 font-medium"><span className="sr-only">Actions</span></th>
                </tr>
              </thead>
              <tbody className="sv-body divide-y divide-sv-hairline">
                {rows.map((u) => (
                  <tr key={u.id} className="align-middle text-sv-ink transition-colors duration-150 hover:bg-sv-inset">
                    <td className="px-5 py-3">
                      <div className="sv-body-strong max-w-[260px] truncate" title={u.email ?? undefined}>{u.email ?? 'No email'}</div>
                      <div className="sv-caption text-sv-muted">
                        Joined {formatDate(u.created_at)}{u.client_version ? ` · v${u.client_version}` : ''}
                      </div>
                    </td>
                    <td className="px-3 py-3"><StatusBadge status={u.status} /></td>
                    <td className="px-3 py-3 text-sv-ink2" title={u.last_seen_at ? formatDate(u.last_seen_at) : undefined}>{formatRelative(u.last_seen_at)}</td>
                    <td className="px-3 py-3 text-right">
                      <div>{formatMinutes(u.stats?.speechSeconds ?? 0)}</div>
                      <div className="sv-caption text-sv-muted">{formatMinutes(u.stats?.todaySeconds ?? 0)} today</div>
                    </td>
                    <td className="px-3 py-3 text-right">
                      <div>{(u.stats?.dictations ?? 0).toLocaleString('en-IN')}</div>
                      <div className={`sv-caption ${u.stats?.failures ? 'text-sv-error-ink' : 'text-sv-muted'}`}>{u.stats?.failures ?? 0} failed</div>
                    </td>
                    <td className="px-3 py-3 text-right">{formatMs(u.stats?.medianMs ?? null)}</td>
                    <td className="px-3 py-3 text-right">
                      <div>{u.stats?.engagedDays7 ?? 0}</div>
                      <div className="sv-caption text-sv-muted">of {u.stats?.activeDays7 ?? 0} used</div>
                    </td>
                    <td className="px-3 py-3 text-right text-sv-ink2">{formatInr(u.stats?.costInr ?? 0)}</td>
                    <td className="px-5 py-3">
                      <div className="flex items-center justify-end gap-1.5">
                        {u.status !== 'approved' ? <StatusForm action={setStatus} userId={u.id} status="approved" label="Approve" primary={u.status === 'pending_approval'} /> : null}
                        {u.status !== 'restricted' ? <StatusForm action={setStatus} userId={u.id} status="restricted" label="Restrict" /> : null}
                        <button
                          type="button"
                          popoverTarget={`delete-${u.id}`}
                          className="sv-control-strong rounded-sv-compact px-2 py-1.5 text-sv-error-ink transition-colors duration-150 hover:bg-sv-error-wash"
                        >
                          Delete
                        </button>
                        <div
                          id={`delete-${u.id}`}
                          popover="auto"
                          className="m-auto w-[min(360px,calc(100vw-32px))] whitespace-normal rounded-sv-card border border-sv-strong bg-sv-surface p-5 text-sv-ink shadow-[0_16px_48px_rgba(20,19,18,0.24)] backdrop:bg-[rgba(20,19,18,0.4)]"
                        >
                          <form action={remove}>
                            <h2 className="sv-section-title [overflow-wrap:anywhere]">Delete {u.email ?? 'this account'}?</h2>
                            <p className="sv-body mt-1.5 text-sv-ink2">Removes the account, its usage history and feedback. This cannot be undone.</p>
                            <input type="hidden" name="user_id" value={u.id} />
                            <input name="confirm" required pattern="DELETE" placeholder="Type DELETE" aria-label="Type DELETE to confirm" className={`${fieldClass} mt-4 w-full`} autoComplete="off" />
                            <div className="mt-4 flex justify-end gap-2">
                              <SecondaryButton type="button" popoverTarget={`delete-${u.id}`} popoverTargetAction="hide">Cancel</SecondaryButton>
                              <DangerButton type="submit">Delete account</DangerButton>
                            </div>
                          </form>
                        </div>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Section>
      <p className="sv-caption mt-3 text-sv-muted">
        A status change reaches the dictation service when the user&apos;s session refreshes, within an hour. The app refreshes sooner at its next check-in.
      </p>
    </div>
  );
}

// ---------- Feedback ----------

export type FeedbackItemView = {
  id: number;
  email: string | null;
  message: string;
  created_at: string;
  app_version: string | null;
  os_version: string | null;
  app_category: string | null;
  error_codes: string[];
  recent_latency_ms: number[];
  last_dictation: string | null;
};

export function FeedbackView({ view, items, base = '', setStatus }: { view: 'open' | 'resolved'; items: FeedbackItemView[]; base?: string; setStatus: FormAction }) {
  return (
    <div className="mx-auto max-w-3xl">
      <PageHeader title="Feedback" description="Reports sent from the app's Send feedback button">
        <SegmentedLinks
          items={[
            { label: 'Open', href: `${base}/admin/feedback`, active: view === 'open' },
            { label: 'Resolved', href: `${base}/admin/feedback?status=resolved`, active: view === 'resolved' },
          ]}
        />
      </PageHeader>
      <Section className="overflow-hidden">
        {items.length === 0 ? (
          <EmptyState title={view === 'open' ? 'Inbox clear' : 'Nothing resolved yet'}>
            {view === 'open'
              ? 'New reports from pilot users land here with their app version and recent errors'
              : 'Reports you mark resolved move here'}
          </EmptyState>
        ) : (
          <ul className="divide-y divide-sv-hairline">
            {items.map((f) => {
              const meta = [f.app_version && `v${f.app_version}`, f.os_version && `macOS ${f.os_version}`, f.app_category].filter(Boolean).join(' · ');
              return (
                <li key={f.id} className="px-5 py-4">
                  <div className="flex items-start justify-between gap-4">
                    <div className="min-w-0">
                      <div className="sv-body-strong truncate text-sv-ink">{f.email ?? 'Deleted user'}</div>
                      <div className="sv-caption text-sv-muted">{formatDate(f.created_at)}{meta ? ` · ${meta}` : ''}</div>
                    </div>
                    <form action={setStatus}>
                      <input type="hidden" name="id" value={f.id} />
                      <input type="hidden" name="status" value={view === 'open' ? 'resolved' : 'open'} />
                      <SecondaryButton type="submit">{view === 'open' ? 'Mark resolved' : 'Reopen'}</SecondaryButton>
                    </form>
                  </div>
                  <p className="sv-reading mt-3 max-w-[70ch] whitespace-pre-wrap text-sv-ink">{f.message}</p>
                  {f.error_codes.length || f.recent_latency_ms.length ? (
                    <dl className="sv-control mt-3 flex flex-wrap gap-x-6 gap-y-1 text-sv-ink2">
                      {f.error_codes.length ? (
                        <div className="flex gap-1.5"><dt className="text-sv-muted">Errors</dt><dd>{f.error_codes.join(', ')}</dd></div>
                      ) : null}
                      {f.recent_latency_ms.length ? (
                        <div className="flex gap-1.5"><dt className="text-sv-muted">Recent waits</dt><dd className="tabular-nums">{f.recent_latency_ms.map((ms) => formatMs(ms)).join(', ')}</dd></div>
                      ) : null}
                    </dl>
                  ) : null}
                  {f.last_dictation ? (
                    <details className="mt-3">
                      <summary className="sv-control-strong cursor-pointer list-none text-sv-accent-ink">Show the dictation they shared</summary>
                      <p className="sv-reading mt-2 max-w-[70ch] whitespace-pre-wrap rounded-sv-compact bg-sv-inset p-3 text-sv-ink2">{f.last_dictation}</p>
                    </details>
                  ) : null}
                </li>
              );
            })}
          </ul>
        )}
      </Section>
    </div>
  );
}

// ---------- Releases ----------

export type ReleaseView = { id: number; version: string; min_supported: string; platform: string; download_url: string; published_at: string };

export function ReleasesView({ releases, publish }: { releases: ReleaseView[]; publish: FormAction }) {
  const current = releases.find((r) => r.platform === 'macos');
  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <PageHeader
        title="Releases"
        description="The newest release shows as an update in the app. Raise the minimum version only when older builds can no longer reach the server, because it blocks them."
      />
      <Section title="Publish a release">
        <form action={publish} className="grid gap-4 border-t border-sv-hairline px-5 py-5 sm:grid-cols-2">
          <Field label="Version"><input name="version" required placeholder="1.4.0" className={fieldClass} inputMode="decimal" /></Field>
          <Field label="Minimum version" hint={current ? `Leave empty to keep ${current.min_supported}` : 'Leave empty to use this version'}>
            <input name="min_supported" placeholder={current?.min_supported ?? '1.0.0'} className={fieldClass} inputMode="decimal" />
          </Field>
          <div className="sm:col-span-2"><Field label="Download link"><input name="download_url" required type="url" placeholder="https://" className={fieldClass} /></Field></div>
          <div className="sm:col-span-2">
            <Field label="SHA-256 checksum" hint="Run shasum -a 256 on the DMG and paste the 64 characters">
              <input name="sha256" required pattern="[0-9a-fA-F]{64}" spellCheck={false} className={`${fieldClass} font-mono`} />
            </Field>
          </div>
          <Field label="Platform">
            <select name="platform" defaultValue="macos" className={fieldClass}>
              <option value="macos">macOS</option>
              <option value="windows">Windows</option>
            </select>
          </Field>
          <div className="sm:col-span-2"><Field label="What changed" hint="Shown to users in the update notice"><textarea name="notes" rows={4} className={fieldClass} /></Field></div>
          <div className="sm:col-span-2"><PrimaryButton type="submit">Publish release</PrimaryButton></div>
        </form>
      </Section>
      <Section title="History" className="overflow-hidden">
        {releases.length === 0 ? (
          <EmptyState title="No releases yet">Publish the first build above. Until then the app shows no update notice</EmptyState>
        ) : (
          <table className="w-full text-left">
            <thead>
              <tr className="sv-caption-strong border-y border-sv-hairline text-sv-muted">
                <th scope="col" className="px-5 py-2.5 font-medium">Version</th>
                <th scope="col" className="px-3 py-2.5 font-medium">Minimum</th>
                <th scope="col" className="px-3 py-2.5 font-medium">Platform</th>
                <th scope="col" className="px-5 py-2.5 font-medium">Published</th>
              </tr>
            </thead>
            <tbody className="sv-body divide-y divide-sv-hairline text-sv-ink">
              {releases.map((r) => (
                <tr key={r.id}>
                  <td className="px-5 py-3">
                    <a href={r.download_url} className="underline decoration-sv-strong">{r.version}</a>
                    {r.id === current?.id ? <span className="ml-2"><Badge tone="success">Current</Badge></span> : null}
                  </td>
                  <td className="px-3 py-3 text-sv-ink2">{r.min_supported}</td>
                  <td className="px-3 py-3 text-sv-ink2">{r.platform === 'macos' ? 'macOS' : 'Windows'}</td>
                  <td className="px-5 py-3 text-sv-ink2">{formatDate(r.published_at)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </Section>
    </div>
  );
}

// ---------- Notices ----------

export type NoticeView = { id: number; audience: string | null; title: string; body: string; created_at: string; expires_at: string | null };

export function NoticesView({ notices, send }: { notices: NoticeView[]; send: FormAction }) {
  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <PageHeader title="Notices" description="Each user sees a notice once, as a notification and a banner, at the app's next check-in within 6 hours" />
      <Section title="Send a notice">
        <form action={send} className="grid gap-4 border-t border-sv-hairline px-5 py-5">
          <Field label="To" hint="Leave empty to send to everyone">
            <input name="email" type="email" placeholder="one.user@example.com" className={fieldClass} />
          </Field>
          <Field label="Title"><input name="title" required maxLength={120} className={fieldClass} /></Field>
          <Field label="Message"><textarea name="body" required maxLength={1000} rows={4} className={fieldClass} /></Field>
          <Field label="Expires after" hint="In days. Leave empty to keep it until everyone has seen it">
            <input name="expires_days" type="number" min={1} className={`${fieldClass} !w-32`} />
          </Field>
          <div><PrimaryButton type="submit">Send notice</PrimaryButton></div>
        </form>
      </Section>
      <Section title="Sent" className="overflow-hidden">
        {notices.length === 0 ? (
          <EmptyState title="No notices sent">Use notices for outages, new builds worth installing, or a thank-you to the group</EmptyState>
        ) : (
          <ul className="divide-y divide-sv-hairline border-t border-sv-hairline">
            {notices.map((n) => (
              <li key={n.id} className="px-5 py-4">
                <div className="sv-caption text-sv-muted">
                  {n.audience ?? 'Everyone'} · {formatDate(n.created_at)}{n.expires_at ? ` · expires ${formatDate(n.expires_at)}` : ''}
                </div>
                <div className="sv-body-strong mt-1 text-sv-ink">{n.title}</div>
                <p className="sv-body mt-0.5 max-w-[70ch] whitespace-pre-wrap text-sv-ink2">{n.body}</p>
              </li>
            ))}
          </ul>
        )}
      </Section>
    </div>
  );
}
