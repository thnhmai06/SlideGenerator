import { describe, expect, it } from "vitest";
import type { Settings } from "@/daemon/contract";
import { changedElsewhere, edit, flatten, follow, NO_DRAFT, nest, ready, toDefaults } from "./settings-draft";

const settings: Settings = {
  performance: { maxConcurrentWorksheets: 5 },
  network: {
    proxy: { useProxy: false, proxyAddress: "", domain: "", username: "", password: "" },
    retry: { maxRetries: 3, timeout: 30, maxRetryDelay: 16 },
    maxDownloadBytes: 52_428_800,
    maxBytesPerSecond: 0,
  },
  preview: { fallbackFont: "Arial" },
  update: { autoUpdate: true },
};
const saved = flatten(settings);
const WORKSHEETS = "performance.maxConcurrentWorksheets";

describe("settings draft", () => {
  it("names every field by its path, without the updates that About owns", () => {
    expect(saved["network.retry.timeout"]).toBe(30);
    expect(Object.keys(saved)).not.toContain("update.autoUpdate");
  });

  it("builds only the changed fields, on every level", () => {
    expect(nest({ "network.retry.timeout": 5, [WORKSHEETS]: 2 })).toEqual({
      network: { retry: { timeout: 5 } },
      performance: { maxConcurrentWorksheets: 2 },
    });
  });

  it("holds what differs from the saved value and nothing else", () => {
    const changed = edit(NO_DRAFT, saved, WORKSHEETS, 2);
    expect(changed.edits).toEqual({ [WORKSHEETS]: 2 });
    expect(edit(changed, saved, WORKSHEETS, 5)).toEqual(NO_DRAFT);
  });

  it("keeps the draft and says so when a setting changes elsewhere", () => {
    const changed = edit(NO_DRAFT, saved, WORKSHEETS, 2);
    const other = { ...saved, "network.retry.timeout": 9 };
    expect(follow(changed, other).edits).toEqual(changed.edits);
    expect(changedElsewhere(changed, other)).toBe(true);
    expect(changedElsewhere(changed, saved)).toBe(false);
  });

  it("is over once its own save arrives, with no word of another place", () => {
    const changed = edit(NO_DRAFT, saved, WORKSHEETS, 2);
    const after = { ...saved, [WORKSHEETS]: 2 };
    expect(changedElsewhere(changed, after)).toBe(false);
    expect(follow(changed, after)).toEqual(NO_DRAFT);
  });

  it("sends a blank font as the Arial the daemon would store", () => {
    const changed = edit(NO_DRAFT, { ...saved, "preview.fallbackFont": "Inter" }, "preview.fallbackFont", "  ");
    expect(ready(changed).edits["preview.fallbackFont"]).toBe("Arial");
  });

  it("restores only what is not at its default", () => {
    expect(toDefaults({ ...saved, [WORKSHEETS]: 2 }, saved)).toEqual({ [WORKSHEETS]: 5 });
  });
});
