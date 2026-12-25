import type { ComponentProps, ReactNode } from "react";
import { classNames } from "@/components/ui/class-names";

export type SettingRowProps = Omit<ComponentProps<"div">, "title" | "children" | "onToggle"> & {
  title: ReactNode;
  description?: ReactNode;
  control: ReactNode;
  /** Makes a click anywhere on the row, outside the control, toggle the setting. */
  onToggle?: () => void;
};

/** One setting: its title and description, and its control at the right. */
export function SettingRow({ title, description, control, onToggle, className, ...rest }: SettingRowProps) {
  return (
    // biome-ignore lint/a11y/noStaticElementInteractions: the row only widens the pointer target of its control.
    // biome-ignore lint/a11y/useKeyWithClickEvents: the keyboard uses the control itself.
    <div
      className={classNames("sg-settingrow", onToggle && "is-toggle", className)}
      onClick={
        onToggle
          ? (event) => {
              if (!(event.target as Element).closest(".sg-settingrow__control")) onToggle();
            }
          : undefined
      }
      {...rest}
    >
      <span className="sg-settingrow__text">
        <span className="sg-settingrow__title">{title}</span>
        {description ? <span className="sg-settingrow__desc">{description}</span> : null}
      </span>
      <span className="sg-settingrow__control">{control}</span>
    </div>
  );
}
