// API base URL. Local development: '/api' is proxied to the API by the dev server (proxy.conf.json, decision F-1).
// A deployment that hosts the SPA on another origin (Azure Static Web Apps) replaces this file with one that points
// at the App Service URL; that origin must then be listed in the API's Cors:AllowedOrigins.
export const environment = {
  apiBaseUrl: '/api',
};
