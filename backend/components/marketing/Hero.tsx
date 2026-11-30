'use client';

import React, { useState } from 'react';
import Link from 'next/link';
import { LoopVideo } from './LoopVideo';

export function Hero() {
  const [activeTab, setActiveTab] = useState<'listening' | 'writing' | 'completed'>('completed');

  return (
    <section className="relative overflow-hidden pt-20 pb-24 md:pt-28 md:pb-32">
      {/* Background Glow */}
      <div
        className="pointer-events-none absolute left-1/2 top-10 -translate-x-1/2 -z-10 h-[360px] w-[640px] rounded-full blur-[140px] opacity-20"
        style={{ background: 'radial-gradient(circle, var(--accent-fill) 0%, transparent 70%)' }}
      />

      <div className="mx-auto max-w-5xl px-6 text-center">
        {/* Price & Founding Badge */}
        <div className="inline-flex items-center gap-2 rounded-full border border-[var(--border-subtle)] bg-[var(--bg-surface)] px-4 py-1.5 text-xs text-[var(--text-secondary)] shadow-sm mb-8">
          <span className="flex h-2 w-2 rounded-full bg-[var(--status-live)] animate-pulse" />
          <span>Founding Access Open</span>
          <span className="text-[var(--border-strong)]">·</span>
          <span className="font-medium text-[var(--accent-text)]">₹1 / minute locked until 2028</span>
        </div>

        {/* Big Serif Headline */}
        <h1 className="font-serif text-5xl md:text-7xl font-bold tracking-tight text-[var(--text-primary)] max-w-4xl mx-auto leading-[1.08]">
          Speak. Svaram writes it, right where you type.
        </h1>

        {/* Crisp Subhead */}
        <p className="mt-6 text-lg md:text-xl text-[var(--text-secondary)] max-w-2xl mx-auto leading-relaxed">
          High-accuracy voice-to-text built for India. Works inside every app on your Mac and phone, understands Hinglish naturally, and never trains on your speech.
        </p>

        {/* CTAs */}
        <div className="mt-10 flex flex-col sm:flex-row items-center justify-center gap-4">
          <Link
            href="/download"
            className="w-full sm:w-auto rounded-full bg-[var(--accent-fill)] px-8 py-3.5 text-base font-semibold text-[var(--accent-on-fill)] hover:opacity-95 transition-all shadow-md hover:scale-[1.02]"
          >
            Download for Mac
          </Link>
          <Link
            href="/pricing"
            className="w-full sm:w-auto rounded-full border border-[var(--border-subtle)] bg-[var(--bg-surface)] px-8 py-3.5 text-base font-medium text-[var(--text-primary)] hover:bg-[var(--bg-surface-raised)] transition-all"
          >
            See Pricing & 60 Min Trial
          </Link>
        </div>

        <p className="mt-3 text-xs text-[var(--text-muted)]">
          Universal DMG for Apple Silicon & Intel · Android APK available · No subscription required
        </p>

        {/* Interactive Floating Pill Simulation */}
        <div className="mt-16 mx-auto max-w-lg">
          <div className="flex justify-center gap-2 mb-3">
            <button
              type="button"
              onClick={() => setActiveTab('listening')}
              className={`px-3 py-1 text-xs rounded-full transition-colors ${
                activeTab === 'listening'
                  ? 'bg-[var(--accent-fill)] text-[var(--accent-on-fill)] font-semibold'
                  : 'bg-[var(--bg-surface-raised)] text-[var(--text-muted)] hover:text-[var(--text-primary)]'
              }`}
            >
              1. Listening
            </button>
            <button
              type="button"
              onClick={() => setActiveTab('writing')}
              className={`px-3 py-1 text-xs rounded-full transition-colors ${
                activeTab === 'writing'
                  ? 'bg-[var(--accent-fill)] text-[var(--accent-on-fill)] font-semibold'
                  : 'bg-[var(--bg-surface-raised)] text-[var(--text-muted)] hover:text-[var(--text-primary)]'
              }`}
            >
              2. Processing
            </button>
            <button
              type="button"
              onClick={() => setActiveTab('completed')}
              className={`px-3 py-1 text-xs rounded-full transition-colors ${
                activeTab === 'completed'
                  ? 'bg-[var(--accent-fill)] text-[var(--accent-on-fill)] font-semibold'
                  : 'bg-[var(--bg-surface-raised)] text-[var(--text-muted)] hover:text-[var(--text-primary)]'
              }`}
            >
              3. Completed
            </button>
          </div>

          {/* Render Active Pill State */}
          <div className="inline-flex h-12 min-w-[280px] sm:min-w-[340px] items-center justify-between rounded-full bg-[var(--pill-bg)] px-5 border border-white/10 shadow-2xl backdrop-blur-xl">
            {activeTab === 'listening' && (
              <>
                <div className="flex items-center gap-3">
                  <span className="h-3 w-3 rounded-full bg-[var(--accent-fill)] animate-pulse" />
                  <span className="text-sm font-semibold text-white">Listening</span>
                </div>
                <div className="flex items-center gap-1.5">
                  <span className="h-3 w-1 rounded-full bg-[var(--accent-fill)] animate-bounce" />
                  <span className="h-4 w-1 rounded-full bg-[var(--accent-fill)] animate-bounce [animation-delay:0.1s]" />
                  <span className="h-2 w-1 rounded-full bg-[var(--accent-fill)] animate-bounce [animation-delay:0.2s]" />
                  <span className="text-xs text-neutral-400 ml-2 font-mono">0:07</span>
                </div>
              </>
            )}

            {activeTab === 'writing' && (
              <>
                <div className="flex items-center gap-3">
                  <div className="flex gap-1">
                    <span className="h-2 w-2 rounded-full bg-neutral-400 animate-pulse" />
                    <span className="h-2 w-2 rounded-full bg-neutral-400 animate-pulse [animation-delay:0.2s]" />
                    <span className="h-2 w-2 rounded-full bg-neutral-400 animate-pulse [animation-delay:0.4s]" />
                  </div>
                  <span className="text-sm font-semibold text-white">Writing…</span>
                </div>
                <span className="text-xs text-neutral-400">for Slack</span>
              </>
            )}

            {activeTab === 'completed' && (
              <>
                <div className="flex items-center gap-2.5">
                  <div className="flex h-5 w-5 items-center justify-center rounded-full bg-[var(--status-success)] text-black">
                    <svg className="h-3.5 w-3.5" viewBox="0 0 20 20" fill="currentColor">
                      <path fillRule="evenodd" d="M16.707 5.293a1 1 0 010 1.414l-8 8a1 1 0 01-1.414 0l-4-4a1 1 0 011.414-1.414L8 12.586l7.293-7.293a1 1 0 011.414 0z" clipRule="evenodd" />
                    </svg>
                  </div>
                  <span className="text-sm font-semibold text-white">Polished for Slack</span>
                </div>
                <span className="text-xs text-neutral-400 font-mono">41 min left</span>
              </>
            )}
          </div>
        </div>

        {/* Real Product Hero Loop (VID-02, WEB-06) */}
        <div className="mt-14 mx-auto max-w-4xl">
          <LoopVideo
            name="hero"
            isHero={true}
            ariaLabel="Svaram in action: dictating into apps with the floating pill"
            className="aspect-video w-full"
          />
        </div>
      </div>
    </section>
  );
}
