import type { ComponentProps } from "react";
import { classNames } from "@/components/ui/class-names";

export type ProgressBarProps = ComponentProps<"div"> & { label: string; value?: number; total?: number };

/** A progress bar; without a value and a total it shows that the amount is unknown. */
export function ProgressBar({ label, value, total, className, ...rest }: ProgressBarProps) {
  const known = value !== undefined && total !== undefined && total > 0;
  return (
    <div
      className={classNames("sg-progress", !known && "sg-progress--indeterminate", className)}
      role="progressbar"
      aria-label={label}
      aria-valuenow={known ? value : undefined}
      aria-valuemin={0}
      aria-valuemax={known ? total : undefined}
      {...rest}
    >
      <div
        className="sg-progress__fill"
        style={
          known ? { transform: `translateX(${Math.min(100, Math.max(0, (value / total) * 100)) - 100}%)` } : undefined
        }
      />
    </div>
  );
}
