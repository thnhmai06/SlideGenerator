import { type ComponentProps, type KeyboardEvent, useEffect, useRef, useState } from "react";
import { classNames } from "@/components/ui/class-names";
import { Icon } from "@/components/ui/icon";

export type DropdownOption = string | { value: string; label: string };

export type DropdownProps = Omit<ComponentProps<"div">, "onChange" | "ref"> & {
  value: string;
  options: DropdownOption[];
  onChange?: (value: string) => void;
  /** The accessible name of the list. */
  label: string;
  /** Shown while no option is selected. */
  placeholder: string;
};

/** A listbox behind a button, with a check on the selected item, which a native select cannot draw. */
export function Dropdown({ value, options, onChange, label, placeholder, className, ...rest }: DropdownProps) {
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(0);
  const rootRef = useRef<HTMLDivElement>(null);
  const items = options.map((option) => (typeof option === "string" ? { value: option, label: option } : option));
  const selected = items.find((item) => item.value === value);

  useEffect(() => {
    if (!open) return;
    const outside = (event: MouseEvent) => {
      if (!rootRef.current?.contains(event.target as Node)) setOpen(false);
    };
    document.addEventListener("mousedown", outside);
    return () => document.removeEventListener("mousedown", outside);
  }, [open]);

  const show = () => {
    setActive(
      Math.max(
        0,
        items.findIndex((item) => item.value === value),
      ),
    );
    setOpen(true);
  };
  const pick = (next: string) => {
    setOpen(false);
    onChange?.(next);
  };

  const onKeyDown = (event: KeyboardEvent) => {
    const { key } = event;
    if (!open) {
      if (key === "Enter" || key === " " || key === "ArrowDown") {
        event.preventDefault();
        show();
      }
      return;
    }
    if (key === "Escape") {
      event.stopPropagation(); // a dialog around the menu stays open
      setOpen(false);
    } else if (key === "ArrowDown") setActive((index) => Math.min(items.length - 1, index + 1));
    else if (key === "ArrowUp") setActive((index) => Math.max(0, index - 1));
    else if (key === "Home") setActive(0);
    else if (key === "End") setActive(items.length - 1);
    else if (key === "Enter" || key === " ") {
      const item = items[active];
      if (item) pick(item.value);
    } else return;
    event.preventDefault();
  };

  return (
    <div ref={rootRef} className={classNames("sg-dropdown", open && "is-open", className)} {...rest}>
      <button
        type="button"
        className="sg-dropdown__trigger"
        aria-haspopup="listbox"
        aria-expanded={open}
        onClick={() => (open ? setOpen(false) : show())}
        onKeyDown={onKeyDown}
      >
        <span className={classNames("sg-dropdown__value", !selected && "sg-dropdown__value--empty")}>
          {selected ? selected.label : placeholder}
        </span>
        <span className="sg-dropdown__chev" aria-hidden="true">
          <Icon name="chevron-down" size={16} style={{ display: "inline", flex: undefined }} />
        </span>
      </button>
      {open ? (
        // biome-ignore lint/a11y/noNoninteractiveElementToInteractiveRole: a list of options is a listbox.
        <ul className="sg-dropdown__menu" role="listbox" aria-label={label} tabIndex={-1}>
          {items.map((item, index) => (
            // biome-ignore lint/a11y/useKeyWithClickEvents: the trigger holds the focus and handles the keys.
            // biome-ignore lint/a11y/useFocusableInteractive: the focus stays on the trigger.
            <li
              key={item.value}
              // biome-ignore lint/a11y/noNoninteractiveElementToInteractiveRole: an item of the listbox.
              role="option"
              aria-selected={item.value === value}
              className={classNames(
                "sg-dropdown__opt",
                index === active && "is-active",
                item.value === value && "is-selected",
              )}
              onMouseEnter={() => setActive(index)}
              onClick={() => pick(item.value)}
            >
              <span>{item.label}</span>
              <span className="sg-dropdown__check" aria-hidden="true">
                <Icon name="checkmark" size={15} style={{ display: "inline", flex: undefined }} />
              </span>
            </li>
          ))}
        </ul>
      ) : null}
    </div>
  );
}
