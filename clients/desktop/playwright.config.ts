import { defineConfig } from "@playwright/test";

const url = "http://localhost:1430";

export default defineConfig({
  testDir: "e2e",
  testMatch: "*.spec.ts",
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  workers: 2, // each test runs a daemon of its own
  use: { baseURL: url, locale: "vi-VN", viewport: { width: 1200, height: 800 }, trace: "retain-on-failure" },
  webServer: { command: "bun run dev --mode e2e --port 1430", url, reuseExistingServer: false },
});
