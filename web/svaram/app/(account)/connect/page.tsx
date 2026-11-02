import React from 'react';
import { Metadata } from 'next';
import Link from 'next/link';
import { cookies } from 'next/headers';
import { getServerEnv } from '../../../lib/server/env';

export const metadata: Metadata = {
  title: 'Connect Svaram',
  description: 'Connect your native Svaram application with your account.',
};

interface ConnectPageProps {
  searchParams: {
    code_challenge?: string;
    code_challenge_method?: string;
    platform?: string;
    ref?: string;
  };
}

export default function ConnectPage({ searchParams }: ConnectPageProps) {
  const codeChallenge = searchParams.code_challenge?.trim();
  const codeChallengeMethod = searchParams.code_challenge_method?.trim() || 'S256';
  const platform = (searchParams.platform?.trim().toLowerCase() || 'macos') as 'macos' | 'android' | 'windows';
  const referralCode = searchParams.ref?.trim();

  // If referral code is present, record it in a secure cookie
  if (referralCode && referralCode.length <= 32) {
    try {
      cookies().set('svaram_ref', referralCode, {
        path: '/',
        maxAge: 60 * 60 * 24 * 7, // 7 days
        sameSite: 'lax',
        httpOnly: true,
      });
    } catch {
      // Cookies may be read-only in some streaming scenarios
    }
  }

  const env = getServerEnv();
  const origin = env.NEXT_PUBLIC_SUPABASE_URL.includes('localhost')
    ? 'http://localhost:3000'
    : 'https://svaram.app';

  // Determine platform callback redirect URL
  let callbackUrl = 'svaram://auth/callback';
  if (platform === 'android') {
    callbackUrl = `${origin}/auth/android`;
  }

  // Construct authoritative Supabase Google OAuth PKCE authorization URL
  const authorizeUrl = new URL(`${env.NEXT_PUBLIC_SUPABASE_URL}/auth/v1/authorize`);
  authorizeUrl.searchParams.set('provider', 'google');
  if (codeChallenge) {
    authorizeUrl.searchParams.set('code_challenge', codeChallenge);
    authorizeUrl.searchParams.set('code_challenge_method', codeChallengeMethod);
  }
  authorizeUrl.searchParams.set('redirect_to', callbackUrl);

  const platformDisplayNames: Record<string, string> = {
    macos: 'macOS',
    android: 'Android',
    windows: 'Windows',
  };

  const platformName = platformDisplayNames[platform] || 'Desktop';

  return (
    <div className="min-h-screen bg-neutral-950 flex flex-col justify-center items-center px-4 py-12 text-neutral-100">
      <div className="w-full max-w-md bg-neutral-900 border border-neutral-800 rounded-3xl p-8 shadow-2xl text-center">
        {/* Logo / Brand Header */}
        <div className="w-12 h-12 bg-amber-500/10 border border-amber-500/20 text-amber-400 rounded-2xl flex items-center justify-center mx-auto mb-6 font-serif text-2xl font-bold">
          S
        </div>

        <h1 className="text-2xl font-serif text-white tracking-tight">
          Connect Svaram for {platformName}
        </h1>

        {codeChallenge ? (
          <>
            <p className="mt-2 text-sm text-neutral-400 leading-relaxed">
              Sign in with your Google account to authorize Svaram on this device.
            </p>

            {referralCode && (
              <div className="mt-4 px-3 py-1.5 rounded-full bg-amber-500/10 border border-amber-500/20 text-amber-400 text-xs font-medium inline-block">
                Referral applied: {referralCode} (+15 free minutes)
              </div>
            )}

            <div className="mt-8 space-y-3">
              <a
                id="connect-google-btn"
                href={authorizeUrl.toString()}
                className="w-full py-3.5 px-6 rounded-full bg-amber-500 hover:bg-amber-400 text-neutral-950 font-semibold text-sm transition-colors flex items-center justify-center gap-3 shadow-lg shadow-amber-500/10"
              >
                <svg className="w-4 h-4 fill-current" viewBox="0 0 24 24">
                  <path d="M12.24 10.285V13.4h6.887C18.2 16.14 15.64 18 12.24 18c-3.315 0-6-2.685-6-6s2.685-6 6-6c1.47 0 2.81.53 3.86 1.405l2.48-2.48C17.06 3.48 14.79 2.5 12.24 2.5 7.025 2.5 2.75 6.775 2.75 12s4.275 9.5 9.49 9.5c5.455 0 9.07-3.835 9.07-9.23 0-.62-.065-1.225-.18-1.985h-8.89z" />
                </svg>
                Continue with Google
              </a>

              <p className="text-xs text-neutral-500 pt-2">
                After signing in, your browser will securely redirect back to the Svaram {platformName} app.
              </p>
            </div>

            {/* Auto-redirect script for seamless handoff */}
            <script
              dangerouslySetInnerHTML={{
                __html: `
                  // Auto-forward to Google sign-in after a short moment if user hasn't clicked
                  setTimeout(function() {
                    var btn = document.getElementById('connect-google-btn');
                    if (btn && btn.href) {
                      window.location.href = btn.href;
                    }
                  }, 800);
                `,
              }}
            />
          </>
        ) : (
          <div className="mt-4">
            <p className="text-sm text-neutral-400 leading-relaxed">
              This page connects native Svaram applications to your account. To sign in, please open Svaram on your device and select &ldquo;Sign In&rdquo;.
            </p>
            <div className="mt-8">
              <Link
                href="/"
                className="inline-block py-3 px-6 rounded-full bg-neutral-800 hover:bg-neutral-700 text-neutral-200 text-sm font-medium transition-colors"
              >
                Go to Homepage
              </Link>
            </div>
          </div>
        )}
      </div>

      <div className="mt-8 text-xs text-neutral-600">
        Svaram · Proprietary Voice Typing for India
      </div>
    </div>
  );
}
