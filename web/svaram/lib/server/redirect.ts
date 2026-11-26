import 'server-only';

/**
 * Validates the `next` redirect target to prevent open redirects (SEC-10).
 * Rejects external origins, protocol-relative paths (`//`), backslashes (`\`),
 * dot-dot normalization traversal tricks, and anything not starting with a single forward slash.
 */
export function getSafeRedirectPath(next: string | null | undefined, defaultPath = '/'): string {
  if (!next) {
    return defaultPath;
  }

  const trimmed = next.trim();

  // SEC-10: Must match ^/(?!/) and contain no backslashes, double slashes, or protocol specifiers
  if (
    !trimmed.startsWith('/') ||
    trimmed.startsWith('//') ||
    trimmed.includes('\\') ||
    trimmed.includes(':')
  ) {
    return defaultPath;
  }

  try {
    const dummyOrigin = 'https://svaram.app';
    const parsed = new URL(trimmed, dummyOrigin);

    // Ensure origin is untouched
    if (parsed.origin !== dummyOrigin) {
      return defaultPath;
    }

    // After path normalization, pathname MUST NOT start with '//' or contain protocol-relative forms
    if (parsed.pathname.startsWith('//') || parsed.pathname.includes('//')) {
      return defaultPath;
    }

    // Must start strictly with a single '/'
    if (!parsed.pathname.startsWith('/')) {
      return defaultPath;
    }

    return parsed.pathname + parsed.search;
  } catch {
    return defaultPath;
  }
}
