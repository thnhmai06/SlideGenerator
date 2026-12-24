import type { ComponentProps, ReactNode } from "react";
import { classNames } from "@/components/ui/class-names";

export type StickyFooterProps = ComponentProps<"div"> & { summary?: ReactNode };

/** Totals at the left and the primary action at the right, pinned to the bottom of a scroll area. */
export function StickyFooter({ summary, className, children, ...rest }: StickyFooterProps) {
  return (
    <div className={classNames("sg-footbar", className)} {...rest}>
      <div className="sg-footbar__sum">{summary}</div>
      <div className="sg-footbar__act">{children}</div>
    </div>
  );
}
