import 'server-only';
import { getDbClient } from './db';
import { getConsumerModesList, ConsumerOutputMode } from './prompts/modes';

export interface AppConfig {
  min_client_versions: {
    macOS: string;
    Android: string;
    Windows: string;
  };
  kill_switch: {
    enabled: boolean;
    message: string;
  };
  maintenance_banner: {
    active: boolean;
    message: string;
  };
  modes: ConsumerOutputMode[];
  pricing: {
    price_per_minute_inr: number;
    minimum_topup_inr: number;
    trial_minutes: number;
    referral_minutes: number;
    price_guarantee_until: string;
  };
  flags: {
    hosted_dictation_enabled: boolean;
  };
}

interface AppFlagRow {
  key: string;
  value: unknown;
}

export async function getAppConfig(): Promise<AppConfig> {
  let minClientVersions = {
    macOS: '1.0.0',
    Android: '1.0.0',
    Windows: '1.0.0',
  };

  let killSwitch = {
    enabled: false,
    message: 'Svaram service is temporarily paused for maintenance.',
  };

  let maintenanceBanner = {
    active: false,
    message: '',
  };

  try {
    const supabase = getDbClient();
    const { data } = await supabase.from('app_flags').select('key, value');

    if (data && Array.isArray(data)) {
      const flagsMap = new Map<string, unknown>();
      (data as AppFlagRow[]).forEach((row) => {
        flagsMap.set(row.key, row.value);
      });

      if (flagsMap.has('min_client_versions')) {
        minClientVersions = flagsMap.get('min_client_versions') as typeof minClientVersions;
      }
      if (flagsMap.has('kill_switch')) {
        killSwitch = flagsMap.get('kill_switch') as typeof killSwitch;
      }
      if (flagsMap.has('maintenance_banner')) {
        maintenanceBanner = flagsMap.get('maintenance_banner') as typeof maintenanceBanner;
      }
    }
  } catch {
    // Fallback to static defaults if database is not reachable
  }

  const modes = getConsumerModesList();

  return {
    min_client_versions: minClientVersions,
    kill_switch: killSwitch,
    maintenance_banner: maintenanceBanner,
    modes,
    pricing: {
      price_per_minute_inr: 1,
      minimum_topup_inr: 10,
      trial_minutes: 60,
      referral_minutes: 15,
      price_guarantee_until: '2028-01-01',
    },
    flags: {
      hosted_dictation_enabled: !killSwitch.enabled,
    },
  };
}
