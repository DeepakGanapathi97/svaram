import React from 'react';
import Link from 'next/link';

export function Privacy() {
  return (
    <section className="border-t border-[var(--border-subtle)] py-20 md:py-28">
      <div className="mx-auto max-w-5xl px-6">
        <div className="rounded-3xl border border-[var(--border-subtle)] bg-[var(--bg-surface)] p-8 md:p-14 shadow-sm">
          <div className="grid grid-cols-1 lg:grid-cols-3 gap-10 items-center">
            <div className="lg:col-span-2 space-y-5">
              <div className="inline-flex items-center gap-2 rounded-full border border-[var(--border-subtle)] bg-[var(--bg-surface-raised)] px-3.5 py-1 text-xs text-[var(--accent-text)]">
                <span>Zero Audio Retention</span>
              </div>
              <h2 className="font-serif text-3xl md:text-4xl font-bold tracking-tight text-[var(--text-primary)]">
                Your microphone. Your words. Never our training data.
              </h2>
              <p className="text-base text-[var(--text-secondary)] leading-relaxed">
                We believe what you speak into your computer is private. Svaram never saves audio to persistent disks, never logs transcripts on our servers, and processes speech exclusively through enterprise inference endpoints with contractual zero-data-retention guarantees.
              </p>
              <div className="pt-2 flex flex-wrap gap-4 text-xs text-[var(--text-muted)] font-mono">
                <span>✓ Ephemeral streaming</span>
                <span>✓ TLS 1.3 encryption</span>
                <span>✓ DPDP Act 2023 compliant</span>
                <span>✓ 1-click data deletion</span>
              </div>
            </div>

            <div className="flex flex-col justify-center items-start lg:items-end">
              <Link
                href="/privacy"
                className="rounded-full border border-[var(--border-subtle)] bg-[var(--bg-surface-raised)] px-6 py-3 text-sm font-semibold text-[var(--text-primary)] hover:border-[var(--accent-fill)] hover:text-[var(--accent-text)] transition-all shadow-sm"
              >
                Read Full Privacy Policy →
              </Link>
            </div>
          </div>
        </div>
      </div>
    </section>
  );
}
