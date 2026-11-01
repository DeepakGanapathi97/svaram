import { createClient } from '@supabase/supabase-js';

const supabaseUrl = process.env.SUPABASE_URL || 'https://bphgqkpyuebnqaoosszg.supabase.co';
const supabaseServiceKey = process.env.SUPABASE_SERVICE_ROLE_KEY || process.env.SUPABASE_ANON_KEY || 'eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6ImJwaGdxa3B5dWVibnFhb29zc3pnIiwicm9sZSI6ImFub24iLCJpYXQiOjE3OTI1ODQ4NzEsImV4cCI6MjEwODE2MDg3MX0.m1PD9FNq12XXOyFbHOrnyGWaAcWkszRoDHQG3Y3luDQ';

export const supabaseAdmin = createClient(supabaseUrl, supabaseServiceKey, {
  auth: {
    autoRefreshToken: false,
    persistSession: false,
  },
});
