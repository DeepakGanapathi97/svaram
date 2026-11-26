import React from 'react';
import Link from 'next/link';

export function Comparison() {
  const comparisonDate = '2 November 2026';
  const exchangeRate = '1 USD ≈ ₹85.50';

  const rows = [
    {
      feature: 'Pricing Model',
      svaram: '₹1 / minute prepaid wallet. Pay only for the seconds you speak.',
      competitor: 'Recurring monthly subscription ($12/mo or $120/yr billed in USD).',
    },
    {
      feature: 'Unused Minutes',
      svaram: 'Never expire. Your balance stays in your wallet indefinitely.',
      competitor: 'Forfeited at the end of each billing cycle.',
    },
    {
      feature: 'Payment Methods',
      svaram: 'UPI (GPay, PhonePe, Paytm, Cred), RuPay, cards, netbanking via Razorpay.',
      competitor: 'International credit card only. Subject to foreign transaction fees.',
    },
    {
      feature: 'Minimum Commitment',
      svaram: '₹10 top-up (10 minutes). No recurring auto-debit.',
      competitor: '~$10–$12/month (~₹855–₹1,026/month).',
    },
    {
      feature: 'Indian Accents & Hinglish',
      svaram: 'First-class tuning for Indian English nuances and natural Hinglish code-switching.',
      competitor: 'Primarily optimized for US/Western English diction.',
    },
    {
      feature: 'Price Stability',
      svaram: 'Price promise: guaranteed ₹1/min until at least 1 January 2028.',
      competitor: 'Subscription terms subject to change.',
    },
  ];

  return (
    <div className="w-full max-w-4xl mx-auto my-16">
      <div className="text-center mb-8">
        <h3 className="text-2xl sm:text-3xl font-serif text-neutral-100 tracking-tight">
          Svaram vs. Traditional Subscriptions
        </h3>
        <p className="mt-2 text-sm text-neutral-400 max-w-xl mx-auto">
          Voice typing tools from the US charge hefty recurring subscriptions in dollars. Svaram is built for India with honest pay-per-minute billing.
        </p>
      </div>

      <div className="overflow-x-auto rounded-2xl border border-neutral-800 bg-neutral-900/60 shadow-xl">
        <table className="w-full text-left border-collapse">
          <thead>
            <tr className="border-b border-neutral-800 bg-neutral-900">
              <th className="py-4 px-6 text-xs uppercase tracking-wider text-neutral-400 font-semibold w-1/4">
                Feature
              </th>
              <th className="py-4 px-6 text-sm font-semibold text-amber-400 w-3/8 bg-amber-950/20 border-x border-amber-900/30">
                Svaram
              </th>
              <th className="py-4 px-6 text-sm font-semibold text-neutral-300 w-3/8">
                Wispr Flow (Pro Plan)
              </th>
            </tr>
          </thead>
          <tbody className="divide-y divide-neutral-800 text-sm">
            {rows.map((row, i) => (
              <tr key={i} className="hover:bg-neutral-800/30 transition-colors">
                <td className="py-4 px-6 font-medium text-neutral-300">
                  {row.feature}
                </td>
                <td className="py-4 px-6 text-neutral-100 bg-amber-950/10 border-x border-amber-900/20 font-medium">
                  {row.svaram}
                </td>
                <td className="py-4 px-6 text-neutral-400">
                  {row.competitor}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <div className="mt-4 flex flex-col sm:flex-row justify-between items-center text-xs text-neutral-500 px-2 gap-2">
        <div>
          Wispr Flow pricing checked on <span className="text-neutral-400 font-mono">{comparisonDate}</span> ({exchangeRate}).
        </div>
        <div>
          Reference:{' '}
          <Link
            href="https://wisprflow.ai/pricing"
            target="_blank"
            rel="noopener noreferrer"
            className="text-amber-500/80 hover:text-amber-400 underline underline-offset-2"
          >
            wisprflow.ai/pricing
          </Link>
        </div>
      </div>
    </div>
  );
}
