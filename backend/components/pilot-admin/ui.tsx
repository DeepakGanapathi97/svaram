import React from 'react';

export function PageHeader({ title, description, children }: { title: string; description?: string; children?: React.ReactNode }) {
  return (
    <header className="mb-8 flex flex-wrap items-end justify-between gap-4">
      <div className="max-w-[60ch]">
        <h1 className="sv-page-title text-sv-ink">{title}</h1>
        {description ? <p className="sv-body mt-1 text-sv-ink2">{description}</p> : null}
      </div>
      {children}
    </header>
  );
}

export function Section({ title, description, children, className = '' }: { title?: string; description?: string; children: React.ReactNode; className?: string }) {
  return (
    <section className={`rounded-sv-card border border-sv-hairline bg-sv-surface ${className}`}>
      {title ? (
        <div className="px-5 pb-3 pt-4">
          <h2 className="sv-section-title text-sv-ink">{title}</h2>
          {description ? <p className="sv-control mt-1 text-sv-muted">{description}</p> : null}
        </div>
      ) : null}
      {children}
    </section>
  );
}

const buttonBase =
  'sv-control-strong inline-flex items-center justify-center gap-1.5 rounded-sv-compact px-3 py-1.5 transition-[background-color,transform] duration-150 ease-sv active:scale-[0.98] disabled:opacity-50';

export function PrimaryButton(props: React.ButtonHTMLAttributes<HTMLButtonElement>) {
  return <button {...props} className={`${buttonBase} bg-sv-accent text-sv-on-accent hover:brightness-[1.04] ${props.className ?? ''}`} />;
}

export function SecondaryButton(props: React.ButtonHTMLAttributes<HTMLButtonElement>) {
  return <button {...props} className={`${buttonBase} border border-sv-strong bg-sv-surface text-sv-ink hover:bg-sv-raised ${props.className ?? ''}`} />;
}

export function DangerButton(props: React.ButtonHTMLAttributes<HTMLButtonElement>) {
  return <button {...props} className={`${buttonBase} border border-sv-strong bg-sv-surface text-sv-error-ink hover:bg-sv-error-wash ${props.className ?? ''}`} />;
}

export const fieldClass =
  'sv-body rounded-sv-compact border border-sv-strong bg-sv-inset px-3 py-2 text-sv-ink transition-colors duration-150 ease-sv focus:border-sv-accent-strong focus:outline-none';

export function Field({ label, hint, children }: { label: string; hint?: string; children: React.ReactNode }) {
  return (
    <label className="flex flex-col gap-1.5 [&>input]:w-full [&>select]:w-full [&>textarea]:w-full">
      <span className="sv-control-strong text-sv-ink">{label}</span>
      {children}
      {hint ? <span className="sv-caption text-sv-muted">{hint}</span> : null}
    </label>
  );
}

type Tone = 'neutral' | 'success' | 'attention' | 'error';
const TONES: Record<Tone, string> = {
  neutral: 'bg-sv-raised text-sv-ink2',
  success: 'bg-sv-success-wash text-sv-success-ink',
  attention: 'bg-sv-accent-wash text-sv-accent-ink',
  error: 'bg-sv-error-wash text-sv-error-ink',
};

export function Badge({ tone = 'neutral', children }: { tone?: Tone; children: React.ReactNode }) {
  return <span className={`sv-caption-strong inline-flex items-center rounded-full px-2 py-0.5 ${TONES[tone]}`}>{children}</span>;
}

export function EmptyState({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <div className="px-5 py-10 text-center">
      <p className="sv-body-strong text-sv-ink">{title}</p>
      <p className="sv-body mx-auto mt-1 max-w-[52ch] text-sv-ink2">{children}</p>
    </div>
  );
}

export function SegmentedLinks({ items }: { items: { label: string; href: string; active: boolean }[] }) {
  return (
    <div className="inline-flex rounded-sv-compact border border-sv-hairline bg-sv-surface p-0.5" role="tablist">
      {items.map((item) => (
        <a
          key={item.href}
          href={item.href}
          role="tab"
          aria-selected={item.active}
          className={`sv-control rounded-[6px] px-3 py-1 transition-colors duration-150 ease-sv ${
            item.active ? 'bg-sv-selected text-sv-on-selected' : 'text-sv-ink2 hover:text-sv-ink'
          }`}
        >
          {item.label}
        </a>
      ))}
    </div>
  );
}

export function formatDate(iso: string | null | undefined): string {
  if (!iso) return 'Never';
  return new Date(iso).toLocaleString('en-IN', { timeZone: 'Asia/Kolkata', day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit' });
}

export function formatMinutes(seconds: number): string {
  if (seconds <= 0) return '0 min';
  return seconds < 60 ? '<1 min' : `${Math.round(seconds / 60)} min`;
}

export function formatMs(ms: number | null): string {
  return ms === null ? 'n/a' : `${(ms / 1000).toFixed(1)} s`;
}

export function formatInr(amount: number): string {
  return `₹${amount.toLocaleString('en-IN', { maximumFractionDigits: amount < 100 ? 2 : 0 })}`;
}

export function formatRelative(iso: string | null | undefined, now = Date.now()): string {
  if (!iso) return 'Never';
  const minutes = Math.round((now - Date.parse(iso)) / 60_000);
  if (minutes < 2) return 'Just now';
  if (minutes < 60) return `${minutes} min ago`;
  const hours = Math.round(minutes / 60);
  if (hours < 24) return `${hours} h ago`;
  const days = Math.round(hours / 24);
  if (days < 7) return `${days} d ago`;
  return new Date(iso).toLocaleDateString('en-IN', { timeZone: 'Asia/Kolkata', day: 'numeric', month: 'short' });
}
