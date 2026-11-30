'use client';

import React, { useState, useTransition } from 'react';
import { addProviderPriceAction } from '../../lib/server/admin/actions';

export interface ProviderPriceItem {
  id: string;
  model_id: string;
  price_text_input_per_million: number;
  price_audio_input_per_million: number;
  price_output_per_million: number;
  usd_to_inr_rate: number;
  effective_from: string;
  created_at: string;
}

interface PriceTableProps {
  prices: ProviderPriceItem[];
}

export function PriceTable({ prices }: PriceTableProps) {
  const [priceList, setPriceList] = useState(prices);
  const [isPending, startTransition] = useTransition();
  const [feedback, setFeedback] = useState<string | null>(null);

  // New Price Form state
  const [modelId, setModelId] = useState('gemini-3.5-flash-lite');
  const [textPrice, setTextPrice] = useState(0.3);
  const [audioPrice, setAudioPrice] = useState(0.3);
  const [outputPrice, setOutputPrice] = useState(2.5);
  const [usdToInr, setUsdToInr] = useState(88.0);

  const handleAddPrice = (e: React.FormEvent) => {
    e.preventDefault();
    startTransition(async () => {
      try {
        const nowIso = new Date().toISOString();
        const res = await addProviderPriceAction(
          modelId.trim(),
          textPrice,
          audioPrice,
          outputPrice,
          usdToInr,
          nowIso
        );

        setPriceList((prev) => [
          {
            id: (res.result as { id?: string })?.id || `price-${Date.now()}`,
            model_id: modelId.trim(),
            price_text_input_per_million: textPrice,
            price_audio_input_per_million: audioPrice,
            price_output_per_million: outputPrice,
            usd_to_inr_rate: usdToInr,
            effective_from: nowIso,
            created_at: nowIso,
          },
          ...prev,
        ]);

        setFeedback(`New price row for ${modelId} added. Router cache invalidated.`);
      } catch (err: unknown) {
        setFeedback(`Error: ${(err as Error).message}`);
      }
    });
  };

  return (
    <div className="bg-zinc-900 border border-zinc-800 rounded-xl overflow-hidden shadow-sm space-y-6 p-6">
      <div>
        <h2 className="text-base font-semibold text-zinc-100">
          Provider Token Pricing (Append-Only)
        </h2>
        <p className="text-xs text-zinc-400 mt-0.5">
          Provider prices are immutable with effective dates. Rates take effect across billing within 60 seconds.
        </p>
      </div>

      {feedback && (
        <div className="px-3 py-2 bg-zinc-800 text-zinc-200 text-xs font-mono rounded">
          {feedback}
        </div>
      )}

      {/* Add New Price Row Form */}
      <form
        onSubmit={handleAddPrice}
        className="bg-zinc-950/70 border border-zinc-800/80 rounded-lg p-4 grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-6 gap-3 items-end"
      >
        <div>
          <label className="block text-xs font-medium text-zinc-400 mb-1">Model ID</label>
          <input
            type="text"
            required
            value={modelId}
            onChange={(e) => setModelId(e.target.value)}
            className="w-full bg-zinc-900 border border-zinc-800 text-zinc-200 px-2.5 py-1.5 rounded text-xs font-mono"
            placeholder="e.g. gemini-3.5-flash-lite"
          />
        </div>

        <div>
          <label className="block text-xs font-medium text-zinc-400 mb-1">Text In ($/1M)</label>
          <input
            type="number"
            step="0.0001"
            min="0"
            required
            value={textPrice}
            onChange={(e) => setTextPrice(parseFloat(e.target.value))}
            className="w-full bg-zinc-900 border border-zinc-800 text-zinc-200 px-2.5 py-1.5 rounded text-xs font-mono"
          />
        </div>

        <div>
          <label className="block text-xs font-medium text-zinc-400 mb-1">Audio In ($/1M)</label>
          <input
            type="number"
            step="0.0001"
            min="0"
            required
            value={audioPrice}
            onChange={(e) => setAudioPrice(parseFloat(e.target.value))}
            className="w-full bg-zinc-900 border border-zinc-800 text-zinc-200 px-2.5 py-1.5 rounded text-xs font-mono"
          />
        </div>

        <div>
          <label className="block text-xs font-medium text-zinc-400 mb-1">Output ($/1M)</label>
          <input
            type="number"
            step="0.0001"
            min="0"
            required
            value={outputPrice}
            onChange={(e) => setOutputPrice(parseFloat(e.target.value))}
            className="w-full bg-zinc-900 border border-zinc-800 text-zinc-200 px-2.5 py-1.5 rounded text-xs font-mono"
          />
        </div>

        <div>
          <label className="block text-xs font-medium text-zinc-400 mb-1">USD/INR Rate</label>
          <input
            type="number"
            step="0.1"
            min="1"
            required
            value={usdToInr}
            onChange={(e) => setUsdToInr(parseFloat(e.target.value))}
            className="w-full bg-zinc-900 border border-zinc-800 text-zinc-200 px-2.5 py-1.5 rounded text-xs font-mono"
          />
        </div>

        <div>
          <button
            type="submit"
            disabled={isPending}
            className="w-full py-1.5 bg-emerald-600 hover:bg-emerald-500 text-white rounded text-xs font-medium disabled:opacity-50"
          >
            {isPending ? 'Appending…' : 'Append Rate'}
          </button>
        </div>
      </form>

      {/* Prices History Table */}
      <div className="overflow-x-auto border border-zinc-800/80 rounded-lg">
        <table className="w-full text-left text-sm border-collapse">
          <thead>
            <tr className="bg-zinc-950/60 text-zinc-400 text-xs uppercase tracking-wider border-b border-zinc-800">
              <th className="px-4 py-2.5">Effective Date</th>
              <th className="px-4 py-2.5">Model ID</th>
              <th className="px-4 py-2.5 text-right">Text Input ($/1M)</th>
              <th className="px-4 py-2.5 text-right">Audio Input ($/1M)</th>
              <th className="px-4 py-2.5 text-right">Output ($/1M)</th>
              <th className="px-4 py-2.5 text-right">USD/INR Rate</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-zinc-800/60 text-zinc-200">
            {priceList.map((p) => (
              <tr key={p.id} className="hover:bg-zinc-800/30 transition-colors">
                <td className="px-4 py-2.5 text-xs text-zinc-400 font-mono whitespace-nowrap">
                  {new Date(p.effective_from).toLocaleString('en-IN', {
                    year: 'numeric',
                    month: 'short',
                    day: 'numeric',
                    hour: '2-digit',
                    minute: '2-digit',
                  })}
                </td>
                <td className="px-4 py-2.5 font-mono text-xs font-medium text-zinc-100">
                  {p.model_id}
                </td>
                <td className="px-4 py-2.5 text-right font-mono text-xs text-zinc-300">
                  ${Number(p.price_text_input_per_million).toFixed(4)}
                </td>
                <td className="px-4 py-2.5 text-right font-mono text-xs text-zinc-300">
                  ${Number(p.price_audio_input_per_million).toFixed(4)}
                </td>
                <td className="px-4 py-2.5 text-right font-mono text-xs text-zinc-300">
                  ${Number(p.price_output_per_million).toFixed(4)}
                </td>
                <td className="px-4 py-2.5 text-right font-mono text-xs text-zinc-300">
                  ₹{Number(p.usd_to_inr_rate).toFixed(2)}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
