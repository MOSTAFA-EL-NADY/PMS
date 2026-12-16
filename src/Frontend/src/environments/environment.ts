// Production / default environment. Dev build replaces this with environment.development.ts.
export const environment = {
  production: true,
  apiBaseUrl: '/api',
  // Same origin in production — stored media URLs are root-relative and need the bearer token.
  mediaBaseUrl: '',
};
