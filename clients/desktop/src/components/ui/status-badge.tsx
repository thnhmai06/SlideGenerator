import type { ComponentProps } from "react";
import { classNames } from "@/components/ui/class-names";
import { Icon } from "@/components/ui/icon";
import type { IconName } from "@/components/ui/icon-data";

const STATUSES = {
  Pending: { tone: "neutral", icon: "clock" },
  Running: { tone: "info", icon: "play-solid", pulse: true },
  Paused: { tone: "warning", icon: "pause" },
  Complete: { tone: "success", icon: "checkmark-circle" },
  Failed: { tone: "danger", icon: "error-circle" },
  Cancelled: { tone: "neutral", icon: "stop" },
  Skipped: { tone: "neutral", icon: "dismiss", ghost: true },
  Waiting: { tone: "neutral", icon: "clock" },
  Processing: { tone: "info", icon: "play-solid", pulse: true },
  Done: { tone: "success", icon: "checkmark-circle" },
  Error: { tone: "danger", icon: "error-circle" },
} satisfies Record<string, { tone: string; icon: IconName; pulse?: boolean; ghost?: boolean }>;

export type Status = keyof typeof STATUSES;

export type StatusBadgeProps = ComponentProps<"span"> & { status: Status; label: string };

/** One badge for every state of a job or a row: the label says the state, the tone and icon reinforce it. */
export function StatusBadge({ status, label, className, ...rest }: StatusBadgeProps) {
  const look: { tone: string; icon: IconName; pulse?: boolean; ghost?: boolean } = STATUSES[status];
  return (
    <span
      className={classNames("sg-pill", `sg-pill--${look.tone}`, look.ghost && "sg-pill--ghost", className)}
      data-status={status}
      {...rest}
    >
      <span className={classNames("kit-statusicon", look.pulse && "is-pulse")} aria-hidden="true">
        <Icon name={look.icon} size={12} />
      </span>
      {label}
    </span>
  );
}
