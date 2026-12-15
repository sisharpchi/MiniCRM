import { defineConfig } from "@playwright/test";

// Requires the local HTTPS development host and a disposable database.
// Run a fresh Vite instance so this cannot reuse a different API proxy.
const baseURL = "http://localhost:5183";
export default defineConfig({
  testDir: "live",
  outputDir: "test-results/live",
  workers: 1,
  timeout: 60000,
  expect: { timeout: 10000 },
  use: {
    baseURL,
    locale: "en-GB",
    trace: "off",
    screenshot: "off",
    video: "off",
  },
  webServer: {
    command: "npm run dev -- --host localhost --port 5183 --strictPort",
    url: baseURL,
  },
});
