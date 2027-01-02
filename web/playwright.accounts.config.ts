import { defineConfig } from '@playwright/test';
import application from './playwright.config';
import { ORIGIN } from './e2e-accounts/users.js';

// Browser, API and PostgreSQL together. Needs the database of deploy/compose.yml or ConnectionStrings__OpsMind.
export default defineConfig({
  ...application,
  testDir: 'e2e-accounts',
  // Database, worker and the first use of every code path take longer than a scripted answer.
  expect: { timeout: 20_000 },
  use: { ...application.use, baseURL: ORIGIN },
  webServer: {
    command: 'node scripts/accounts-server.mjs',
    url: `${ORIGIN}/health/ready`,
    reuseExistingServer: false,
    timeout: 120_000,
  },
});
