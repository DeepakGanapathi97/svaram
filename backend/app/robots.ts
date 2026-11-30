import type { MetadataRoute } from 'next';

export default function robots(): MetadataRoute.Robots {
  return {
    rules: [
      {
        userAgent: '*',
        allow: '/',
        disallow: ['/admin/', '/api/', '/connect', '/login'],
      },
    ],
    sitemap: 'https://svaram-admin-console.vercel.app/sitemap.xml',
  };
}
