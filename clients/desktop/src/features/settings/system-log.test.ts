import { expect, it } from "vitest";
import { systemLines } from "./system-log";

const line = (number: number, level: string) =>
  JSON.stringify({ number, timestamp: "2026-12-24T09:00:00Z", level, message: `m${number}`, error: null });

it("reads the lines people see and leaves out a torn or a detail line", () => {
  const text = [line(1, "Information"), line(2, "Debug"), '{"number":3,', line(4, "Error"), ""].join("\n");
  expect(systemLines(text).map(({ number }) => number)).toEqual([1, 4]);
});
