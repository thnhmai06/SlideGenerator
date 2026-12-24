import { describe, expect, it } from "vitest";
import type { UpdateState } from "@/daemon/contract";
import { updateView } from "./update-view";

const now = Date.parse("2026-12-25T00:00:00Z");
const state: UpdateState = {
  status: "Idle",
  lastChecked: null,
  release: null,
  downloaded: 0,
  error: null,
};
const release = {
  version: "1.1.0",
  date: null,
  size: 1,
  added: [],
  changed: [],
  deprecated: [],
  removed: [],
  fixed: [],
  security: [],
};
const failed = (type: "Update.CheckFailed" | "Update.DownloadFailed"): UpdateState => ({
  ...state,
  status: "Failed",
  error: { type, message: "m" },
});

describe("updateView", () => {
  it("claims the latest version only while the check is fresh", () => {
    const at = (lastChecked: string) => updateView({ ...state, status: "UpToDate", lastChecked }, now);
    expect(at("2026-12-20T00:00:00Z")).toBe("upToDate");
    expect(at("2026-12-01T00:00:00Z")).toBe("unchecked");
  });

  it("claims nothing while idle", () => {
    expect(updateView(state, now)).toBe("unchecked");
    expect(updateView({ ...state, lastChecked: "2026-12-24T00:00:00Z" }, now)).toBe("unchecked");
  });

  it("tells which of the two steps failed", () => {
    expect(updateView(failed("Update.CheckFailed"), now)).toBe("checkFailed");
    expect(updateView({ ...failed("Update.DownloadFailed"), release }, now)).toBe("downloadFailed");
  });
});
