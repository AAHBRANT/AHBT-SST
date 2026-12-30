import { defineConfig } from '@playwright/test';

// Porta própria para não reutilizar outro projeto aberto no Vite padrão.
export default defineConfig({
  testDir: './tests-ui',
  testMatch: 'pfacs.spec.ts',
  timeout: 45_000,
  expect: { timeout: 10_000 },
  use: { viewport: { width: 1280, height: 900 }, baseURL: 'http://localhost:5193', reducedMotion: 'reduce' },
  webServer: {
    command: 'npm run dev -- --port 5193 --strictPort',
    url: 'http://localhost:5193',
    reuseExistingServer: false,
    timeout: 60_000,
    env: { VITE_ENTRA_TENANT_ID: '' },
  },
  projects: [{ name: 'chromium', use: { browserName: 'chromium' } }],
});
