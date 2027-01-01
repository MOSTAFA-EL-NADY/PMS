// Production: the admin app is served from the admin API's own host (behind the VPN / IP allowlist),
// so its calls are same-origin and relative.
export const environment = {
  production: true,
  apiBaseUrl: '/api',
};
