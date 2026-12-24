import type { KeyboardEvent, MouseEvent, PointerEvent, ReactNode, Ref } from "react";
import { Button } from "@/components/ui/button";
import { Checkbox, type CheckboxProps } from "@/components/ui/checkbox";
import { classNames } from "@/components/ui/class-names";
import { Icon } from "@/components/ui/icon";
import { IconButton } from "@/components/ui/icon-button";
import type { IconName } from "@/components/ui/icon-data";
import { Why } from "@/components/ui/why";
import { formatCount, formatNumber } from "@/lib/format";
import { useWords } from "@/services/services";

export type RunRowProps = {
  /** 0 a run, 1 a workbook, 2 a worksheet, 3 a slide. */
  level: 0 | 1 | 2 | 3;
  /** A row of a slide: its number, `null` while it is being made. */
  slide?: number | null;
  icon: IconName;
  name: string;
  /** Beside the name. */
  after?: ReactNode;
  mono?: boolean;
  tip?: string;
  open: boolean;
  onToggle: () => void;
  /** In place of the icon while the tab is choosing. */
  check?: Pick<CheckboxProps, "checked" | "mixed" | "disabled" | "onChange" | "label"> | null;
  /** A row of Progress has a handle, shown only while it can be dragged. */
  grip?: boolean;
  grab?: (event: PointerEvent<HTMLElement>) => void;
  /** Alt+↑ or Alt+↓ on the name. */
  onStep?: (by: -1 | 1, at: HTMLElement) => void;
  refBox?: Ref<HTMLDivElement>;
  files?: ReactNode;
  info: ReactNode;
  slides?: ReactNode;
  bar?: ReactNode;
  /** The places of the controls, empty ones included, so that the columns stay put. */
  ctl: ReactNode[];
  tone?: "running" | "idle" | "done";
  gone?: boolean;
};

/**
 * The one row of a run, a workbook, a worksheet and a slide. Columns: handle, icon, name, files, counts and words, slides,
 * bar, controls. A click anywhere but on a control opens it.
 */
export function RunRow(props: RunRowProps) {
  const { level, slide, name, open, check, grab, onStep, gone, tone } = props;
  const words = useWords();
  const click = (event: MouseEvent<HTMLElement>) => {
    const own = (event.target as Element).closest("button, input, label, a");
    if (!own || own.classList.contains("kit-run__name")) props.onToggle();
  };
  const keys = (event: KeyboardEvent<HTMLButtonElement>) => {
    if (!onStep || !event.altKey || (event.key !== "ArrowUp" && event.key !== "ArrowDown")) return;
    event.preventDefault();
    onStep(event.key === "ArrowUp" ? -1 : 1, event.currentTarget);
  };
  const number = slide == null ? null : words.runs.row.slide(formatNumber(slide));
  return (
    // biome-ignore lint/a11y/noStaticElementInteractions: the name is the button of the row for keys and screen readers.
    // biome-ignore lint/a11y/useKeyWithClickEvents: as above.
    <div
      ref={props.refBox}
      className={classNames("kit-run__head", tone && `is-${tone}`, gone && "is-deleting")}
      data-rankrow=""
      data-level={level}
      aria-busy={gone || undefined}
      onClick={click}
      onPointerDown={grab}
    >
      <span className="kit-run__lead">
        {slide !== undefined ? (
          number ? (
            <span className="kit-run__slide" role="img" aria-label={number} title={number}>
              {formatNumber(slide as number)}
            </span>
          ) : (
            <span className="kit-run__slide" />
          )
        ) : props.grip ? (
          <span className="kit-grip" aria-hidden="true" style={grab ? undefined : { visibility: "hidden" }}>
            ⠿
          </span>
        ) : null}
        {check ? (
          <span className="kit-run__icon">
            <Checkbox {...check} />
          </span>
        ) : (
          <span className="kit-run__icon" aria-hidden="true">
            <span className="kit-run__glyph">
              <Icon name={props.icon} size={level ? 18 : 20} />
            </span>
            <span className="kit-run__arrow">
              <Icon name="chevron-right" size={16} />
            </span>
          </span>
        )}
        <span className="kit-run__title">
          <button
            type="button"
            className={classNames("kit-run__name", props.mono && "mono")}
            aria-expanded={open}
            title={props.tip ? `${name}\n${props.tip}` : name}
            onKeyDown={keys}
          >
            {name}
          </button>
          {props.after}
        </span>
      </span>
      <span className="kit-run__files">{props.files}</span>
      <span className="kit-run__info">{props.info}</span>
      <span className="kit-run__slides">{props.slides}</span>
      {props.bar !== undefined ? <span className="kit-run__bar">{props.bar}</span> : null}
      {props.ctl.map((control, place) => (
        <span
          // biome-ignore lint/suspicious/noArrayIndexKey: the places never move.
          key={place}
          className="kit-run__ctl"
          style={check ? { visibility: "hidden" } : undefined}
        >
          {control}
        </span>
      ))}
    </div>
  );
}

export type InfoProps = {
  warns: number;
  errors?: number;
  /** A failure inside something that still goes on: it has its own mark after the status. */
  inside?: boolean;
  reason?: string | null;
  onJump: (level: "warn" | "block", back: boolean) => void;
  /** The status. */
  children: ReactNode;
};

/** Two fixed places of a row: the warnings, then the status. Errors are not counted: the status leads to them. */
export function Info({ warns, errors = 0, inside, reason, onJump, children }: InfoProps) {
  const { row } = useWords().runs;
  const toError = (className: string, label: string, content: ReactNode) => (
    <Why
      level="block"
      title={row.errorTitle}
      text={row.errorText}
      className={className}
      aria-label={label}
      onClick={(event) => onJump("block", event.shiftKey)}
    >
      {content}
    </Why>
  );
  return (
    <>
      <span>
        {warns ? (
          <Why
            level="warn"
            title={row.warningTitle}
            text={row.warningText}
            className="kit-jump kit-jump--warn"
            aria-label={row.toWarning(warns)}
            onClick={(event) => onJump("warn", event.shiftKey)}
          >
            <Icon name="warning" size={14} filled /> {formatCount(warns)}
          </Why>
        ) : null}
      </span>
      <span className="kit-run__text">
        {errors && !inside ? toError("kit-jump kit-jump--block", row.toFailed, children) : children}
        {inside
          ? toError(
              "kit-jump kit-jump--block kit-jump--inside",
              row.toError,
              <Icon name="error-circle" size={16} filled />,
            )
          : null}
        {reason ? (
          <span className="kit-run__reason" title={reason}>
            {reason}
          </span>
        ) : null}
      </span>
    </>
  );
}

/** A file of a row: its folder or its presentation. */
export function FileButton({
  icon,
  label,
  onClick,
  off,
}: {
  icon: IconName;
  label: string;
  onClick: () => void;
  off?: boolean;
}) {
  return (
    <IconButton size={28} label={label} aria-disabled={off || undefined} onClick={off ? undefined : onClick}>
      <Icon name={icon} size={16} />
    </IconButton>
  );
}

/** A control of a row: pause, resume, stop, delete. */
export function RowButton({
  icon,
  label,
  onClick,
  danger,
  off,
}: {
  icon: IconName;
  label: string;
  onClick: () => void;
  danger?: boolean;
  off?: boolean;
}) {
  return (
    <Button
      className={classNames("sg-btn--sm", danger && "kit-destroy")}
      aria-label={label}
      title={label}
      aria-disabled={off || undefined}
      onClick={off ? undefined : onClick}
    >
      <Icon name={icon} size={16} />
    </Button>
  );
}
