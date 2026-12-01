import { defineConfig } from '@playwright/test';
export default defineConfig({
  testDir: './e2e',
  testMatch: 'operations-live.spec.ts',
  workers: 1,
  timeout: 90000,
  reporter: [['list']],
  use: {
    baseURL: 'http://127.0.0.1:4210',
    channel: 'msedge',
    trace: 'off',
    viewport: { width: 1440, height: 1000 },
    screenshot: 'only-on-failure',
  },
});
