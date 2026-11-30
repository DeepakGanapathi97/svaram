'use client';

import React, { useEffect, useState } from 'react';
import Link from 'next/link';

interface PlatformButtonProps {
  className?: string;
  showPlatformHint?: boolean;
}

export function PlatformButton({ className, showPlatformHint = true }: PlatformButtonProps) {
  const [detectedPlatform, setDetectedPlatform] = useState<'macos' | 'android' | 'windows' | 'unknown'>('unknown');

  useEffect(() => {
    if (typeof window === 'undefined' || !window.navigator) return;

    const ua = window.navigator.userAgent.toLowerCase();
    if (ua.includes('mac') && !ua.includes('iphone') && !ua.includes('ipad')) {
      setDetectedPlatform('macos');
    } else if (ua.includes('android')) {
      setDetectedPlatform('android');
    } else if (ua.includes('win')) {
      setDetectedPlatform('windows');
    }
  }, []);

  let href = '/download';
  let label = 'Download Svaram';
  let hint = 'macOS, Android & Windows';

  if (detectedPlatform === 'macos') {
    href = '/download/macos';
    label = 'Download for Mac';
    hint = 'macOS 14+ (Apple Silicon & Intel)';
  } else if (detectedPlatform === 'android') {
    href = '/download/android';
    label = 'Get Android App';
    hint = 'Android 10+ (Direct APK)';
  } else if (detectedPlatform === 'windows') {
    href = '/download?waitlist=windows';
    label = 'Join Windows List';
    hint = 'Coming 15 January 2027';
  }

  const baseClasses =
    'px-8 py-3.5 rounded-full bg-amber-500 hover:bg-amber-400 text-neutral-950 font-semibold text-sm transition-colors shadow-lg shadow-amber-500/10 inline-flex flex-col items-center justify-center text-center';

  return (
    <div className="inline-flex flex-col items-center">
      <Link href={href} className={className || baseClasses}>
        <span>{label}</span>
      </Link>
      {showPlatformHint && (
        <span className="text-[11px] text-neutral-400 mt-1.5 font-mono">
          {hint}
        </span>
      )}
    </div>
  );
}
