import 'server-only';
import { getRequestId } from '../../../../lib/server/request';
import { getDbClient } from '../../../../lib/server/db';
import { getConsumerModesList } from '../../../../lib/server/prompts/modes';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

interface AppFlagRow {
  key: string;
  value: unknown;
}

export async function GET(req: Request): Promise<Response> {
  const requestId = getRequestId(req);

  // Defaults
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
    const { data } = await supabase
      .from('app_flags')
      .select('key, value');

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
    // Graceful fallback to static defaults if database is unreachable
  }

  const modes = getConsumerModesList();

  const responseBody = {
    min_client_versions: minClientVersions,
    kill_switch: killSwitch,
    maintenance_banner: maintenanceBanner,
    modes,
    pricing: {
      price_per_minute_inr: 1,
      minimum_topup_inr: 10,
      price_guarantee_until: '2028-01-01',
    },
    flags: {
      hosted_dictation_enabled: !killSwitch.enabled,
    },
  };

  return new Response(JSON.stringify(responseBody), {
    status: 200,
    headers: {
      'Content-Type': 'application/json',
      'X-Request-Id': requestId,
      'Cache-Control': 'public, max-age=300, s-maxage=300, stale-while-revalidate=60',
    },
  });
}
