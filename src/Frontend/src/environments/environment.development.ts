// Development environment — points at the locally-running PMS.Api (http profile).
export const environment = {
  production: false,
  apiBaseUrl: 'https://localhost:5002/api',
  // Origin of the API's authenticated media endpoint (/uploads/...); fetched with the bearer token.
  mediaBaseUrl: 'https://localhost:5002',
};
