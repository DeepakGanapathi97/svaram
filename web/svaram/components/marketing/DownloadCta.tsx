import React from 'react';
import Link from 'next/link';

export function DownloadCta() {
  return (
    <section id="download" className="border-t border-[var(--border-subtle)] py-20 md:py-28">
      <div className="mx-auto max-w-5xl px-6 text-center">
        <h2 className="font-serif text-3xl md:text-5xl font-bold tracking-tight text-[var(--text-primary)]">
          Get started with Svaram today
        </h2>
        <p className="mt-4 text-base text-[var(--text-secondary)] max-w-2xl mx-auto leading-relaxed">
          Available for macOS and Android. Sign in to receive your 60 free minutes grant.
        </p>

        <div className="mt-12 grid grid-cols-1 md:grid-cols-3 gap-6 max-w-4xl mx-auto text-left">
          {/* macOS Card */}
          <div className="rounded-2xl border border-[var(--border-subtle)] bg-[var(--bg-surface)] p-6 space-y-4 shadow-sm hover:border-[var(--accent-fill)] transition-all">
            <div className="flex items-center justify-between">
              <span className="text-sm font-semibold text-[var(--text-primary)]">macOS</span>
              <span className="text-[11px] font-mono rounded bg-[var(--bg-surface-raised)] px-2 py-0.5 text-[var(--text-muted)]">
                v1.0.0
              </span>
            </div>
            <p className="text-xs text-[var(--text-secondary)] leading-relaxed">
              Native status pill, accessibility typing into any editor, zero menu bar clutter.
            </p>
            <div className="pt-2">
              <Link
                href="/download"
                className="inline-flex w-full items-center justify-center rounded-xl bg-[var(--accent-fill)] py-2.5 text-xs font-semibold text-[var(--accent-on-fill)] hover:opacity-95 transition-all"
              >
                Download DMG (Universal)
              </Link>
              <p className="mt-2 text-[11px] text-[var(--text-muted)] text-center">
                macOS 13.0+ (Ventura, Sonoma, Sequoia)
              </p>
            </div>
          </div>

          {/* Android Card */}
          <div className="rounded-2xl border border-[var(--border-subtle)] bg-[var(--bg-surface)] p-6 space-y-4 shadow-sm hover:border-[var(--accent-fill)] transition-all">
            <div className="flex items-center justify-between">
              <span className="text-sm font-semibold text-[var(--text-primary)]">Android</span>
              <span className="text-[11px] font-mono rounded bg-[var(--bg-surface-raised)] px-2 py-0.5 text-[var(--text-muted)]">
                APK
              </span>
            </div>
            <p className="text-xs text-[var(--text-secondary)] leading-relaxed">
              Floating overlay pill, Quick Settings tile, system-wide accessibility typing.
            </p>
            <div className="pt-2">
              <Link
                href="/download"
                className="inline-flex w-full items-center justify-center rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-surface-raised)] py-2.5 text-xs font-semibold text-[var(--text-primary)] hover:border-[var(--accent-fill)] transition-all"
              >
                Download Android APK
              </Link>
              <p className="mt-2 text-[11px] text-[var(--text-muted)] text-center">
                Android 10+ (API level 29+)
              </p>
            </div>
          </div>

          {/* Windows Card */}
          <div className="rounded-2xl border border-[var(--border-subtle)] bg-[var(--bg-surface)] p-6 space-y-4 shadow-sm opacity-90">
            <div className="flex items-center justify-between">
              <span className="text-sm font-semibold text-[var(--text-primary)]">Windows</span>
              <span className="text-[11px] font-mono rounded bg-amber-500/10 px-2 py-0.5 text-[var(--accent-text)]">
                Coming Jan 15
              </span>
            </div>
            <p className="text-xs text-[var(--text-secondary)] leading-relaxed">
              WinUI 3 native client for Windows 11. Low-level keyboard hook and UI Automation.
            </p>
            <div className="pt-2">
              <Link
                href="/download"
                className="inline-flex w-full items-center justify-center rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-surface-raised)] py-2.5 text-xs font-semibold text-[var(--text-secondary)] hover:text-[var(--text-primary)] transition-all"
              >
                Join Windows List
              </Link>
              <p className="mt-2 text-[11px] text-[var(--text-muted)] text-center">
                Windows 10 / 11 64-bit
              </p>
            </div>
          </div>
        </div>
      </div>
    </section>
  );
}
