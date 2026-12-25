import type { ComponentProps } from "react";
import { classNames } from "@/components/ui/class-names";

export type InputProps = ComponentProps<"input"> & { mono?: boolean };

/** A text input; `mono` for paths and other machine text. */
export function Input({ mono, className, ...rest }: InputProps) {
  return <input className={classNames("sg-input", mono && "sg-input--mono", className)} {...rest} />;
}
