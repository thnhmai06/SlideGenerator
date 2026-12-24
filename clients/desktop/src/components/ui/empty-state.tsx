import type { ComponentProps, ReactNode } from "react";
import { classNames } from "@/components/ui/class-names";
import { Icon } from "@/components/ui/icon";
import type { IconName } from "@/components/ui/icon-data";

export type EmptyStateProps = Omit<ComponentProps<"div">, "title"> & {
  icon?: IconName;
  title: string;
  action?: ReactNode;
};

/** A short sentence and the action that fills an empty space. */
export function EmptyState({ icon, title, action, className, children, ...rest }: EmptyStateProps) {
  return (
    <div className={classNames("sg-empty", className)} {...rest}>
      {icon ? (
        <span className="sg-empty__icon">
          <Icon name={icon} size={32} />
        </span>
      ) : null}
      <h3>{title}</h3>
      {children ? <p className="small muted">{children}</p> : null}
      {action}
    </div>
  );
}
