// Development environment — points at the locally-running PMS.Api (http profile).
export const environment = {
  production: false,
  apiBaseUrl: 'https://localhost:5002/api',
  // Origin serving uploaded media (static files under the API's wwwroot).
  mediaBaseUrl: 'https://localhost:5002',
};
