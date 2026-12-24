import { type ComponentProps, type ReactNode, useId } from "react";
import { classNames } from "@/components/ui/class-names";
import { Icon } from "@/components/ui/icon";

export type DisclosureProps = Omit<ComponentProps<"section">, "title" | "onToggle"> & {
  title: ReactNode;
  /** Stays visible while closed. */
  summary?: ReactNode;
  /** A step number. */
  badge?: ReactNode;
  open?: boolean;
  onToggle?: () => void;
  tone?: "warn" | "error";
  actions?: ReactNode;
};

/** A titled region that opens and closes. */
export function Disclosure({
  title,
  summary,
  badge,
  open = false,
  onToggle,
  tone,
  actions,
  className,
  children,
  ...rest
}: DisclosureProps) {
  const id = useId();
  return (
    <section className={classNames("sg-disc", open && "is-open", tone && `sg-disc--${tone}`, className)} {...rest}>
      <div className="sg-disc__head">
        <button type="button" className="sg-disc__btn" aria-expanded={open} aria-controls={id} onClick={onToggle}>
          <Icon name="chevron-right" size={14} className="sg-disc__chev" />
          {badge != null ? <span className="sg-disc__badge">{badge}</span> : null}
          <span className="sg-disc__title">{title}</span>
          {summary ? <span className="sg-disc__sum">{summary}</span> : null}
        </button>
        {actions ? <span className="sg-disc__actions">{actions}</span> : null}
      </div>
      {open ? (
        <div className="sg-disc__body" id={id}>
          {children}
        </div>
      ) : null}
    </section>
  );
}
