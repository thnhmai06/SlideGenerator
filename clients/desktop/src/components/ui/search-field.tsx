import { useRef } from "react";
import { Icon } from "./icon";
import { IconButton } from "./icon-button";

export type SearchFieldProps = {
  /** Also shown while the field is empty. */
  label: string;
  clearLabel: string;
  value: string;
  onChange: (value: string) => void;
  icon?: boolean;
};

/** A field that filters a list. Esc empties it before it closes anything around it. */
export function SearchField({ label, clearLabel, value, onChange, icon }: SearchFieldProps) {
  const input = useRef<HTMLInputElement>(null);
  return (
    <span className={icon ? "kit-find kit-find--icon" : "kit-find"}>
      {icon ? (
        <span className="kit-find__icon">
          <Icon name="search" size={16} />
        </span>
      ) : null}
      <input
        ref={input}
        type="search"
        className="kit-search"
        aria-label={label}
        placeholder={label}
        value={value}
        onChange={(event) => onChange(event.target.value)}
        onKeyDown={(event) => {
          if (event.key !== "Escape" || !value) return;
          event.preventDefault();
          event.stopPropagation();
          onChange("");
        }}
      />
      {value ? (
        <IconButton
          className="kit-find__clear"
          size={22}
          label={clearLabel}
          onClick={() => {
            onChange("");
            input.current?.focus();
          }}
        >
          <Icon name="dismiss" size={12} />
        </IconButton>
      ) : null}
    </span>
  );
}
