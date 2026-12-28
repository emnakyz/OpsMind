import { defineConfig, devices } from '@playwright/test';

// Uses the installed Microsoft Edge, so no browser is downloaded.
export default defineConfig({
  testDir: 'e2e',
  fullyParallel: true,
  workers: 4,
  // CI runners are several times slower than a developer machine.
  timeout: 60_000,
  forbidOnly: true,
  reporter: 'list',
  use: { baseURL: 'http://127.0.0.1:5090', channel: 'msedge', trace: 'retain-on-failure' },
  projects: [
    { name: 'desktop', use: { viewport: { width: 1280, height: 900 } } },
    { name: 'phone', use: { ...devices['Pixel 7'], channel: 'msedge' } },
  ],
  // An own port and a high request limit: many tests share one client address.
  webServer: {
    command: 'dotnet run --project ../src/OpsMind.Api --no-launch-profile -- --urls http://127.0.0.1:5090 --RateLimit:PermitsPerMinute 100000',
    url: 'http://127.0.0.1:5090/health/live',
    reuseExistingServer: false,
    timeout: 60_000,
  },
});
