import React from 'react';
import { Metadata } from 'next';
import Link from 'next/link';
import { getAppConfig } from '@/lib/server/config';
import { getFaqItems } from '@/lib/server/faq';
import { MinutesCalculator } from '@/components/marketing/MinutesCalculator';
import { Comparison } from '@/components/marketing/Comparison';

export const metadata: Metadata = {
  title: 'Pricing · Svaram',
  description:
    '₹1 per minute GST included. Pay only for what you speak with our prepaid wallet for India. 60 free minutes on signup.',
};

export const revalidate = 300; // Revalidate every 5 minutes

export default async function PricingPage() {
  const config = await getAppConfig();
  const faqItems = getFaqItems();

  const pricePerMin = config.pricing.price_per_minute_inr;
  const trialMins = config.pricing.trial_minutes;
  const referralMins = config.pricing.referral_minutes;

  // Format date promise
  const promiseDateFormatted = new Date(config.pricing.price_guarantee_until).toLocaleDateString('en-GB', {
    day: 'numeric',
    month: 'long',
    year: 'numeric',
  });

  const packs = [
    { amount: 10, minutes: 10, popular: false, tag: 'Starter' },
    { amount: 50, minutes: 50, popular: false, tag: 'Standard' },
    { amount: 100, minutes: 100, popular: true, tag: 'Most Popular' },
    { amount: 200, minutes: 200, popular: false, tag: 'Power User' },
    { amount: 500, minutes: 500, popular: false, tag: 'Pro Team' },
  ];

  return (
    <div className="py-16 sm:py-24 px-4 sm:px-6 max-w-6xl mx-auto">
      {/* Hero Header */}
      <div className="text-center max-w-3xl mx-auto mb-16">
        <div className="inline-flex items-center gap-2 px-3 py-1 rounded-full bg-amber-500/10 border border-amber-500/20 text-amber-400 text-xs font-medium uppercase tracking-wider mb-6">
          Prepaid Voice Wallet
        </div>
        <h1 className="text-4xl sm:text-6xl font-serif text-white tracking-tight leading-tight">
          ₹{pricePerMin} a minute.
          <br />
          <span className="text-neutral-400">Pay only for what you speak.</span>
        </h1>
        <p className="mt-6 text-base sm:text-lg text-neutral-300 leading-relaxed max-w-2xl mx-auto">
          No monthly commitments. No recurring subscriptions. Your balance never expires, and every price cut automatically credits your account.
        </p>

        {/* Founding Price Promise Alert */}
        <div className="mt-8 p-4 sm:p-5 rounded-2xl bg-amber-950/20 border border-amber-800/40 text-left sm:text-center max-w-2xl mx-auto">
          <div className="text-xs font-semibold text-amber-400 uppercase tracking-wider">
            Our Price Promise
          </div>
          <p className="mt-1 text-sm text-neutral-200 font-medium">
            &ldquo;₹{pricePerMin} a minute will not rise before {promiseDateFormatted}, and every price cut reaches existing balances.&rdquo;
          </p>
        </div>
      </div>

      {/* Value Pillars */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-6 mb-20">
        <div className="p-6 rounded-2xl bg-neutral-900 border border-neutral-800">
          <div className="text-3xl font-serif font-bold text-amber-400">
            {trialMins} mins
          </div>
          <div className="text-sm font-semibold text-neutral-200 mt-2">
            Free trial on signup
          </div>
          <p className="text-xs text-neutral-400 mt-1">
            Sign up and test Svaram across all your desktop apps. No credit card required.
          </p>
        </div>

        <div className="p-6 rounded-2xl bg-neutral-900 border border-neutral-800">
          <div className="text-3xl font-serif font-bold text-amber-400">
            {referralMins} mins
          </div>
          <div className="text-sm font-semibold text-neutral-200 mt-2">
            Per referral
          </div>
          <p className="text-xs text-neutral-400 mt-1">
            Give {referralMins} minutes to colleagues; earn {referralMins} free minutes when they join.
          </p>
        </div>

        <div className="p-6 rounded-2xl bg-neutral-900 border border-neutral-800">
          <div className="text-3xl font-serif font-bold text-amber-400">
            Never
          </div>
          <div className="text-sm font-semibold text-neutral-200 mt-2">
            No expiry on paid balance
          </div>
          <p className="text-xs text-neutral-400 mt-1">
            Your paid minutes never expire or reset at the end of the month. Use them at your pace.
          </p>
        </div>

        <div className="p-6 rounded-2xl bg-neutral-900 border border-neutral-800">
          <div className="text-3xl font-serif font-bold text-amber-400">
            ₹{config.pricing.minimum_topup_inr}
          </div>
          <div className="text-sm font-semibold text-neutral-200 mt-2">
            Instant UPI top-up
          </div>
          <p className="text-xs text-neutral-400 mt-1">
            Add minutes starting at ₹10 using GPay, PhonePe, Paytm, or netbanking.
          </p>
        </div>
      </div>

      {/* Interactive Minutes Calculator Island */}
      <MinutesCalculator pricePerMinute={pricePerMin} />

      {/* Top-up Packs Table */}
      <div className="my-20">
        <div className="text-center max-w-xl mx-auto mb-10">
          <h2 className="text-2xl sm:text-3xl font-serif text-white tracking-tight">
            Simple Top-up Packs
          </h2>
          <p className="mt-2 text-sm text-neutral-400">
            All prices are GST-inclusive. You can also recharge any custom amount from ₹10 to ₹10,000.
          </p>
        </div>

        <div className="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-5 gap-4">
          {packs.map((pack) => (
            <div
              key={pack.amount}
              className={`p-6 rounded-2xl border text-center flex flex-col justify-between transition-all ${
                pack.popular
                  ? 'bg-amber-950/20 border-amber-600/50 shadow-lg ring-1 ring-amber-500/30'
                  : 'bg-neutral-900 border-neutral-800 hover:border-neutral-700'
              }`}
            >
              <div>
                <span
                  className={`text-[10px] uppercase font-semibold px-2 py-0.5 rounded-full ${
                    pack.popular
                      ? 'bg-amber-500 text-neutral-950'
                      : 'bg-neutral-800 text-neutral-400'
                  }`}
                >
                  {pack.tag}
                </span>
                <div className="text-3xl font-serif font-bold text-white mt-4">
                  ₹{pack.amount}
                </div>
                <div className="text-xs text-neutral-400 mt-1">GST Included</div>
              </div>

              <div className="mt-6 pt-4 border-t border-neutral-800">
                <div className="text-lg font-semibold text-amber-400 font-mono">
                  {pack.minutes} mins
                </div>
                <div className="text-[11px] text-neutral-400 mt-0.5">
                  of speech dictation
                </div>
              </div>
            </div>
          ))}
        </div>
      </div>

      {/* Competitor Comparison Island */}
      <Comparison />

      {/* Frequently Asked Questions */}
      <div className="my-20 max-w-3xl mx-auto">
        <div className="text-center mb-10">
          <h2 className="text-2xl sm:text-3xl font-serif text-white tracking-tight">
            Frequently Asked Questions
          </h2>
          <p className="mt-2 text-sm text-neutral-400">
            Everything you need to know about Svaram&apos;s prepaid minutes, refunds, and privacy.
          </p>
        </div>

        <div className="space-y-4">
          {faqItems.map((item, idx) => (
            <details
              key={idx}
              className="group p-5 rounded-xl border border-neutral-800 bg-neutral-900/40 hover:bg-neutral-900/70 transition-colors"
            >
              <summary className="font-medium text-neutral-200 cursor-pointer list-none flex justify-between items-center text-base">
                <span>{item.question}</span>
                <span className="text-neutral-400 group-open:rotate-180 transition-transform text-xs font-mono ml-4">
                  ▼
                </span>
              </summary>
              <p className="mt-3 text-sm text-neutral-300 leading-relaxed border-t border-neutral-800/60 pt-3">
                {item.answer}
              </p>
            </details>
          ))}
        </div>
      </div>

      {/* Bottom CTA */}
      <div className="p-8 sm:p-12 rounded-3xl bg-gradient-to-b from-neutral-900 to-neutral-950 border border-neutral-800 text-center max-w-3xl mx-auto mt-20">
        <h2 className="text-3xl sm:text-4xl font-serif text-white tracking-tight">
          Ready to speak your mind?
        </h2>
        <p className="mt-3 text-sm sm:text-base text-neutral-400 max-w-xl mx-auto">
          Start with {trialMins} free minutes today. Experience voice typing tuned for Indian English and Hinglish across every app.
        </p>
        <div className="mt-8 flex flex-col sm:flex-row gap-4 justify-center">
          <Link
            href="/login"
            className="px-8 py-3.5 rounded-full bg-amber-500 hover:bg-amber-400 text-neutral-950 font-semibold text-sm transition-colors shadow-lg shadow-amber-500/10"
          >
            Claim {trialMins} Free Minutes
          </Link>
          <Link
            href="/contact"
            className="px-8 py-3.5 rounded-full bg-neutral-800 hover:bg-neutral-700 text-neutral-200 font-semibold text-sm transition-colors"
          >
            Contact Sales
          </Link>
        </div>
      </div>
    </div>
  );
}
