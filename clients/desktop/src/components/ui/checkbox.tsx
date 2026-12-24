import { type ComponentProps, useEffect, useRef } from "react";
import { classNames } from "@/components/ui/class-names";

export type CheckboxProps = Omit<ComponentProps<"input">, "type" | "checked" | "onChange" | "ref"> & {
  checked?: boolean;
  /** Only some of the children of this box are chosen. */
  mixed?: boolean;
  onChange?: (checked: boolean) => void;
  /** The accessible name of a box without visible text. */
  label?: string;
};

/** A native checkbox under a drawn box, so keyboard, form and screen reader behaviour stay the browser's. */
export function Checkbox({
  checked = false,
  mixed = false,
  onChange,
  label,
  className,
  children,
  ...rest
}: CheckboxProps) {
  const ref = useRef<HTMLInputElement>(null);
  const partly = mixed && !checked;
  useEffect(() => {
    if (ref.current) ref.current.indeterminate = partly;
  }, [partly]);
  return (
    <label className={classNames("sg-check", className)}>
      <input
        ref={ref}
        type="checkbox"
        checked={checked}
        aria-label={label}
        aria-checked={partly ? "mixed" : checked}
        onChange={(event) => onChange?.(event.target.checked)}
        {...rest}
      />
      <span className="sg-check__box" aria-hidden="true">
        {/* biome-ignore lint/a11y/noSvgWithoutTitle: the box is hidden from assistive technology. */}
        <svg viewBox="0 0 16 16" width="12" height="12">
          <path
            d={partly ? "M3.5 8h9" : "M3.5 8.5l3 3 6-7"}
            stroke="currentColor"
            strokeWidth="2"
            strokeLinecap="round"
            strokeLinejoin="round"
            fill="none"
          />
        </svg>
      </span>
      {children ? <span className="sg-check__label">{children}</span> : null}
    </label>
  );
}
