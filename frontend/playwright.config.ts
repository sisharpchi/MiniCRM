import { defineConfig } from "@playwright/test";
const baseURL = "http://localhost:5182";
export default defineConfig({
  testDir: "tests",
  use: { baseURL, locale: "en-GB", timezoneId: "America/New_York" },
  webServer: {
    command: "npm run dev -- --host localhost --port 5182 --strictPort",
    url: baseURL,
  },
  expect: { timeout: 4000 },
});
