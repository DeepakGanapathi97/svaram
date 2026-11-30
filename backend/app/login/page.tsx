import React from 'react';
import type { Metadata } from 'next';
import { getSafeRedirectPath } from '@/lib/server/redirect';
import { GoogleSignInButton } from '@/components/auth/GoogleSignInButton';
import { inter } from '@/components/pilot-admin/font';
import '@/components/pilot-admin/admin.css';

export const metadata: Metadata = { title: 'Sign in', robots: { index: false } };

const ERRORS: Record<string, string> = {
  auth_failed: 'Sign-in did not finish. Try again, and use the Google account you were invited with',
};

export default async function LoginPage(props: { searchParams: Promise<{ next?: string; error?: string }> }) {
  const { next, error } = await props.searchParams;
  const destination = getSafeRedirectPath(next, '/admin');
  const message = error ? ERRORS[error] ?? ERRORS.auth_failed : null;

  return (
    <main className={`sv-theme ${inter.className} flex min-h-screen items-center justify-center px-4 py-12`}>
      <div className="w-full max-w-[360px]">
        <div className="mb-8 flex items-center gap-2.5">
          {/* eslint-disable-next-line @next/next/no-img-element */}
          <img src="/brand/svaram-icon.svg" alt="" width={32} height={32} className="h-8 w-8" />
          <span className="sv-section-title text-sv-ink">Svaram</span>
        </div>
        <h1 className="sv-page-title text-sv-ink">Sign in</h1>
        <p className="sv-body mt-1.5 text-sv-ink2">
          Svaram is in a private pilot. Use the Google account you were invited with.
        </p>
        <div className="mt-6 rounded-sv-card border border-sv-hairline bg-sv-surface p-5">
          {message ? (
            <p className="sv-control mb-4 rounded-sv-compact bg-sv-error-wash px-3 py-2 text-sv-error-ink" role="alert">{message}</p>
          ) : null}
          <GoogleSignInButton next={destination} />
        </div>
      </div>
    </main>
  );
}
