import { defineConfig } from '@playwright/test';
import path from 'node:path';

/**
 * End-to-end suite (decision F-3): drives the real Angular app against the real API.
 *
 * Local run (default): a fresh, uniquely named SQL Server database is created and migrated, the API (with the Hangfire
 * server) and the Angular dev server are started on dedicated ports, and the database is dropped afterwards.
 *   E2E_SQL_SERVER      SQL Server instance for the throwaway database (default: (localdb)\MSSQLLocalDB)
 *   E2E_BROWSER_CHANNEL installed browser to drive: msedge (default), chrome, or chromium (needs `npx playwright install`)
 *
 * Smoke run against a deployed environment: set E2E_BASE_URL (e.g. the Azure Static Web Apps URL). No servers or
 * database are started; the target must have mock sign-in enabled (Auth:MockLoginEnabled).
 */
const externalBaseUrl = process.env['E2E_BASE_URL'];
const API_PORT = 5299;
const WEB_PORT = 4299;

// Set once in the runner process; worker processes inherit it, so every process agrees on the database name.
process.env['E2E_DB_NAME'] ??= `ClaimsModuleE2E_${Date.now()}`;
const sqlServer = process.env['E2E_SQL_SERVER'] ?? '(localdb)\\MSSQLLocalDB';
const connectionString = `Server=${sqlServer};Database=${process.env['E2E_DB_NAME']};Trusted_Connection=True;TrustServerCertificate=True`;
const repoRoot = path.resolve(__dirname, '..', '..');

export default defineConfig({
  testDir: './e2e',
  testMatch: '**/*.e2e.ts',
  // One worker: scenarios are independent (each creates its own claims) but share the signed-in browser context per test.
  workers: 1,
  fullyParallel: false,
  retries: 0,
  timeout: 120_000,
  expect: { timeout: 15_000 },
  reporter: [['list'], ['html', { open: 'never', outputFolder: 'playwright-report' }]],
  outputDir: 'test-results',
  use: {
    baseURL: externalBaseUrl ?? `http://localhost:${WEB_PORT}`,
    channel: process.env['E2E_BROWSER_CHANNEL'] ?? 'msedge',
    viewport: { width: 1440, height: 900 },
    locale: 'en-US',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  globalTeardown: externalBaseUrl ? undefined : './e2e/global-teardown.ts',
  webServer: externalBaseUrl
    ? undefined
    : [
        {
          // Fresh database per run: migrate, then start the API (Development settings, Hangfire server on).
          command:
            `dotnet tool run dotnet-ef database update -p src/ClaimsModule.Persistence -s src/ClaimsModule.Persistence --connection "${connectionString}"` +
            ` && dotnet run --project src/ClaimsModule.API --no-launch-profile -- --environment Development --urls http://localhost:${API_PORT}` +
            ` "--ConnectionStrings:ClaimsDb=${connectionString}"`,
          cwd: repoRoot,
          url: `http://localhost:${API_PORT}/api/auth/mock-users`,
          timeout: 300_000,
          reuseExistingServer: false,
          stdout: 'ignore',
          stderr: 'pipe',
        },
        {
          command: `npx ng serve --port ${WEB_PORT} --proxy-config e2e/proxy.e2e.json`,
          url: `http://localhost:${WEB_PORT}`,
          timeout: 180_000,
          reuseExistingServer: false,
          stdout: 'ignore',
          stderr: 'pipe',
        },
      ],
});
