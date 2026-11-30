import 'server-only';
import { z } from 'zod';

const serverEnvSchema = z.object({
  // Supabase connection
  NEXT_PUBLIC_SUPABASE_URL: z.string().url('NEXT_PUBLIC_SUPABASE_URL must be a valid URL'),
  NEXT_PUBLIC_SUPABASE_ANON_KEY: z.string().min(1, 'NEXT_PUBLIC_SUPABASE_ANON_KEY is required'),
  // Secret service-role key (SEC-06 fail-fast guarantee)
  SUPABASE_SECRET_KEY: z.string().min(1, 'SUPABASE_SECRET_KEY is required'),
  // Optional / feature-dependent server variables
  GEMINI_API_KEY: z.string().min(1).optional(),
  ADMIN_EMAILS: z.string().optional(),
  APP_BASE_URL: z.string().url().optional(),
  RAZORPAY_KEY_ID: z.string().optional(),
  RAZORPAY_KEY_SECRET: z.string().optional(),
  RAZORPAY_WEBHOOK_SECRET: z.string().optional(),
});

function parseEnv() {
  const secretKey =
    process.env.SUPABASE_SECRET_KEY || process.env.SUPABASE_SERVICE_ROLE_KEY;

  const rawEnv = {
    NEXT_PUBLIC_SUPABASE_URL: process.env.NEXT_PUBLIC_SUPABASE_URL,
    NEXT_PUBLIC_SUPABASE_ANON_KEY:
      process.env.NEXT_PUBLIC_SUPABASE_PUBLISHABLE_KEY ||
      process.env.NEXT_PUBLIC_SUPABASE_ANON_KEY,
    SUPABASE_SECRET_KEY: secretKey,
    GEMINI_API_KEY: process.env.GEMINI_API_KEY,
    ADMIN_EMAILS: process.env.ADMIN_EMAILS,
    APP_BASE_URL: process.env.APP_BASE_URL,
    RAZORPAY_KEY_ID: process.env.RAZORPAY_KEY_ID,
    RAZORPAY_KEY_SECRET: process.env.RAZORPAY_KEY_SECRET,
    RAZORPAY_WEBHOOK_SECRET: process.env.RAZORPAY_WEBHOOK_SECRET,
  };

  const parsed = serverEnvSchema.safeParse(rawEnv);

  if (!parsed.success) {
    const missingKeys = parsed.error.issues.map((issue) => issue.path.join('.'));
    throw new Error(
      `[Svaram Environment Validation Error] Missing or invalid server configuration: ${missingKeys.join(', ')}. ` +
      `Ensure required environment variables (especially SUPABASE_SECRET_KEY and NEXT_PUBLIC_SUPABASE_URL) are set.`
    );
  }

  return parsed.data;
}

// Lazy accessor or cached validated object
let cachedEnv: z.infer<typeof serverEnvSchema> | null = null;

export function getServerEnv() {
  if (!cachedEnv) {
    cachedEnv = parseEnv();
  }
  return cachedEnv;
}
