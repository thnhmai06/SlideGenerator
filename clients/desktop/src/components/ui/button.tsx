import type { ComponentProps } from "react";
import { classNames } from "@/components/ui/class-names";

export type ButtonProps = ComponentProps<"button"> & { variant?: "primary" | "tertiary" | "danger" };

/** A push button. */
export function Button({ variant = "tertiary", type = "button", className, ...rest }: ButtonProps) {
  return <button type={type} className={classNames("sg-btn", `sg-btn--${variant}`, className)} {...rest} />;
}
