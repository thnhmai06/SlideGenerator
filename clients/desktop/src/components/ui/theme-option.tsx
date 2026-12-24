import type { ComponentProps, ReactNode } from "react";
import { classNames } from "@/components/ui/class-names";

export type ThemeOptionProps = ComponentProps<"button"> & { checked?: boolean; preview: ReactNode };

/** A theme to choose, shown by a preview above its name. */
export function ThemeOption({ checked = false, preview, className, children, ...rest }: ThemeOptionProps) {
  return (
    <button type="button" aria-pressed={checked} className={classNames("sg-theme-option", className)} {...rest}>
      <span style={{ display: "flex", flexDirection: "column", gap: "var(--space-2)", alignItems: "center" }}>
        {preview}
        <span className="small">{children}</span>
      </span>
    </button>
  );
}
