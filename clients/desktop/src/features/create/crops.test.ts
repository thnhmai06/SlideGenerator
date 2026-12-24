import { describe, expect, test } from "vitest";
import type { Crop } from "@/daemon/contract";
import { homePivot, isDefault, retarget } from "./crops";
import { DEFAULT_CROPS, NEW_CROP } from "./draft";

type Anchor = Extract<Crop, { type: "Anchor" }>;
const moved: Anchor = {
  type: "Anchor",
  anchorType: "Eyes",
  anchorRatio: { x: 0.1, y: -0.2 },
  pivot: { x: 0.2, y: 0.3 },
};

describe("retarget", () => {
  test("another part of the face keeps the shift and the pivot", () => {
    expect(retarget(moved, "Anchor", "Nose")).toEqual({ ...moved, anchorType: "Nose" });
  });

  test("between face and picture the shift starts over, the pivot stays", () => {
    expect(retarget(moved, "Anchor", "Image")).toEqual({ ...moved, anchorType: "Image", anchorRatio: { x: 0, y: 0 } });
  });

  test("an anchor after a region starts in the middle", () => {
    expect(retarget(NEW_CROP.region, "Anchor", "Face")).toEqual({
      type: "Anchor",
      anchorType: "Face",
      anchorRatio: { x: 0, y: 0 },
      pivot: { x: 0.5, y: 0.5 },
    });
  });

  test("a region keeps nothing of an anchor", () => {
    expect(retarget(moved, "Interest", "Attention")).toEqual({ type: "Interest", interestType: "Attention" });
  });
});

test("the pivot a crop starts with", () => {
  expect([homePivot("Image"), homePivot("Face"), homePivot("Eyes")].map((pivot) => pivot.y)).toEqual([0.5, 0.4, 0.33]);
});

test("only the default list is the default", () => {
  expect(isDefault([...DEFAULT_CROPS])).toBe(true);
  expect(isDefault([moved, ...DEFAULT_CROPS.slice(1)])).toBe(false);
});
