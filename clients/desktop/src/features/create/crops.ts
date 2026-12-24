import type { AnchorType, Crop, InterestType, Point } from "@/daemon/contract";
import { DEFAULT_CROPS } from "./draft";

/** The crop that follows something else, keeping of the old one what still means the same. */
export function retarget(crop: Crop, type: "Anchor", target: AnchorType): Crop;
export function retarget(crop: Crop, type: "Interest", target: InterestType): Crop;
export function retarget(crop: Crop, type: Crop["type"], target: AnchorType | InterestType): Crop;
export function retarget(crop: Crop, type: Crop["type"], target: AnchorType | InterestType): Crop {
  if (type === "Interest") return { type, interestType: target as InterestType };
  const before = crop.type === "Anchor" ? crop : null;
  const anchorType = target as AnchorType;
  // A shift is measured on the face or on the picture, so it does not carry from one to the other.
  const same = before && (anchorType === "Image") === (before.anchorType === "Image");
  return {
    type,
    anchorType,
    anchorRatio: same ? before.anchorRatio : { x: 0, y: 0 },
    pivot: before ? before.pivot : { x: 0.5, y: 0.5 },
  };
}

/** Where "reset" puts the anchor point in the frame. */
export const homePivot = (target: AnchorType): Point => ({
  x: 0.5,
  y: target === "Image" ? 0.5 : target === "Face" ? 0.4 : 0.33,
});

export const isDefault = (crops: Crop[]) => JSON.stringify(crops) === JSON.stringify(DEFAULT_CROPS);
