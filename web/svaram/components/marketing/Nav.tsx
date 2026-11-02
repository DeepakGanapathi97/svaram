'use client';

import React, { useState } from 'react';
import Link from 'next/link';

export function Nav() {
  const [isOpen, setIsOpen] = useState(false);

  return (
    <nav className="sticky top-0 z-50 border-b border-[var(--border-subtle)] bg-[var(--bg-canvas)]/85 backdrop-blur-md">
      <div className="mx-auto flex max-w-6xl items-center justify-between px-6 py-4">
        {/* Brand Lockup */}
        <Link href="/" className="flex items-center gap-2.5 group">
          <div className="flex h-7 w-7 items-center justify-center rounded-lg bg-[var(--bg-surface-raised)] border border-[var(--border-subtle)]">
            <span className="h-4 w-1.5 rounded-full bg-[var(--accent-fill)] transition-transform group-hover:scale-y-125" />
          </div>
          <span className="font-serif text-2xl font-bold tracking-tight text-[var(--text-primary)]">
            Svaram
          </span>
        </Link>

        {/* Desktop Links */}
        <div className="hidden md:flex items-center gap-8 text-sm font-medium text-[var(--text-secondary)]">
          <Link href="/pricing" className="hover:text-[var(--text-primary)] transition-colors">
            Pricing
          </Link>
          <Link href="/download" className="hover:text-[var(--text-primary)] transition-colors">
            Download
          </Link>
          <Link href="/privacy" className="hover:text-[var(--text-primary)] transition-colors">
            Privacy
          </Link>
          <Link href="/contact" className="hover:text-[var(--text-primary)] transition-colors">
            Contact
          </Link>
        </div>

        {/* Action Buttons */}
        <div className="hidden md:flex items-center gap-4">
          <Link
            href="/login"
            className="text-sm font-medium text-[var(--text-secondary)] hover:text-[var(--text-primary)] transition-colors"
          >
            Sign In
          </Link>
          <Link
            href="/download"
            className="rounded-full bg-[var(--accent-fill)] px-4 py-2 text-sm font-semibold text-[var(--accent-on-fill)] hover:opacity-95 transition-all shadow-sm"
          >
            Get Early Access
          </Link>
        </div>

        {/* Mobile Menu Button */}
        <button
          type="button"
          onClick={() => setIsOpen(!isOpen)}
          className="md:hidden flex h-9 w-9 items-center justify-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-surface-raised)] text-[var(--text-secondary)] hover:text-[var(--text-primary)] focus:outline-none focus:ring-2 focus:ring-[var(--focus-ring)]"
          aria-expanded={isOpen}
          aria-label="Toggle navigation menu"
        >
          <svg className="h-5 w-5" fill="none" viewBox="0 0 24 24" stroke="currentColor">
            {isOpen ? (
              <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M6 18L18 6M6 6l12 12" />
            ) : (
              <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M4 6h16M4 12h16M4 18h16" />
            )}
          </svg>
        </button>
      </div>

      {/* Mobile Drawer */}
      {isOpen && (
        <div className="md:hidden border-b border-[var(--border-subtle)] bg-[var(--bg-surface)] px-6 py-5 space-y-4">
          <div className="flex flex-col space-y-3 text-sm font-medium text-[var(--text-secondary)]">
            <Link
              href="/pricing"
              onClick={() => setIsOpen(false)}
              className="py-1 hover:text-[var(--text-primary)]"
            >
              Pricing
            </Link>
            <Link
              href="/download"
              onClick={() => setIsOpen(false)}
              className="py-1 hover:text-[var(--text-primary)]"
            >
              Download
            </Link>
            <Link
              href="/privacy"
              onClick={() => setIsOpen(false)}
              className="py-1 hover:text-[var(--text-primary)]"
            >
              Privacy
            </Link>
            <Link
              href="/contact"
              onClick={() => setIsOpen(false)}
              className="py-1 hover:text-[var(--text-primary)]"
            >
              Contact
            </Link>
          </div>
          <div className="pt-3 border-t border-[var(--border-subtle)] flex flex-col gap-2.5">
            <Link
              href="/login"
              onClick={() => setIsOpen(false)}
              className="text-center py-2 text-sm font-medium text-[var(--text-secondary)] hover:text-[var(--text-primary)]"
            >
              Sign In
            </Link>
            <Link
              href="/download"
              onClick={() => setIsOpen(false)}
              className="text-center rounded-full bg-[var(--accent-fill)] py-2.5 text-sm font-semibold text-[var(--accent-on-fill)]"
            >
              Get Early Access
            </Link>
          </div>
        </div>
      )}
    </nav>
  );
}
