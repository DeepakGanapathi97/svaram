import React from 'react';
import localFont from 'next/font/local';
import { AdminNav } from './AdminNav';
import './admin.css';

const inter = localFont({ src: '../../app/fonts/Inter-Variable.ttf', weight: '100 900', display: 'swap' });

export function AdminShell({
  email,
  basePath,
  children,
}: {
  email: string;
  basePath?: string;
  children: React.ReactNode;
}) {
  return (
    <div className={`sv-theme ${inter.className} min-h-screen md:flex`}>
      <aside className="flex shrink-0 flex-col gap-6 border-b border-sv-hairline bg-sv-surface p-4 md:sticky md:top-0 md:h-screen md:w-60 md:border-b-0 md:border-r">
        <div className="flex items-center gap-2.5 px-1">
          {/* eslint-disable-next-line @next/next/no-img-element */}
          <img src="/brand/svaram-icon.svg" alt="" width={28} height={28} className="h-7 w-7" />
          <div>
            <div className="sv-card-title text-sv-ink">Svaram</div>
            <div className="sv-caption text-sv-muted">Pilot admin</div>
          </div>
        </div>
        <AdminNav basePath={basePath} />
        <div className="mt-auto hidden border-t border-sv-hairline pt-4 md:block">
          <div className="sv-caption text-sv-muted">Signed in as</div>
          <div className="sv-control truncate text-sv-ink2" title={email}>{email}</div>
        </div>
      </aside>
      <main className="min-w-0 flex-1 px-5 py-8 md:px-10">{children}</main>
    </div>
  );
}
