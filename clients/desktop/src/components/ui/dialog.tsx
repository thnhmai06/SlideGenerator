import { type ComponentProps, type ReactNode, useEffect, useEffectEvent, useRef } from "react";
import { classNames } from "@/components/ui/class-names";
import { Icon } from "@/components/ui/icon";
import { IconButton } from "@/components/ui/icon-button";

export type DialogProps = Omit<ComponentProps<"div">, "title" | "ref"> & {
  title: string;
  closeLabel: string;
  icon?: ReactNode;
  variant?: "settings" | "about" | "tips";
  wide?: boolean;
  /** Set to false when the children are a layout of their own and need no body around them. */
  body?: boolean;
  /** A footer strip that stays. */
  bar?: ReactNode;
  /** The buttons at the right. */
  actions?: ReactNode;
  onDismiss: () => void;
};

/**
 * A modal on a flat scrim, in the nearest positioned ancestor. Esc and a click on the scrim dismiss it; focus moves
 * in on open and returns to the opener on close.
 */
export function Dialog({
  title,
  closeLabel,
  icon,
  variant,
  wide,
  body = true,
  bar,
  actions,
  onDismiss,
  className,
  children,
  ...rest
}: DialogProps) {
  const ref = useRef<HTMLDivElement>(null);
  const opener = useRef<Element>(null);
  const onEscape = useEffectEvent((event: KeyboardEvent) => {
    // Every open dialog hears the key; only the one on top acts on it.
    const onTop = [...document.querySelectorAll('.sg-dialog[aria-modal="true"]')].at(-1) === ref.current;
    if (event.key !== "Escape" || !onTop) return;
    event.stopPropagation();
    onDismiss();
  });

  useEffect(() => {
    opener.current ??= document.activeElement; // strict mode runs this twice, the second time from inside
    ref.current?.focus();
    const onKey = (event: KeyboardEvent) => onEscape(event);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("keydown", onKey);
      if (opener.current instanceof HTMLElement) opener.current.focus();
    };
  }, []);

  return (
    // biome-ignore lint/a11y/noStaticElementInteractions: a click beside the dialog closes it; the keyboard has Esc.
    <div
      className="sg-scrim"
      onMouseDown={(event) => {
        if (event.target === event.currentTarget) onDismiss();
      }}
    >
      <div
        ref={ref}
        tabIndex={-1}
        role="dialog"
        aria-modal="true"
        aria-label={title}
        className={classNames("sg-dialog", wide && "sg-dialog--wide", variant && `sg-dialog--${variant}`, className)}
        {...rest}
      >
        <div className={classNames("sg-dialog__head", variant && "sg-dialog__head--pad")}>
          <h3 style={{ flex: 1, ...(icon && { display: "flex", alignItems: "center", gap: "var(--space-2)" }) }}>
            {icon}
            {title}
          </h3>
          <IconButton label={closeLabel} onClick={onDismiss}>
            <Icon name="dismiss" size={18} />
          </IconButton>
        </div>
        {body ? (
          // The tips are text only, so their scrolling body must take the focus itself.
          <div className={variant ? "sg-dialog__body" : undefined} tabIndex={variant === "tips" ? 0 : undefined}>
            {children}
          </div>
        ) : (
          children
        )}
        {bar ? <div className="sg-dialog__bar">{bar}</div> : null}
        {actions ? <div className="sg-dialog__actions">{actions}</div> : null}
      </div>
    </div>
  );
}
