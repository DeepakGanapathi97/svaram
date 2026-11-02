import React from 'react';
import Link from 'next/link';

export default function MarketingLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return (
    <div className="min-h-screen flex flex-col bg-[var(--bg-canvas)] text-[var(--text-primary)]">
      {/* Navigation Header */}
      <header className="sticky top-0 z-50 border-b border-[var(--border-subtle)] bg-[var(--bg-canvas)]/80 backdrop-blur-md">
        <div className="mx-auto flex max-w-6xl items-center justify-between px-6 py-4">
          <Link href="/" className="flex items-center gap-2 group">
            <span className="h-4 w-1.5 rounded-full bg-[var(--accent-fill)] transition-transform group-hover:scale-y-125" />
            <span className="font-serif text-2xl font-bold tracking-tight text-[var(--text-primary)]">
              Svaram
            </span>
          </Link>

          <nav className="hidden md:flex items-center gap-6 text-sm font-medium text-[var(--text-secondary)]">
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
          </nav>

          <div className="flex items-center gap-3">
            <Link
              href="/admin"
              className="rounded-full bg-[var(--bg-surface-raised)] px-4 py-1.5 text-xs font-medium text-[var(--text-secondary)] hover:text-[var(--text-primary)] border border-[var(--border-subtle)] transition-colors"
            >
              Sign In
            </Link>
          </div>
        </div>
      </header>

      {/* Main Content Area */}
      <main className="flex-1">
        {children}
      </main>

      {/* Footer */}
      <footer className="border-t border-[var(--border-subtle)] bg-[var(--bg-surface)] py-12 text-sm">
        <div className="mx-auto max-w-6xl px-6">
          <div className="grid grid-cols-1 md:grid-cols-4 gap-8 mb-8">
            <div className="space-y-3 md:col-span-1">
              <div className="flex items-center gap-2">
                <span className="h-3.5 w-1 rounded-full bg-[var(--accent-fill)]" />
                <span className="font-serif text-xl font-bold tracking-tight text-[var(--text-primary)]">
                  Svaram
                </span>
              </div>
              <p className="text-xs text-[var(--text-muted)] leading-relaxed">
                Proprietary voice-to-text platform built for India. Near-instant dictation across all your apps.
              </p>
              <div className="inline-flex items-center gap-1.5 rounded-full border border-[var(--border-subtle)] bg-[var(--bg-surface-raised)] px-2.5 py-1 text-[11px] text-[var(--accent-text)]">
                <span>₹1 / min locked until 2028</span>
              </div>
            </div>

            <div>
              <h4 className="font-semibold text-xs uppercase tracking-wider text-[var(--text-muted)] mb-3">
                Product
              </h4>
              <ul className="space-y-2 text-xs text-[var(--text-secondary)]">
                <li>
                  <Link href="/pricing" className="hover:text-[var(--text-primary)] transition-colors">
                    Pricing & Calculator
                  </Link>
                </li>
                <li>
                  <Link href="/download" className="hover:text-[var(--text-primary)] transition-colors">
                    Download for Mac
                  </Link>
                </li>
                <li>
                  <Link href="/download" className="hover:text-[var(--text-primary)] transition-colors">
                    Download for Android
                  </Link>
                </li>
              </ul>
            </div>

            <div>
              <h4 className="font-semibold text-xs uppercase tracking-wider text-[var(--text-muted)] mb-3">
                Legal & Compliance
              </h4>
              <ul className="space-y-2 text-xs text-[var(--text-secondary)]">
                <li>
                  <Link href="/privacy" className="hover:text-[var(--text-primary)] transition-colors">
                    Privacy Policy
                  </Link>
                </li>
                <li>
                  <Link href="/terms" className="hover:text-[var(--text-primary)] transition-colors">
                    Terms of Service
                  </Link>
                </li>
                <li>
                  <Link href="/refunds" className="hover:text-[var(--text-primary)] transition-colors">
                    Cancellation & Refunds
                  </Link>
                </li>
                <li>
                  <Link href="/delivery" className="hover:text-[var(--text-primary)] transition-colors">
                    Shipping & Delivery
                  </Link>
                </li>
              </ul>
            </div>

            <div>
              <h4 className="font-semibold text-xs uppercase tracking-wider text-[var(--text-muted)] mb-3">
                Support
              </h4>
              <ul className="space-y-2 text-xs text-[var(--text-secondary)]">
                <li>
                  <Link href="/contact" className="hover:text-[var(--text-primary)] transition-colors">
                    Contact Us
                  </Link>
                </li>
                <li>
                  <a href="mailto:grievance@svaram.in" className="hover:text-[var(--text-primary)] transition-colors">
                    Grievance Officer
                  </a>
                </li>
                <li className="text-[var(--text-muted)] text-[11px]">
                  Bengaluru, Karnataka, India
                </li>
              </ul>
            </div>
          </div>

          <div className="pt-8 border-t border-[var(--border-subtle)] flex flex-col md:flex-row items-center justify-between gap-4 text-xs text-[var(--text-muted)]">
            <p>© {new Date().getFullYear()} Svaram Technologies. All rights reserved.</p>
            <div className="flex items-center gap-6">
              <Link href="/privacy" className="hover:underline">Privacy</Link>
              <Link href="/terms" className="hover:underline">Terms</Link>
              <Link href="/refunds" className="hover:underline">Refunds</Link>
              <Link href="/delivery" className="hover:underline">Delivery</Link>
              <Link href="/contact" className="hover:underline">Contact</Link>
            </div>
          </div>
        </div>
      </footer>
    </div>
  );
}
