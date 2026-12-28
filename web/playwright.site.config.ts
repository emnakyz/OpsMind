import { defineConfig } from '@playwright/test';
import application from './playwright.config';

// Tests the output of `npm run build:site` as GitHub Pages serves it: static files under /OpsMind/, no API.
export default defineConfig({
  ...application,
  testDir: 'e2e-site',
  use: { ...application.use, baseURL: 'http://127.0.0.1:5092/OpsMind/' },
  webServer: {
    command: 'npm run preview:site',
    url: 'http://127.0.0.1:5092/OpsMind/',
    reuseExistingServer: false,
  },
});
