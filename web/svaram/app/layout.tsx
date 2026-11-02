import type { Metadata, Viewport } from 'next';
import './globals.css';

export const metadata: Metadata = {
  metadataBase: new URL('https://svaram.app'),
  title: {
    default: 'Svaram · Voice-to-Text for India',
    template: '%s · Svaram',
  },
  description:
    'Proprietary voice-to-text with prepaid wallet for India. Instant cursor insertion in every app, Indian English and Hinglish tuning, and ₹1/minute pricing.',
  keywords: [
    'voice typing',
    'dictation',
    'speech to text',
    'voice to text',
    'India voice typing',
    'Hinglish dictation',
    'prepaid voice wallet',
    'macOS voice typing',
    'Android voice typing',
  ],
  authors: [{ name: 'Svaram' }],
  creator: 'Svaram',
  openGraph: {
    type: 'website',
    locale: 'en_IN',
    url: 'https://svaram.app',
    siteName: 'Svaram',
    title: 'Svaram · Voice-to-Text for India',
    description:
      'Proprietary voice-to-text with prepaid wallet for India. Instant cursor insertion in every app, Indian English and Hinglish tuning, and ₹1/minute pricing.',
    images: ['/og-image.png'],
  },
  twitter: {
    card: 'summary_large_image',
    title: 'Svaram · Voice-to-Text for India',
    description:
      'Proprietary voice-to-text with prepaid wallet for India. Instant cursor insertion in every app, Indian English and Hinglish tuning, and ₹1/minute pricing.',
    images: ['/og-image.png'],
  },
  robots: {
    index: true,
    follow: true,
  },
};

export const viewport: Viewport = {
  themeColor: '#0c0a09',
  width: 'device-width',
  initialScale: 1,
  maximumScale: 5,
};

export default function RootLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return (
    <html lang="en" className="dark scroll-smooth">
      <head>
        <link rel="preconnect" href="https://fonts.googleapis.com" />
        <link rel="preconnect" href="https://fonts.gstatic.com" crossOrigin="anonymous" />
        <link
          href="https://fonts.googleapis.com/css2?family=Instrument+Serif:ital@0;1&family=Inter:wght@400;500;600;700&family=JetBrains+Mono:wght@400;500;600&display=swap"
          rel="stylesheet"
        />
      </head>
      <body className="min-h-screen bg-[var(--surface-canvas,#0c0a09)] text-[var(--text-primary,#f5f5f4)] antialiased selection:bg-amber-500/20 selection:text-amber-200">
        {children}
      </body>
    </html>
  );
}
