import { createClient } from '../../../lib/supabase/server';
import { NextResponse } from 'next/server';
import { getSafeRedirectPath } from '../../../lib/server/redirect';

export async function GET(request: Request) {
  const requestUrl = new URL(request.url);
  const code = requestUrl.searchParams.get('code');
  const rawNext = requestUrl.searchParams.get('next');
  const safeNext = getSafeRedirectPath(rawNext, '/');

  if (code) {
    const supabase = await createClient();
    const { error } = await supabase.auth.exchangeCodeForSession(code);
    if (!error) {
      return NextResponse.redirect(new URL(safeNext, requestUrl.origin));
    }
  }

  // Return to login with error if exchange fails
  return NextResponse.redirect(new URL('/login?error=auth_failed', requestUrl.origin));
}
