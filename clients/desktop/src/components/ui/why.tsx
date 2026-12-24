import { type ComponentProps, type SyntheticEvent, useState } from "react";
import { AtRoot } from "./at-root";
import { Icon } from "./icon";

export type WhyProps = {
  level: "block" | "warn";
  title: string;
  /** What the count means. */
  text: string;
} & (
  | ({ onClick: NonNullable<ComponentProps<"button">["onClick"]> } & ComponentProps<"button">)
  | ({ onClick?: undefined } & ComponentProps<"strong">)
);

const WIDTH = 328;

/** A red or yellow count that says what it means while it has the pointer or the focus. With `onClick` it is a button. */
export function Why({ level, title, text, children, ...rest }: WhyProps) {
  const [at, setAt] = useState<{ left: number; top?: number; bottom?: number } | null>(null);
  const show = ({ currentTarget }: SyntheticEvent<HTMLElement>) => {
    const { left, top, bottom } = currentTarget.getBoundingClientRect();
    const place = { left: Math.max(8, Math.min(left, innerWidth - WIDTH)) };
    setAt(bottom > innerHeight * 0.6 ? { ...place, bottom: innerHeight - top + 6 } : { ...place, top: bottom + 6 });
  };
  const hide = () => setAt(null);
  const watch = { onMouseEnter: show, onMouseLeave: hide, onFocus: show, onBlur: hide };
  const content = (
    <>
      {children}
      {at ? (
        <AtRoot>
          <span role="tooltip" className={`kit-why is-${level}`} style={at}>
            <span className="kit-why__head">
              <Icon name={level === "block" ? "error-circle" : "warning"} size={16} filled /> {title}
            </span>
            <span>{text}</span>
          </span>
        </AtRoot>
      ) : null}
    </>
  );
  return rest.onClick ? (
    <button type="button" {...(rest as ComponentProps<"button">)} {...watch}>
      {content}
    </button>
  ) : (
    <strong {...(rest as ComponentProps<"strong">)} {...watch}>
      {content}
    </strong>
  );
}
