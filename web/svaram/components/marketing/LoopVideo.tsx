'use client';

// web/svaram/components/marketing/LoopVideo.tsx
// High-performance, accessible looping video component (WEB-06).
// Clean Code Rule 1: Max 250 lines.

import React, { useEffect, useRef, useState } from 'react';

export interface LoopVideoProps {
  name: 'hero' | 'smart-context' | 'languages' | 'pricing' | 'vertical-reel';
  isHero?: boolean;
  className?: string;
  ariaLabel?: string;
}

export function LoopVideo({
  name,
  isHero = false,
  className = '',
  ariaLabel = 'Product demonstration video',
}: LoopVideoProps) {
  const videoRef = useRef<HTMLVideoElement>(null);
  const containerRef = useRef<HTMLDivElement>(null);
  const [prefersReducedMotion, setPrefersReducedMotion] = useState(false);
  const [isIntersecting, setIsIntersecting] = useState(false);

  useEffect(() => {
    // Check user preference for reduced motion
    const mediaQuery = window.matchMedia('(prefers-reduced-motion: reduce)');
    setPrefersReducedMotion(mediaQuery.matches);

    const handleMotionChange = (e: MediaQueryListEvent) => {
      setPrefersReducedMotion(e.matches);
    };

    mediaQuery.addEventListener('change', handleMotionChange);
    return () => mediaQuery.removeEventListener('change', handleMotionChange);
  }, []);

  useEffect(() => {
    if (prefersReducedMotion) return;

    const el = containerRef.current;
    if (!el) return;

    // Use IntersectionObserver to play/pause based on visibility
    const observer = new IntersectionObserver(
      (entries) => {
        const entry = entries[0];
        setIsIntersecting(entry.isIntersecting);

        const video = videoRef.current;
        if (!video) return;

        if (entry.isIntersecting) {
          video.play().catch(() => {
            // Autoplay policy or power-saver may prevent play
          });
        } else {
          video.pause();
        }
      },
      {
        rootMargin: '100px 0px',
        threshold: 0.15,
      }
    );

    observer.observe(el);
    return () => observer.disconnect();
  }, [prefersReducedMotion]);

  const posterPath = `/media/${name}-poster.jpg`;
  const mp4Path = isHero ? '/media/hero-1080p.mp4' : `/media/${name}.mp4`;
  const webmPath = isHero ? '/media/hero-720p.webm' : `/media/${name}.webm`;

  return (
    <div
      ref={containerRef}
      className={`relative overflow-hidden rounded-2xl border border-[var(--border-subtle)] bg-[var(--bg-surface-raised)] shadow-2xl ${className}`}
    >
      {prefersReducedMotion ? (
        // Static high-res poster image for users preferring reduced motion
        <img
          src={posterPath}
          alt={ariaLabel}
          className="h-full w-full object-cover"
          loading={isHero ? 'eager' : 'lazy'}
        />
      ) : (
        <video
          ref={videoRef}
          aria-label={ariaLabel}
          poster={posterPath}
          preload={isHero ? 'metadata' : 'none'}
          muted
          playsInline
          loop
          className="h-full w-full object-cover"
        >
          <source src={webmPath} type="video/webm" />
          <source src={mp4Path} type="video/mp4" />
        </video>
      )}
    </div>
  );
}
