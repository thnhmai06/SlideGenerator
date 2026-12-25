import type { ComponentProps } from "react";
import { classNames } from "@/components/ui/class-names";

export type StatusDotProps = ComponentProps<"span"> & {
  tone?: "neutral" | "accent" | "info" | "success" | "warning" | "danger";
  pulse?: boolean;
};

/** A small dot that reinforces a state said elsewhere. */
export function StatusDot({ tone = "neutral", pulse, className, ...rest }: StatusDotProps) {
  return <span className={classNames("sg-dot", `sg-dot--${tone}`, pulse && "sg-dot--pulse", className)} {...rest} />;
}
