import type { ComponentProps } from "react";
import { classNames } from "@/components/ui/class-names";

export type SwitchProps = Omit<ComponentProps<"button">, "onChange"> & {
  checked?: boolean;
  onChange?: (checked: boolean) => void;
};

/** An on/off switch. */
export function Switch({ checked = false, onChange, className, ...rest }: SwitchProps) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      onClick={() => onChange?.(!checked)}
      className={classNames("sg-switch", className)}
      {...rest}
    >
      <span className="sg-switch__knob" />
    </button>
  );
}
