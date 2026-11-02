import type { Metadata } from 'next';
import { Hero } from '@/components/marketing/Hero';
import { AppStrip } from '@/components/marketing/AppStrip';
import { SmartDemo } from '@/components/marketing/SmartDemo';
import { Languages } from '@/components/marketing/Languages';
import { Privacy } from '@/components/marketing/Privacy';
import { PricingTeaser } from '@/components/marketing/PricingTeaser';
import { DownloadCta } from '@/components/marketing/DownloadCta';
import { FaqTeaser } from '@/components/marketing/FaqTeaser';

export const metadata: Metadata = {
  title: 'Svaram · Speak. Svaram writes it.',
  description:
    'High-accuracy voice-to-text platform built for India. Works inside every app, understands Hinglish and Indian accents naturally, priced honestly at ₹1 a minute.',
};

export default function HomePage() {
  return (
    <div className="flex flex-col">
      <Hero />
      <AppStrip />
      <SmartDemo />
      <Languages />
      <Privacy />
      <PricingTeaser />
      <DownloadCta />
      <FaqTeaser />
    </div>
  );
}
