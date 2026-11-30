import 'server-only';
import { createClient, SupabaseClient } from '@supabase/supabase-js';
import { getServerEnv } from './env';

let dbClientInstance: SupabaseClient | null = null;

export function getDbClient(): SupabaseClient {
  if (dbClientInstance) {
    return dbClientInstance;
  }

  const env = getServerEnv();
  dbClientInstance = createClient(
    env.NEXT_PUBLIC_SUPABASE_URL,
    env.SUPABASE_SECRET_KEY,
    {
      auth: {
        persistSession: false,
        autoRefreshToken: false,
        detectSessionInUrl: false,
      },
    }
  );

  return dbClientInstance;
}
