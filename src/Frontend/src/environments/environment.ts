// Production / default environment. Dev build replaces this with environment.development.ts.
export const environment = {
  /** `web` or `desktop` (the one-shop, one-PC edition: `ng build --configuration desktop`). */
  edition: 'web' as 'web' | 'desktop',
  production: true,
  apiBaseUrl: '/api',
  // Same origin in production — stored media URLs are root-relative and need the bearer token.
  mediaBaseUrl: '',
};
