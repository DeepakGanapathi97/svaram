export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

export async function GET(req: Request): Promise<Response> {
  const url = new URL(req.url);
  const code = url.searchParams.get('code');
  const error = url.searchParams.get('error') || url.searchParams.get('error_description');

  if (error) {
    return new Response(
      `<!DOCTYPE html>
<html>
<head>
  <meta charset="utf-8">
  <title>Sign-in Failed</title>
</head>
<body style="font-family: -apple-system, sans-serif; background: #0c0a09; color: #f5f5f4; padding: 40px; text-align: center;">
  <h2 style="color: #ef4444;">Sign-in could not be completed</h2>
  <p style="color: #a8a29e;">${escapeHtml(error)}</p>
  <p style="margin-top: 24px;"><a href="/" style="color: #f59e0b; text-decoration: none;">Return to Svaram</a></p>
</body>
</html>`,
      { status: 400, headers: { 'Content-Type': 'text/html; charset=utf-8' } }
    );
  }

  if (!code) {
    return new Response(
      `<!DOCTYPE html>
<html>
<head>
  <meta charset="utf-8">
  <title>Missing Code</title>
</head>
<body style="font-family: -apple-system, sans-serif; background: #0c0a09; color: #f5f5f4; padding: 40px; text-align: center;">
  <h2>Missing authorization code</h2>
  <p style="color: #a8a29e;">Please start sign-in from the Svaram Android app.</p>
</body>
</html>`,
      { status: 400, headers: { 'Content-Type': 'text/html; charset=utf-8' } }
    );
  }

  // Fallback if Android App Link did not catch the HTTPS callback in the OS
  const deepLink = `svaram://auth/callback?code=${encodeURIComponent(code)}`;
  const intentLink = `intent://auth/android?code=${encodeURIComponent(code)}#Intent;scheme=https;package=com.deepakganapathi.svaram;end`;

  const html = `<!DOCTYPE html>
<html>
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>Redirecting to Svaram...</title>
  <script>
    // Attempt automatic deep link handoff to the Android app
    window.location.href = "${deepLink}";
  </script>
</head>
<body style="font-family: -apple-system, BlinkMacSystemFont, sans-serif; background: #0c0a09; color: #f5f5f4; display: flex; align-items: center; justify-content: center; min-height: 100vh; margin: 0; padding: 20px;">
  <div style="max-width: 400px; text-align: center; background: #1c1917; padding: 32px; border-radius: 16px; border: 1px solid #292524;">
    <h2 style="font-size: 22px; font-weight: 700; margin-top: 0; color: #f59e0b;">Signed in to Svaram</h2>
    <p style="font-size: 14px; color: #a8a29e; line-height: 1.5;">Opening the Svaram Android app on your device...</p>
    <div style="margin-top: 24px;">
      <a href="${deepLink}" style="display: block; background: #f59e0b; color: #0c0a09; font-weight: 600; padding: 12px 24px; border-radius: 9999px; text-decoration: none; margin-bottom: 12px;">Open Svaram App</a>
      <a href="${intentLink}" style="display: block; background: #292524; color: #d6d3d1; font-size: 13px; padding: 10px 20px; border-radius: 9999px; text-decoration: none;">Alternative App Link</a>
    </div>
  </div>
</body>
</html>`;

  return new Response(html, {
    status: 200,
    headers: {
      'Content-Type': 'text/html; charset=utf-8',
      'Cache-Control': 'no-store, max-age=0',
    },
  });
}

function escapeHtml(str: string): string {
  return str
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#039;');
}
