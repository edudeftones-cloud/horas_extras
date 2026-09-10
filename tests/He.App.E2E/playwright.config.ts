import { defineConfig, devices } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';

const tmp = path.join(process.cwd(), '.tmp');
fs.mkdirSync(tmp, { recursive: true });

const PORT = 5099;
const BASE = `http://localhost:${PORT}`;
const dotnet = process.env.DOTNET_CMD || 'dotnet';

export default defineConfig({
  testDir: './specs',
  globalSetup: './global-setup.ts',
  timeout: 30_000,
  expect: { timeout: 7_000 },
  fullyParallel: false,
  workers: 1,
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI
    ? [['github'], ['html', { open: 'never' }]]
    : [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: BASE,
    trace: 'on-first-retry',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
  webServer: {
    command: `${dotnet} run --project ../../src/He.App --urls ${BASE}`,
    url: `${BASE}/login.html`,
    reuseExistingServer: false,
    timeout: 240_000,
    stdout: 'pipe',
    stderr: 'pipe',
    env: {
      ASPNETCORE_ENVIRONMENT: 'Development',
      Auth__DevLdap__Enable: 'true',
      Auth__Cookies__Secure: 'false',
      AllowedHosts: 'localhost',
      ConnectionStrings__He: `Data Source=${path.join(tmp, 'he-e2e.db')}`,
      DataProtection__Path: path.join(tmp, 'keys'),
      'Logging__LogLevel__Microsoft.EntityFrameworkCore': 'Warning',
      'Logging__LogLevel__Microsoft.AspNetCore': 'Warning',
    },
  },
});
