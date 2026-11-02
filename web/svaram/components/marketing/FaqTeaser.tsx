import React from 'react';
import Link from 'next/link';

const FAQS = [
  {
    q: 'How does the ₹1 per minute billing work?',
    a: 'You are charged only for the actual speech audio you dictate, measured to the exact second. For example, a 30-second dictation costs 50 paise. There are no subscriptions, no monthly commitments, and you get 60 free minutes upon approval.',
  },
  {
    q: 'Is my audio stored on your servers or used to train AI models?',
    a: 'Never. Svaram streams audio ephemerally to enterprise inference processors operating under binding agreements that contractually guarantee zero data retention and zero AI model training. Once transcription finishes, the audio is immediately discarded.',
  },
  {
    q: 'How does Svaram type directly into my apps without copy-pasting?',
    a: 'On macOS and Android, Svaram uses native operating system accessibility and input injection APIs. Once you release your hotkey, your polished words land directly at your cursor in the active field.',
  },
  {
    q: 'What happens if a dictation fails or gets disconnected?',
    a: 'You are never billed for failed requests. Svaram ledger RPCs deduct seconds only upon verified, successful transcription delivery. In addition, your client application caches the local audio for 24 hours so you can retry with one click.',
  },
  {
    q: 'Do purchased wallet minutes ever expire?',
    a: 'No. Paid minutes in your Svaram wallet never expire. They remain in your account until consumed, and unspent balances are eligible for refund within 30 days under our refund policy.',
  },
];

export function FaqTeaser() {
  return (
    <section className="border-t border-[var(--border-subtle)] bg-[var(--bg-surface)] py-20 md:py-28">
      <div className="mx-auto max-w-4xl px-6">
        <div className="text-center max-w-xl mx-auto mb-14">
          <h2 className="font-serif text-3xl md:text-5xl font-bold tracking-tight text-[var(--text-primary)]">
            Frequently Asked Questions
          </h2>
          <p className="mt-4 text-base text-[var(--text-secondary)]">
            Everything you need to know about Svaram, the wallet, and privacy.
          </p>
        </div>

        <div className="space-y-4">
          {FAQS.map((faq, idx) => (
            <details
              key={idx}
              className="group rounded-2xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-5 transition-all open:border-[var(--border-strong)]"
            >
              <summary className="flex cursor-pointer items-center justify-between font-medium text-sm md:text-base text-[var(--text-primary)] list-none">
                <span>{faq.q}</span>
                <span className="ml-4 flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-[var(--bg-surface-raised)] text-xs text-[var(--text-muted)] group-open:rotate-180 transition-transform">
                  ▼
                </span>
              </summary>
              <p className="mt-3 text-sm text-[var(--text-secondary)] leading-relaxed pt-2 border-t border-[var(--border-subtle)]">
                {faq.a}
              </p>
            </details>
          ))}
        </div>

        <div className="mt-10 text-center text-xs text-[var(--text-muted)]">
          Have more questions?{' '}
          <Link href="/contact" className="text-[var(--accent-text)] underline hover:text-[var(--accent-fill)]">
            Contact our team
          </Link>
        </div>
      </div>
    </section>
  );
}
