import { NextResponse } from 'next/server';

export const runtime = 'nodejs';
export const dynamic = 'force-static';

export async function GET() {
  const assetLinks = [
    {
      relation: ['delegate_permission/common.handle_all_urls'],
      target: {
        namespace: 'android_app',
        package_name: 'com.deepakganapathi.svaram',
        sha256_cert_fingerprints: [
          // Android development / debug keystore certificate fingerprint
          '11:40:53:D8:FD:9F:16:94:D5:84:7A:0D:DB:35:ED:C9:C2:D8:CC:1B:A1:86:EB:83:24:F0:03:B6:F3:D9:55:F4',
        ],
      },
    },
  ];

  return NextResponse.json(assetLinks, {
    headers: {
      'Content-Type': 'application/json',
      'Cache-Control': 'public, max-age=86400, s-maxage=86400',
    },
  });
}
