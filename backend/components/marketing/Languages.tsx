import React from 'react';
import { LoopVideo } from './LoopVideo';

const HIGHLIGHTS = [
  {
    title: 'Hinglish & Code-Switching',
    description: 'Speak in natural conversational Hinglish. Svaram understands colloquial expressions, mixed syntax, and transitions seamlessly between English and Hindi phrases.',
  },
  {
    title: 'Indian Accents & Pronunciation',
    description: 'Engineered specifically for Indian English phonetics. Handles regional inflections accurately without stumbling over syllable stress or rhythm.',
  },
  {
    title: 'Personal Dictionary Sync',
    description: 'Add your company jargon, internal project names, developer libraries, and Indian names. Svaram injects them directly into phonetic decoding for 100% precision.',
  },
  {
    title: 'Never Say "Comma" Again',
    description: 'Forget awkward legacy voice commands like "period" or "new paragraph". Natural pauses and pitch inflections guide automated, human-like punctuation.',
  },
];

export function Languages() {
  return (
    <section className="border-t border-[var(--border-subtle)] bg-[var(--bg-surface)] py-20 md:py-28">
      <div className="mx-auto max-w-5xl px-6">
        <div className="text-center max-w-2xl mx-auto mb-16">
          <div className="inline-flex items-center gap-1.5 rounded-full border border-[var(--border-subtle)] bg-[var(--bg-surface-raised)] px-3 py-1 text-xs text-[var(--accent-text)] mb-4">
            <span>Built for India</span>
          </div>
          <h2 className="font-serif text-3xl md:text-5xl font-bold tracking-tight text-[var(--text-primary)]">
            Speaks your language. All of them.
          </h2>
          <p className="mt-4 text-base text-[var(--text-secondary)] leading-relaxed">
            Most speech tools are tuned for western accents and collapse on Indian cadence. Svaram is designed from day one for how India talks and works.
          </p>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 gap-6">
          {HIGHLIGHTS.map((item) => (
            <div
              key={item.title}
              className="rounded-2xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-7 space-y-3 shadow-sm hover:border-[var(--border-strong)] transition-all"
            >
              <h3 className="text-lg font-semibold text-[var(--text-primary)]">{item.title}</h3>
              <p className="text-sm text-[var(--text-secondary)] leading-relaxed">{item.description}</p>
            </div>
          ))}
        </div>

        {/* Languages Demo Loop (VID-03, WEB-06) */}
        <div className="mt-12 max-w-3xl mx-auto">
          <LoopVideo
            name="languages"
            ariaLabel="Hinglish and Indian accent recognition demonstration"
            className="aspect-video w-full"
          />
        </div>
      </div>
    </section>
  );
}
