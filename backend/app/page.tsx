import React from 'react';
import type { Metadata } from 'next';
import Link from 'next/link';
import { inter } from '@/components/pilot-admin/font';
import '@/components/pilot-admin/admin.css';

export const metadata: Metadata = {
  title: { absolute: 'Svaram · Speak in your own mix of languages' },
  description: 'A Mac app that turns what you say into finished text or an AI prompt, in English, Hinglish or Tinglish. Private pilot.',
};

const LANGUAGES = ['English', 'Hinglish', 'Tinglish'];

export default function HomePage() {
  return (
    <main className={`sv-theme ${inter.className} flex min-h-screen flex-col`}>
      <header className="mx-auto flex w-full max-w-5xl items-center justify-between px-6 py-5">
        <div className="flex items-center gap-2.5">
          {/* eslint-disable-next-line @next/next/no-img-element */}
          <img src="/brand/svaram-icon.svg" alt="" width={28} height={28} className="h-7 w-7" />
          <span className="sv-card-title text-sv-ink">Svaram</span>
        </div>
        <Link href="/login" className="sv-control-strong rounded-sv-compact px-3 py-1.5 text-sv-ink2 transition-colors duration-150 hover:bg-sv-raised hover:text-sv-ink">
          Sign in
        </Link>
      </header>

      <section className="mx-auto flex w-full max-w-5xl flex-1 items-center px-6 pb-24">
        <div className="max-w-[34rem]">
          <ul className="flex flex-wrap gap-1.5" aria-label="Languages">
            {LANGUAGES.map((l) => (
              <li key={l} className="sv-caption-strong rounded-full border border-sv-hairline bg-sv-surface px-2.5 py-1 text-sv-ink2">{l}</li>
            ))}
          </ul>
          <h1 className="mt-5 text-[34px] font-medium leading-[40px] tracking-[-0.02em] text-sv-ink sm:text-[40px] sm:leading-[46px]">
            Speak in your own mix of languages. Get the finished text, or the perfect AI prompt.
          </h1>
          <p className="sv-reading mt-4 max-w-[30rem] text-sv-ink2">
            Svaram is a Mac app. Press a key, talk, and polished text lands where your cursor is, shaped for the app you are in. Your history stays on your Mac.
          </p>
          <div className="mt-8 flex flex-wrap items-center gap-4">
            <Link href="/login" className="sv-control-strong inline-flex h-10 items-center rounded-sv-compact bg-sv-accent px-4 text-sv-on-accent transition-[filter,transform] duration-150 ease-sv hover:brightness-[1.04] active:scale-[0.98]">
              Sign in to the pilot
            </Link>
            <span className="sv-control text-sv-muted">Invite only for now</span>
          </div>
        </div>
      </section>
    </main>
  );
}
