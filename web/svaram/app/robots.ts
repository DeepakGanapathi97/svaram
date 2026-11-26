import type { MetadataRoute } from 'next';

export default function robots(): MetadataRoute.Robots {
  return {
    rules: [
      {
        userAgent: '*',
        allow: '/',
        disallow: ['/admin/', '/api/', '/connect', '/pay/'],
      },
    ],
    sitemap: 'https://svaram.app/sitemap.xml',
  };
}
