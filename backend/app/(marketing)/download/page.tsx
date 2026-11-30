import React from 'react';
import { Metadata } from 'next';
import Link from 'next/link';

export const metadata: Metadata = {
  title: 'Download Svaram · macOS & Android',
  description:
    'Download Svaram for macOS and Android. Native voice typing with instant cursor insertion and ₹1/minute prepaid wallet.',
};

interface DownloadPageProps {
  searchParams: Promise<{
    waitlist?: string;
  }>;
}

export default async function DownloadPage(props: DownloadPageProps) {
  const searchParams = await props.searchParams;
  const showWindowsWaitlistBanner = searchParams.waitlist === 'windows';

  return (
    <div className="py-16 sm:py-24 px-4 sm:px-6 max-w-6xl mx-auto">
      {/* Page Header */}
      <div className="text-center max-w-3xl mx-auto mb-16">
        <div className="inline-flex items-center gap-2 px-3 py-1 rounded-full bg-amber-500/10 border border-amber-500/20 text-amber-400 text-xs font-medium uppercase tracking-wider mb-6">
          Native Applications
        </div>
        <h1 className="text-4xl sm:text-6xl font-serif text-white tracking-tight leading-tight">
          Speak in any app.
          <br />
          <span className="text-neutral-400">On your favorite desktop or mobile device.</span>
        </h1>
        <p className="mt-6 text-base sm:text-lg text-neutral-300 leading-relaxed max-w-2xl mx-auto">
          Svaram runs directly on your machine. Hold your hotkey, dictate your thoughts in Indian English or Hinglish, and watch polished text paste instantly at your cursor.
        </p>

        {showWindowsWaitlistBanner && (
          <div className="mt-8 p-4 rounded-2xl bg-amber-950/20 border border-amber-800/40 text-amber-300 text-sm max-w-xl mx-auto text-left sm:text-center">
            You are viewing the Windows waitlist. Sign in below to register your early access for the 15 January 2027 release.
          </div>
        )}
      </div>

      {/* Platforms Grid */}
      <div className="grid grid-cols-1 md:grid-cols-3 gap-8 mb-20 items-stretch">
        {/* macOS Card */}
        <div className="p-8 rounded-3xl bg-neutral-900 border border-neutral-800 flex flex-col justify-between hover:border-neutral-700 transition-colors shadow-xl">
          <div>
            <div className="flex justify-between items-start mb-4">
              <span className="text-xs uppercase font-mono font-semibold px-2.5 py-1 rounded-full bg-neutral-800 text-neutral-300">
                macOS 14+
              </span>
              <span className="text-xs text-neutral-500 font-mono">v1.0.0</span>
            </div>

            <h2 className="text-2xl font-serif text-white tracking-tight">macOS</h2>
            <p className="text-xs text-neutral-400 mt-1">
              Universal binary (Apple Silicon M1–M4 & Intel Core)
            </p>

            <ul className="mt-6 space-y-2.5 text-xs text-neutral-300">
              <li className="flex items-center gap-2">
                <span className="text-amber-400 font-mono">✓</span> Floating dynamic status pill
              </li>
              <li className="flex items-center gap-2">
                <span className="text-amber-400 font-mono">✓</span> Global hotkey (⌥ Right Option or Fn)
              </li>
              <li className="flex items-center gap-2">
                <span className="text-amber-400 font-mono">✓</span> Instant cursor paste via Accessibility
              </li>
              <li className="flex items-center gap-2">
                <span className="text-amber-400 font-mono">✓</span> Local audio scrubbing & zero disk logs
              </li>
            </ul>
          </div>

          <div className="mt-8 pt-6 border-t border-neutral-800">
            <Link
              href="/download/macos"
              className="w-full py-3 px-4 rounded-full bg-amber-500 hover:bg-amber-400 text-neutral-950 font-semibold text-sm transition-colors text-center block shadow-lg shadow-amber-500/10"
            >
              Download for Mac (.dmg)
            </Link>

            <div className="mt-4 text-[11px] text-neutral-400 leading-relaxed text-center">
              Requires macOS Sonoma or Sequoia. Needs Microphone and Accessibility permissions.
            </div>
          </div>
        </div>

        {/* Android Card */}
        <div className="p-8 rounded-3xl bg-neutral-900 border border-neutral-800 flex flex-col justify-between hover:border-neutral-700 transition-colors shadow-xl">
          <div>
            <div className="flex justify-between items-start mb-4">
              <span className="text-xs uppercase font-mono font-semibold px-2.5 py-1 rounded-full bg-neutral-800 text-neutral-300">
                Android 10+
              </span>
              <span className="text-xs text-neutral-500 font-mono">v1.0.0</span>
            </div>

            <h2 className="text-2xl font-serif text-white tracking-tight">Android</h2>
            <p className="text-xs text-neutral-400 mt-1">
              Direct standalone APK (ARM64)
            </p>

            <ul className="mt-6 space-y-2.5 text-xs text-neutral-300">
              <li className="flex items-center gap-2">
                <span className="text-amber-400 font-mono">✓</span> System-wide Accessibility insertion
              </li>
              <li className="flex items-center gap-2">
                <span className="text-amber-400 font-mono">✓</span> Works in WhatsApp, Gmail, Slack & browser
              </li>
              <li className="flex items-center gap-2">
                <span className="text-amber-400 font-mono">✓</span> Floating record trigger
              </li>
              <li className="flex items-center gap-2">
                <span className="text-amber-400 font-mono">✓</span> Indian English & Hinglish accuracy
              </li>
            </ul>
          </div>

          <div className="mt-8 pt-6 border-t border-neutral-800">
            <Link
              href="/download/android"
              className="w-full py-3 px-4 rounded-full bg-amber-500 hover:bg-amber-400 text-neutral-950 font-semibold text-sm transition-colors text-center block shadow-lg shadow-amber-500/10"
            >
              Download Android APK
            </Link>

            <div className="mt-4 text-[11px] text-neutral-400 leading-relaxed text-center">
              Requires Android 10 or newer. Needs Accessibility and Microphone permission.
            </div>
          </div>
        </div>

        {/* Windows Card */}
        <div className="p-8 rounded-3xl bg-neutral-900/60 border border-neutral-800 flex flex-col justify-between shadow-xl">
          <div>
            <div className="flex justify-between items-start mb-4">
              <span className="text-xs uppercase font-mono font-semibold px-2.5 py-1 rounded-full bg-amber-950/40 text-amber-400 border border-amber-800/40">
                Coming 15 Jan
              </span>
              <span className="text-xs text-neutral-500 font-mono">Preview</span>
            </div>

            <h2 className="text-2xl font-serif text-white tracking-tight">Windows</h2>
            <p className="text-xs text-neutral-400 mt-1">
              WinUI 3 & Windows 11 native
            </p>

            <ul className="mt-6 space-y-2.5 text-xs text-neutral-400">
              <li className="flex items-center gap-2">
                <span className="text-amber-400 font-mono">✓</span> Global Windows hotkey
              </li>
              <li className="flex items-center gap-2">
                <span className="text-amber-400 font-mono">✓</span> Desktop floating pill
              </li>
              <li className="flex items-center gap-2">
                <span className="text-amber-400 font-mono">✓</span> Shared design tokens & dark theme
              </li>
              <li className="flex items-center gap-2">
                <span className="text-amber-400 font-mono">✓</span> Same ₹1/min prepaid wallet
              </li>
            </ul>
          </div>

          <div className="mt-8 pt-6 border-t border-neutral-800">
            <Link
              href="/login?platform=windows"
              className="w-full py-3 px-4 rounded-full bg-neutral-800 hover:bg-neutral-700 text-neutral-200 font-semibold text-sm transition-colors text-center block"
            >
              Join Windows Waitlist
            </Link>

            <div className="mt-4 text-[11px] text-neutral-500 text-center">
              Sign in with your account to get notified when Windows releases.
            </div>
          </div>
        </div>
      </div>

      {/* Android Accessibility Disclosure (Clear, Compliant Indian & Play Standards) */}
      <div className="p-8 rounded-3xl bg-neutral-900/40 border border-neutral-800 max-w-3xl mx-auto my-12 text-left">
        <h3 className="text-lg font-serif text-white tracking-tight flex items-center gap-2">
          <span>Accessibility Service Disclosure for Android</span>
        </h3>
        <p className="mt-3 text-xs sm:text-sm text-neutral-300 leading-relaxed">
          Svaram for Android utilizes the Android AccessibilityService API solely to identify active input text fields and paste your transcribed dictation directly at the cursor position.
        </p>
        <p className="mt-2 text-xs sm:text-sm text-neutral-400 leading-relaxed">
          Svaram never logs your keystrokes, does not read your screen content or passwords, and does not retain your typed text. All transcription processing is handled strictly in memory and discarded immediately upon insertion.
        </p>
      </div>

      {/* Installation Steps */}
      <div className="grid grid-cols-1 md:grid-cols-2 gap-8 max-w-4xl mx-auto mt-16">
        <div className="p-6 rounded-2xl bg-neutral-900 border border-neutral-800">
          <h4 className="text-base font-semibold text-neutral-200 mb-3">
            How to install on macOS
          </h4>
          <ol className="list-decimal list-inside space-y-2 text-xs sm:text-sm text-neutral-400 leading-relaxed">
            <li>Download the Svaram .dmg disk image above.</li>
            <li>Open the DMG and drag Svaram into your Applications folder.</li>
            <li>Launch Svaram from Applications or Spotlight.</li>
            <li>Grant Microphone and Accessibility permissions when requested.</li>
            <li>Sign in to receive your 60 free minutes.</li>
          </ol>
        </div>

        <div className="p-6 rounded-2xl bg-neutral-900 border border-neutral-800">
          <h4 className="text-base font-semibold text-neutral-200 mb-3">
            How to install on Android
          </h4>
          <ol className="list-decimal list-inside space-y-2 text-xs sm:text-sm text-neutral-400 leading-relaxed">
            <li>Download the direct APK file above.</li>
            <li>If prompted by your browser, tap &ldquo;Allow from this source&rdquo;.</li>
            <li>Open the downloaded APK and tap &ldquo;Install&rdquo;.</li>
            <li>Open Svaram, sign in, and tap &ldquo;Enable Accessibility&rdquo; in settings.</li>
            <li>Hold the floating microphone to dictate anywhere.</li>
          </ol>
        </div>
      </div>
    </div>
  );
}
