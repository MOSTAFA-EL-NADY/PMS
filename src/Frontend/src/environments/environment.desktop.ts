// Desktop edition (one shop, one PC, no network): `npm run build:desktop`. The API serves this build
// itself on 127.0.0.1, so every call is same-origin and relative, as in production.
export const environment = {
  /** `web` or `desktop` (the one-shop, one-PC edition: `ng build --configuration desktop`). */
  edition: 'desktop' as 'web' | 'desktop',
  production: true,
  apiBaseUrl: '/api',
  mediaBaseUrl: '',
};
