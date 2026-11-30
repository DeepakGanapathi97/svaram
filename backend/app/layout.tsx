import type { Metadata, Viewport } from 'next';
import './globals.css';

const description =
  'A Mac app that turns what you say into finished text or an AI prompt, in English, Hinglish or Tinglish. Private pilot.';

export const metadata: Metadata = {
  metadataBase: new URL('https://svaram-admin-console.vercel.app'),
  title: {
    default: 'Svaram',
    template: '%s · Svaram',
  },
  description,
  authors: [{ name: 'Svaram' }],
  creator: 'Svaram',
  openGraph: {
    type: 'website',
    locale: 'en_IN',
    siteName: 'Svaram',
    title: 'Svaram',
    description,
  },
  robots: { index: true, follow: true },
};

export const viewport: Viewport = {
  themeColor: [
    { media: '(prefers-color-scheme: light)', color: '#F7F6F3' },
    { media: '(prefers-color-scheme: dark)', color: '#141312' },
  ],
  width: 'device-width',
  initialScale: 1,
  maximumScale: 5,
};

// Pages bring their own theme (`.sv-theme`) and self-hosted Inter; nothing loads from Google Fonts.
export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en">
      <body className="min-h-screen antialiased">{children}</body>
    </html>
  );
}
