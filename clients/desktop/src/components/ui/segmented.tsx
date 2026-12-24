import { type ComponentProps, type ReactNode, useRef } from "react";
import { classNames } from "@/components/ui/class-names";

export type SegmentedOption<T extends string> = { value: T; label: ReactNode; disabled?: boolean };

export type SegmentedProps<T extends string> = Omit<ComponentProps<"div">, "onChange"> & {
  options: SegmentedOption<T>[];
  value: T;
  onChange?: (value: T) => void;
  label: string;
  size?: "sm" | "md";
};

/** A choice of one among a few short options: a radio group with roving arrow keys. */
export function Segmented<T extends string>({
  options,
  value,
  onChange,
  label,
  size = "md",
  className,
  ...rest
}: SegmentedProps<T>) {
  const refs = useRef<(HTMLButtonElement | null)[]>([]);
  const move = (index: number, step: number) => {
    const next = (index + step + options.length) % options.length;
    const option = options[next];
    if (!option) return;
    onChange?.(option.value);
    refs.current[next]?.focus();
  };
  return (
    <div
      role="radiogroup"
      aria-label={label}
      className={classNames("sg-seg", size === "sm" && "sg-seg--sm", className)}
      {...rest}
    >
      {options.map((option, index) => {
        const on = option.value === value;
        return (
          // biome-ignore lint/a11y/useSemanticElements: a segment is drawn as a button, which a radio input cannot be.
          <button
            key={option.value}
            type="button"
            role="radio"
            aria-checked={on}
            disabled={option.disabled}
            ref={(element) => {
              refs.current[index] = element;
            }}
            tabIndex={on ? 0 : -1}
            className={classNames("sg-seg__opt", on && "is-checked")}
            onClick={() => onChange?.(option.value)}
            onKeyDown={(event) => {
              const step = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[event.key];
              if (!step) return;
              event.preventDefault();
              move(index, step);
            }}
          >
            {option.label}
          </button>
        );
      })}
    </div>
  );
}
