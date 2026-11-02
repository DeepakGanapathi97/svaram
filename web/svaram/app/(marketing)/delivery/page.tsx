import type { Metadata } from 'next';
import { getLegalDocument, LegalMarkdownRenderer } from '@/lib/server/legal';

export const metadata: Metadata = {
  title: 'Shipping and Delivery Policy | Svaram',
  description: 'Instant electronic delivery details for Svaram digital prepaid wallet credits and software downloads.',
};

export default function DeliveryPage() {
  const doc = getLegalDocument('delivery');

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
