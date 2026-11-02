'use client';

import React, { useState } from 'react';
import { LoopVideo } from './LoopVideo';

interface Scenario {
  id: string;
  label: string;
  appName: string;
  category: string;
  output: string;
  formatDescription: string;
}

const SCENARIOS: Scenario[] = [
  {
    id: 'slack',
    label: 'Slack / Chat',
    appName: 'Slack',
    category: 'Chat',
    output: 'Hey team, quick update on the deployment. The payments webhook is verified on staging, so we can ship the wallet cutover this evening once Deepak signs off.',
    formatDescription: 'Casual tone, clear bullet-free conversational punctuation suitable for active chat channels.',
  },
  {
    id: 'ide',
    label: 'VS Code / IDE',
    appName: 'VS Code',
    category: 'IDE',
    output: '// Verify idempotent webhook processing for Razorpay payments.\n// Ensure wallet balance is locked FOR UPDATE before applying minutes credit.',
    formatDescription: 'Structured inline code comment formatting with syntax conventions.',
  },
  {
    id: 'email',
    label: 'Gmail / Client',
    appName: 'Gmail',
    category: 'Email',
    output: 'Dear Ananya,\n\nFollowing up on our review this morning, the billing ledger and automated reconciliation have passed all validation checks. We remain on schedule for our release.\n\nBest regards,\nDeepak',
    formatDescription: 'Polished formal salutation, structured paragraphs, and professional closing.',
  },
];

export function SmartDemo() {
  const [selectedId, setSelectedId] = useState('slack');
  const active = SCENARIOS.find((s) => s.id === selectedId) || SCENARIOS[0];

  return (
    <section className="py-20 md:py-28">
      <div className="mx-auto max-w-5xl px-6">
        <div className="text-center max-w-2xl mx-auto mb-12">
          <h2 className="font-serif text-3xl md:text-5xl font-bold tracking-tight text-[var(--text-primary)]">
            Smart Contextual Polishing
          </h2>
          <p className="mt-4 text-base text-[var(--text-secondary)] leading-relaxed">
            You speak naturally once. Svaram understands which application window is focused and automatically adapts the tone, formatting, and structure.
          </p>
        </div>

        {/* Tab Selectors */}
        <div className="flex justify-center gap-3 mb-6">
          {SCENARIOS.map((s) => (
            <button
              key={s.id}
              type="button"
              onClick={() => setSelectedId(s.id)}
              className={`rounded-full px-5 py-2 text-xs font-semibold transition-all ${
                selectedId === s.id
                  ? 'bg-[var(--accent-fill)] text-[var(--accent-on-fill)] shadow-sm'
                  : 'bg-[var(--bg-surface)] text-[var(--text-secondary)] border border-[var(--border-subtle)] hover:border-[var(--border-strong)]'
              }`}
            >
              {s.label}
            </button>
          ))}
        </div>

        {/* Interactive Comparison Card */}
        <div className="rounded-2xl border border-[var(--border-subtle)] bg-[var(--bg-surface)] p-6 md:p-8 shadow-sm">
          <div className="grid grid-cols-1 md:grid-cols-2 gap-8 items-center">
            {/* Left: What You Said */}
            <div className="space-y-4">
              <div className="flex items-center gap-2 text-xs font-semibold uppercase tracking-wider text-[var(--accent-text)]">
                <span className="h-2 w-2 rounded-full bg-[var(--accent-fill)]" />
                <span>What you spoke</span>
              </div>
              <blockquote className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-surface-raised)] p-5 text-sm md:text-base italic text-[var(--text-secondary)] leading-relaxed">
                "hey team quick update on the deployment the payments webhook is verified on staging so we can ship the wallet cutover this evening once deepak signs off"
              </blockquote>
              <p className="text-xs text-[var(--text-muted)]">
                Spoken freely in continuous speech without manual punctuation commands.
              </p>
            </div>

            {/* Right: What Landed in the Focused App */}
            <div className="space-y-4">
              <div className="flex items-center justify-between text-xs font-semibold uppercase tracking-wider text-[var(--status-live)]">
                <div className="flex items-center gap-2">
                  <span className="h-2 w-2 rounded-full bg-[var(--status-live)]" />
                  <span>Formatted for {active.appName}</span>
                </div>
                <span className="font-mono text-[11px] text-[var(--text-muted)]">{active.category}</span>
              </div>
              <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-5 text-sm md:text-base font-sans text-[var(--text-primary)] leading-relaxed whitespace-pre-wrap">
                {active.output}
              </div>
              <p className="text-xs text-[var(--text-muted)]">
                {active.formatDescription}
              </p>
            </div>
          </div>
        </div>

        {/* Feature Demo Loop (VID-03, WEB-06) */}
        <div className="mt-12 max-w-3xl mx-auto">
          <LoopVideo
            name="smart-context"
            ariaLabel="Smart contextual polishing demonstration"
            className="aspect-video w-full"
          />
        </div>
      </div>
    </section>
  );
}
