import type { ComponentProps } from "react";
import { classNames } from "@/components/ui/class-names";

export type IconButtonProps = ComponentProps<"button"> & { label: string; size?: number; active?: boolean };

/** A square button that shows only an icon; `label` is its name and tooltip. */
export function IconButton({ label, size = 36, active = false, className, ...rest }: IconButtonProps) {
  return (
    <button
      type="button"
      aria-label={label}
      title={label}
      aria-pressed={active ? true : undefined}
      className={classNames("sg-iconbtn", active && "is-active", className)}
      style={{ width: size, height: size }}
      {...rest}
    />
  );
}
