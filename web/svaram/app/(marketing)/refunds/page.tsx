import type { Metadata } from 'next';
import { getLegalDocument, LegalMarkdownRenderer } from '@/lib/server/legal';

export const metadata: Metadata = {
  title: 'Cancellation and Refund Policy | Svaram',
  description: 'Clear, pro-rata refund policy for unconsumed Svaram wallet minutes within 30 days.',
};

export default function RefundsPage() {
  const doc = getLegalDocument('refunds');

  return (
    <div className="py-16 md:py-24">
      <div className="mx-auto max-w-4xl px-6">
        <div className="rounded-2xl border border-[var(--border-subtle)] bg-[var(--bg-surface)] p-8 md:p-12 shadow-sm">
          <LegalMarkdownRenderer content={doc.content} />
        </div>
      </div>
    </div>
  );
}
