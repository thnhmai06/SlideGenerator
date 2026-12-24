import type { ComponentProps } from "react";
import { classNames } from "@/components/ui/class-names";

export type ShapeOverlayProps = ComponentProps<"div"> & { state?: "assigned" | "unassigned" };

/** The outline over a shape of a slide, saying whether it has a rule. */
export function ShapeOverlay({ state = "unassigned", className, ...rest }: ShapeOverlayProps) {
  return <div className={classNames("sg-shape-overlay", `sg-shape-overlay--${state}`, className)} {...rest} />;
}
