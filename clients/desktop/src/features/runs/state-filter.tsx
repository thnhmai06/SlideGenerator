import { useEffect, useRef, useState } from "react";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { classNames } from "@/components/ui/class-names";
import { Icon } from "@/components/ui/icon";
import { StatusBadge } from "@/components/ui/status-badge";
import type { Status } from "@/daemon/contract";
import { formatCount } from "@/lib/format";
import { useWords } from "@/services/services";

/** A dropdown of statuses. The box in its head takes every one or none. They add up: any of them. */
export function StateFilter({
  options,
  value,
  onChange,
}: {
  options: Status[];
  value: Status[];
  onChange: (value: Status[]) => void;
}) {
  const { filter, status } = useWords().runs;
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLSpanElement>(null);
  useEffect(() => {
    if (!open) return;
    const away = (event: Event) => {
      if (!root.current?.contains(event.target as Node)) setOpen(false);
    };
    document.addEventListener("pointerdown", away);
    return () => document.removeEventListener("pointerdown", away);
  }, [open]);
  const all = value.length === options.length;
  return (
    // biome-ignore lint/a11y/noStaticElementInteractions: it only hears Esc from what is inside.
    <span
      ref={root}
      className="kit-run__filter"
      onKeyDown={(event) => {
        if (event.key !== "Escape" || !open) return;
        event.preventDefault();
        event.stopPropagation();
        setOpen(false);
        root.current?.querySelector<HTMLElement>("[aria-expanded]")?.focus();
      }}
    >
      <Button
        className={classNames("sg-btn--sm", value.length > 0 && "is-on")}
        aria-label={value.length ? `${filter.name}: ${formatCount(value.length)}` : filter.name}
        title={filter.tip}
        aria-expanded={open}
        onClick={() => setOpen(!open)}
      >
        <Icon name="funnel" size={16} />
        {value.length ? <span>{formatCount(value.length)}</span> : null}
      </Button>
      {/* biome-ignore lint/a11y/useSemanticElements: the menu is not a form of its own. */}
      <div className={classNames("kit-run__menu", open && "is-open")} role="group" aria-label={filter.name}>
        <div className="kit-run__menuhead">
          <Checkbox
            checked={all}
            mixed={!all && value.length > 0}
            label={filter.all}
            onChange={(on) => onChange(on ? options : [])}
          />
          <strong>{filter.name}</strong>
        </div>
        {options.map((option) => (
          <Checkbox
            key={option}
            className="kit-run__state"
            label={status[option]}
            checked={value.includes(option)}
            onChange={(on) => onChange(on ? [...value, option] : value.filter((item) => item !== option))}
          >
            <StatusBadge status={option} label={status[option]} />
          </Checkbox>
        ))}
      </div>
    </span>
  );
}
