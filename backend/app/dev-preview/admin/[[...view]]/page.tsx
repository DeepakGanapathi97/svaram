// Development-only render of the admin views with sample data, for visual review.
// Returns 404 in production builds.

import React from 'react';
import { notFound } from 'next/navigation';
import { AdminShell } from '@/components/pilot-admin/AdminShell';
import { FeedbackView, NoticesView, OverviewView, ReleasesView, UsersView } from '@/components/pilot-admin/views';
import { fixtures } from '@/components/pilot-admin/fixtures';

export const dynamic = 'force-dynamic';

async function noop() {
  'use server';
}

export default async function AdminPreview(props: { params: Promise<{ view?: string[] }>; searchParams: Promise<{ empty?: string; status?: string }> }) {
  if (process.env.NODE_ENV === 'production') notFound();
  const { view } = await props.params;
  const { empty, status } = await props.searchParams;
  const f = fixtures(empty === '1');
  const page = view?.[0] ?? 'overview';
  const base = '/dev-preview';
  let content: React.ReactNode;
  if (page === 'overview') content = <OverviewView data={f.overview} base={base} approve={noop} />;
  else if (page === 'users') content = <UsersView rows={f.users} setStatus={noop} remove={noop} />;
  else if (page === 'feedback') content = <FeedbackView view={status === 'resolved' ? 'resolved' : 'open'} items={f.feedback} base={base} setStatus={noop} />;
  else if (page === 'releases') content = <ReleasesView releases={f.releases} publish={noop} />;
  else if (page === 'notices') content = <NoticesView notices={f.notices} send={noop} />;
  else notFound();
  return <AdminShell email="founder@example.com" basePath={base}>{content}</AdminShell>;
}
