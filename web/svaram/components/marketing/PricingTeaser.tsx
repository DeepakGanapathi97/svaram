import React from 'react';
import Link from 'next/link';
import { LoopVideo } from './LoopVideo';

export function PricingTeaser() {
  return (
    <section className="border-t border-[var(--border-subtle)] bg-[var(--bg-surface)] py-20 md:py-28">
      <div className="mx-auto max-w-5xl px-6">
        <div className="text-center max-w-2xl mx-auto mb-16">
          <div className="inline-flex items-center gap-1.5 rounded-full border border-[var(--border-subtle)] bg-[var(--bg-surface-raised)] px-3 py-1 text-xs text-[var(--accent-text)] mb-4">
            <span>Prepaid Wallet · No Subscriptions</span>
          </div>
          <h2 className="font-serif text-3xl md:text-5xl font-bold tracking-tight text-[var(--text-primary)]">
            Simple, honest pricing.
          </h2>
          <p className="mt-4 text-base text-[var(--text-secondary)] leading-relaxed">
            Never pay for monthly seats or unused subscriptions. You pay only for what you speak, measured to the second.
          </p>
        </div>

        {/* Pricing Card */}
        <div className="mx-auto max-w-xl rounded-3xl border border-[var(--border-strong)] bg-[var(--bg-canvas)] p-8 md:p-12 shadow-xl text-center relative overflow-hidden">
          <div className="inline-flex items-center gap-1.5 rounded-full bg-[var(--accent-fill)]/15 border border-[var(--accent-fill)]/30 px-3.5 py-1 text-xs font-semibold text-[var(--accent-text)] mb-6">
            <span>Founding Rate</span>
          </div>

          <div className="flex items-baseline justify-center gap-1 text-[var(--text-primary)]">
            <span className="font-serif text-6xl md:text-7xl font-bold">₹1</span>
            <span className="text-lg text-[var(--text-secondary)]">/ minute</span>
          </div>

          <p className="mt-2 text-xs text-[var(--text-muted)] font-mono">
            Inclusive of 18% Goods & Services Tax (GST)
          </p>

          {/* Council Price Promise */}
          <div className="my-8 rounded-2xl border border-[var(--border-subtle)] bg-[var(--bg-surface-raised)] p-5 text-left space-y-2">
            <div className="flex items-center gap-2 text-xs font-semibold text-[var(--accent-text)]">
              <span className="h-1.5 w-1.5 rounded-full bg-[var(--accent-fill)]" />
              <span>The Svaram Price Promise</span>
            </div>
            <p className="text-xs text-[var(--text-secondary)] leading-relaxed">
              "₹1 a minute will not rise before 1 January 2028, and every price cut reaches existing balances."
            </p>
          </div>

          <ul className="text-sm text-[var(--text-secondary)] space-y-3 mb-8 text-left max-w-sm mx-auto">
            <li className="flex items-center gap-2.5">
              <span className="text-[var(--status-success)]">✓</span>
              <span><strong>60 free minutes</strong> included on sign-up</span>
            </li>
            <li className="flex items-center gap-2.5">
              <span className="text-[var(--status-success)]">✓</span>
              <span>Prepaid top-ups start at just ₹10</span>
            </li>
            <li className="flex items-center gap-2.5">
              <span className="text-[var(--status-success)]">✓</span>
              <span>Paid minutes never expire</span>
            </li>
            <li className="flex items-center gap-2.5">
              <span className="text-[var(--status-success)]">✓</span>
              <span>Failed dictations are never charged</span>
            </li>
          </ul>

          <div className="flex flex-col sm:flex-row items-center justify-center gap-4">
            <Link
              href="/pricing"
              className="w-full sm:w-auto rounded-full bg-[var(--accent-fill)] px-8 py-3.5 text-sm font-semibold text-[var(--accent-on-fill)] hover:opacity-95 transition-all shadow-md"
            >
              Explore Pricing & Calculator →
            </Link>
          </div>
        </div>

        {/* Pricing & Wallet Demo Loop (VID-03, WEB-06) */}
        <div className="mt-12 max-w-2xl mx-auto">
          <LoopVideo
            name="pricing"
            ariaLabel="Transparent prepaid wallet demo"
            className="aspect-video w-full"
          />
        </div>
      </div>
    </section>
  );
}
