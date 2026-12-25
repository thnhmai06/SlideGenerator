import { expect, test, vi } from "vitest";

test("the day of a release is the same everywhere", async () => {
  vi.stubEnv("TZ", "America/New_York");
  vi.resetModules();
  const { formatDateTime, formatDayOfRelease } = await import("./format");
  expect(formatDateTime("2026-12-24T00:00:00Z")).toContain("23");
  expect(formatDayOfRelease("2026-12-24T00:00:00Z")).toContain("24");
});
