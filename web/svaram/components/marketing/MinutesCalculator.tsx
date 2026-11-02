'use client';

import React, { useState } from 'react';

interface MinutesCalculatorProps {
  pricePerMinute?: number;
}

export function MinutesCalculator({ pricePerMinute = 1 }: MinutesCalculatorProps) {
  const [minutesPerDay, setMinutesPerDay] = useState(15);
  const [daysPerMonth, setDaysPerMonth] = useState(22);

  const monthlyMinutes = minutesPerDay * daysPerMonth;
  const monthlyCostInr = monthlyMinutes * pricePerMinute;
  const estimatedWords = monthlyMinutes * 140; // average speaking rate ~140 wpm
  const typingHoursNeeded = Math.round((estimatedWords / 40 / 60) * 10) / 10; // 40 wpm typing
  const speakingHours = Math.round((monthlyMinutes / 60) * 10) / 10;
  const hoursSaved = Math.max(0, Math.round((typingHoursNeeded - speakingHours) * 10) / 10);

  // Typical US subscription comparison ($12/mo * ~85 INR/USD ≈ ₹1,020)
  const typicalSubscriptionInr = 1020;
  const monthlySavingsInr = Math.max(0, typicalSubscriptionInr - monthlyCostInr);

  return (
    <div className="w-full max-w-4xl mx-auto bg-neutral-900 border border-neutral-800 rounded-2xl p-6 sm:p-10 shadow-xl">
      <div className="text-center max-w-xl mx-auto mb-8 sm:mb-10">
        <h3 className="text-2xl sm:text-3xl font-serif text-neutral-100 tracking-tight">
          Calculate your monthly cost
        </h3>
        <p className="mt-2 text-sm text-neutral-400">
          Only pay for the exact seconds you speak. Drag the sliders to see what Svaram costs for your actual usage.
        </p>
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-8 items-center">
        {/* Sliders */}
        <div className="space-y-6">
          <div>
            <div className="flex justify-between items-center mb-2">
              <label htmlFor="minutes-per-day" className="text-sm font-medium text-neutral-300">
                Dictation per day
              </label>
              <span className="text-base font-semibold text-amber-400 font-mono">
                {minutesPerDay} {minutesPerDay === 1 ? 'minute' : 'minutes'}
              </span>
            </div>
            <input
              id="minutes-per-day"
              type="range"
              min="2"
              max="60"
              step="1"
              value={minutesPerDay}
              onChange={(e) => setMinutesPerDay(Number(e.target.value))}
              className="w-full h-2 bg-neutral-750 bg-neutral-800 rounded-lg appearance-none cursor-pointer accent-amber-500"
            />
            <div className="flex justify-between text-xs text-neutral-500 mt-1">
              <span>2 min (quick messages)</span>
              <span>60 min (heavy writing)</span>
            </div>
          </div>

          <div>
            <div className="flex justify-between items-center mb-2">
              <label htmlFor="days-per-month" className="text-sm font-medium text-neutral-300">
                Working days per month
              </label>
              <span className="text-base font-semibold text-amber-400 font-mono">
                {daysPerMonth} days
              </span>
            </div>
            <input
              id="days-per-month"
              type="range"
              min="5"
              max="30"
              step="1"
              value={daysPerMonth}
              onChange={(e) => setDaysPerMonth(Number(e.target.value))}
              className="w-full h-2 bg-neutral-800 rounded-lg appearance-none cursor-pointer accent-amber-500"
            />
            <div className="flex justify-between text-xs text-neutral-500 mt-1">
              <span>5 days (casual)</span>
              <span>22 days (workweek)</span>
              <span>30 days (daily)</span>
            </div>
          </div>

          {/* Productivity Stats */}
          <div className="grid grid-cols-2 gap-3 pt-2 border-t border-neutral-800/80">
            <div className="p-3 bg-neutral-950/60 rounded-xl border border-neutral-850 border-neutral-800/50">
              <div className="text-xs text-neutral-400">Words Dictated</div>
              <div className="text-lg font-semibold text-neutral-200 font-mono mt-0.5">
                ~{estimatedWords.toLocaleString('en-IN')}
              </div>
            </div>
            <div className="p-3 bg-neutral-950/60 rounded-xl border border-neutral-800/50">
              <div className="text-xs text-neutral-400">Typing Time Saved</div>
              <div className="text-lg font-semibold text-emerald-400 font-mono mt-0.5">
                ~{hoursSaved} hours
              </div>
            </div>
          </div>
        </div>

        {/* Cost Result Island */}
        <div className="bg-neutral-950 border border-neutral-800 rounded-xl p-6 flex flex-col justify-between h-full">
          <div>
            <div className="text-xs uppercase tracking-wider text-neutral-400 font-medium">
              Svaram monthly cost
            </div>
            <div className="flex items-baseline gap-2 mt-2">
              <span className="text-4xl sm:text-5xl font-serif font-bold text-white tracking-tight">
                ₹{monthlyCostInr}
              </span>
              <span className="text-sm text-neutral-400">
                for {monthlyMinutes} minutes
              </span>
            </div>
            <p className="text-xs text-neutral-400 mt-1">
              GST included. Billed per second. No auto-renewal.
            </p>
          </div>

          <div className="mt-6 pt-6 border-t border-neutral-800 space-y-3">
            <div className="flex justify-between text-sm">
              <span className="text-neutral-400">Fixed subscription elsewhere:</span>
              <span className="text-neutral-400 line-through font-mono">~₹{typicalSubscriptionInr}/mo</span>
            </div>
            <div className="flex justify-between text-sm font-medium">
              <span className="text-emerald-400">You save with Svaram:</span>
              <span className="text-emerald-400 font-mono">
                {monthlySavingsInr > 0 ? `₹${monthlySavingsInr} / mo` : 'Pay as you go'}
              </span>
            </div>
            <div className="text-xs text-neutral-500 pt-1">
              Based on published USD pricing from standard voice tools at ₹85/USD.
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
