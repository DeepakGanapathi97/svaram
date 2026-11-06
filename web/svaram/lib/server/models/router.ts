// web/svaram/lib/server/models/router.ts
// In-memory 60-second cached router resolving model routes, prices, and kill switch

import { getDbClient } from '../db';
import { AppError } from '../errors';

export type RouteKind = 'single-pass' | 'two-pass' | 'transcription-only';

export interface ModelRoute {
  id: string;
  mode: string;
  kind: RouteKind;
  provider_models: {
    primary?: string;
    transcribe?: string;
    rewrite?: string;
  };
  generation_settings: {
    temperature?: number;
    minimal_thinking?: boolean;
    max_output_tokens?: number;
  };
  prompt_version: string;
  fallback_route_id?: string | null;
  is_enabled: boolean;
}

export interface ProviderPrice {
  model_id: string;
  price_text_input_per_million: number;
  price_audio_input_per_million: number;
  price_output_per_million: number;
  usd_to_inr_rate: number;
}

export interface KillSwitchFlag {
  enabled: boolean;
  message: string;
}

export interface ResolvedRoute {
  routeId: string;
  kind: RouteKind;
  providerModels: {
    primary?: string;
    transcribe?: string;
    rewrite?: string;
  };
  generationSettings: {
    temperature?: number;
    minimalThinking?: boolean;
    maxOutputTokens?: number;
  };
  promptVersion: string;
  fallbackRouteId?: string | null;
}

// Module-level cache state (60-second TTL)
let cachedRoutes: ModelRoute[] | null = null;
let cachedPrices: Map<string, ProviderPrice> | null = null;
let cachedKillSwitch: KillSwitchFlag | null = null;
let cacheExpiresAt = 0;

const DEFAULT_KILL_SWITCH: KillSwitchFlag = {
  enabled: false,
  message: 'Svaram service is temporarily paused for maintenance.',
};

const FALLBACK_ROUTES: ModelRoute[] = [
  {
    id: 'route_two_pass_v1',
    mode: 'default',
    kind: 'two-pass',
    provider_models: { transcribe: 'gemini-3.5-flash-lite', rewrite: 'gemini-3.5-flash-lite' },
    generation_settings: { temperature: 0.2, max_output_tokens: 2048, minimal_thinking: true },
    prompt_version: 'p_v1',
    is_enabled: true,
  },
  {
    id: 'route_single_pass_v1',
    mode: 'smart',
    kind: 'single-pass',
    provider_models: { primary: 'gemini-3.5-flash-lite' },
    generation_settings: { temperature: 0.2, max_output_tokens: 2048, minimal_thinking: true },
    prompt_version: 'p_v1',
    is_enabled: true,
  },
  {
    id: 'route_direct_v1',
    mode: 'direct',
    kind: 'transcription-only',
    provider_models: { transcribe: 'gemini-3.5-flash-lite' },
    generation_settings: { temperature: 0.0, max_output_tokens: 2048 },
    prompt_version: 'p_v1',
    is_enabled: true,
  },
];

const FALLBACK_PRICES: ProviderPrice[] = [
  {
    model_id: 'gemini-3.5-flash-lite',
    price_text_input_per_million: 0.3,
    price_audio_input_per_million: 0.3,
    price_output_per_million: 2.5,
    usd_to_inr_rate: 88.0,
  },
  {
    model_id: 'gemini-2.5-flash',
    price_text_input_per_million: 0.075,
    price_audio_input_per_million: 0.075,
    price_output_per_million: 0.3,
    usd_to_inr_rate: 88.0,
  },
  {
    model_id: 'gemini-2.5-flash-lite',
    price_text_input_per_million: 0.0375,
    price_audio_input_per_million: 0.0375,
    price_output_per_million: 0.15,
    usd_to_inr_rate: 88.0,
  },
];

/**
 * Resets the in-memory cache (used by tests or admin route mutation).
 */
export function invalidateRouteCache(): void {
  cachedRoutes = null;
  cachedPrices = null;
  cachedKillSwitch = null;
  cacheExpiresAt = 0;
}

/**
 * Loads routes, prices, and flags from database with 60-second in-memory caching.
 */
export async function getRoutingState(): Promise<{
  routes: ModelRoute[];
  prices: Map<string, ProviderPrice>;
  killSwitch: KillSwitchFlag;
}> {
  const now = Date.now();
  if (cachedRoutes && cachedPrices && cachedKillSwitch && now < cacheExpiresAt) {
    return {
      routes: cachedRoutes,
      prices: cachedPrices,
      killSwitch: cachedKillSwitch,
    };
  }

  try {
    const db = getDbClient();
    const [routesRes, pricesRes, flagsRes] = await Promise.all([
      db.from('model_routes').select('*').eq('is_enabled', true),
      db.from('provider_prices').select('*'),
      db.from('app_flags').select('key, value').eq('key', 'kill_switch').maybeSingle(),
    ]);

    const routes = (routesRes.data as ModelRoute[]) || FALLBACK_ROUTES;
    const pricesList = (pricesRes.data as ProviderPrice[]) || FALLBACK_PRICES;

    const pricesMap = new Map<string, ProviderPrice>();
    for (const p of pricesList) {
      pricesMap.set(p.model_id, p);
    }

    let killSwitch = DEFAULT_KILL_SWITCH;
    if (flagsRes.data?.value) {
      const val = flagsRes.data.value as { enabled?: boolean; message?: string };
      killSwitch = {
        enabled: Boolean(val.enabled),
        message: val.message || DEFAULT_KILL_SWITCH.message,
      };
    }

    cachedRoutes = routes;
    cachedPrices = pricesMap;
    cachedKillSwitch = killSwitch;
    cacheExpiresAt = now + 60_000; // 60 seconds TTL

    return {
      routes,
      prices: pricesMap,
      killSwitch,
    };
  } catch (err) {
    // If database read fails, use fallbacks without crashing
    const pricesMap = new Map<string, ProviderPrice>();
    for (const p of FALLBACK_PRICES) {
      pricesMap.set(p.model_id, p);
    }
    return {
      routes: FALLBACK_ROUTES,
      prices: pricesMap,
      killSwitch: DEFAULT_KILL_SWITCH,
    };
  }
}

/**
 * Resolves the active model route for a given output mode.
 * Applies the kill switch guard before returning.
 */
export async function resolveRoute(modeId?: string): Promise<ResolvedRoute> {
  const { routes, killSwitch } = await getRoutingState();

  // 1. Enforce kill switch: Reject dictations immediately with SERVICE_PAUSED
  if (killSwitch.enabled) {
    throw new AppError('SERVICE_PAUSED', killSwitch.message);
  }

  const requestedMode = (modeId || 'smart').toLowerCase();

  // 2. Find exact route match for requested mode
  let matched = routes.find((r) => r.mode.toLowerCase() === requestedMode && r.is_enabled);

  // 3. Fall back to 'default' route
  if (!matched) {
    matched = routes.find((r) => r.mode.toLowerCase() === 'default' && r.is_enabled);
  }

  // 4. Fall back to first available route if default is not found
  if (!matched && routes.length > 0) {
    matched = routes[0];
  }

  if (!matched) {
    throw new AppError('INTERNAL', 'No active model route configured.');
  }

  return {
    routeId: matched.id,
    kind: matched.kind,
    providerModels: matched.provider_models,
    generationSettings: {
      temperature: matched.generation_settings?.temperature ?? 0.2,
      minimalThinking: matched.generation_settings?.minimal_thinking ?? true,
      maxOutputTokens: matched.generation_settings?.max_output_tokens ?? 2048,
    },
    promptVersion: matched.prompt_version,
    fallbackRouteId: matched.fallback_route_id,
  };
}

/**
 * Computes event cost in micro-USD from token counts.
 * 1 USD = 1,000,000 micro-USD.
 */
export async function calculateTokenCostMicroUsd(
  modelId: string,
  tokens: {
    promptTokens: number;
    audioTokens?: number;
    outputTokens: number;
  }
): Promise<number> {
  const { prices } = await getRoutingState();
  const price = prices.get(modelId) || {
    model_id: modelId,
    price_text_input_per_million: 0.3,
    price_audio_input_per_million: 0.3,
    price_output_per_million: 2.5,
    usd_to_inr_rate: 88.0,
  };

  const textInputCostUsd =
    ((tokens.promptTokens - (tokens.audioTokens || 0)) / 1_000_000) *
    price.price_text_input_per_million;

  const audioInputCostUsd =
    ((tokens.audioTokens || 0) / 1_000_000) * price.price_audio_input_per_million;

  const outputCostUsd =
    (tokens.outputTokens / 1_000_000) * price.price_output_per_million;

  const totalCostUsd = Math.max(0, textInputCostUsd + audioInputCostUsd + outputCostUsd);
  return Math.round(totalCostUsd * 1_000_000); // Convert to micro-USD
}
