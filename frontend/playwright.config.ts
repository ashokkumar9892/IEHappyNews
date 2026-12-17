import { defineConfig, devices } from '@playwright/test';

/**
 * End-to-end tests run against a running stack:
 *   API  : dotnet run (http://localhost:5080) with a LOCAL development database
 *   Web  : node dist/frontend/server/server.mjs (http://localhost:4000)
 * Admin credentials come from environment variables — see e2e/README.md. Never point these tests at production.
 */
export default defineConfig({
  testDir: './e2e',
  outputDir: './e2e/.results',
  fullyParallel: false,
  workers: 1,
  retries: 0,
  reporter: [['list'], ['json', { outputFile: 'e2e/.results/results.json' }]],
  globalSetup: './e2e/global-setup.ts',
  use: {
    baseURL: process.env['E2E_BASE_URL'] || 'http://localhost:4000',
    // A normal desktop user agent: the site deliberately treats "HeadlessChrome" as a bot for analytics and submissions.
    userAgent: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Safari/537.36 IEHN-E2E',
    trace: 'retain-on-failure'
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'], userAgent: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Safari/537.36 IEHN-E2E' } }]
});
