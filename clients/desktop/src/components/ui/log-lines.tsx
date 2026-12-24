import { type KeyboardEvent, memo, useEffect, useLayoutEffect, useRef, useState } from "react";
import { formatDateTime } from "@/lib/format";
import { classNames } from "./class-names";
import { Icon } from "./icon";
import { IconButton } from "./icon-button";
import { useFollowEnd } from "./use-follow-end";

export type LogEntry = {
  number: number;
  timestamp: string;
  level: string;
  text: string;
  /** Technical detail. */
  error?: string | null;
  /** Written above the line: the item went on again. */
  divider?: string;
  /** The divider says it all. */
  only?: boolean;
  /** Tells of an attempt that was given up. */
  old?: boolean;
};

const isWarning = ({ level }: LogEntry) => level === "Warning";
const isError = ({ level }: LogEntry) => level === "Error" || level === "Critical";

export const LogEntryLine = memo(function LogEntryLine({ entry, here }: { entry: LogEntry; here?: boolean }) {
  const old = entry.old && "is-old";
  return (
    <>
      {entry.divider ? <div className={classNames("kit-log__again", old)}>{entry.divider}</div> : null}
      {entry.only ? null : (
        <div
          data-line={entry.number}
          className={classNames(
            "kit-log__line",
            isWarning(entry) && "is-warn",
            isError(entry) && "is-error",
            old,
            here && "is-at",
          )}
        >
          <span className="kit-log__mark">
            {isWarning(entry) ? <Icon name="warning" size={13} filled /> : null}
            {isError(entry) ? <Icon name="error-circle" size={13} filled /> : null}
          </span>
          <span className="kit-log__time">{formatDateTime(entry.timestamp)}</span>
          <span className="kit-log__text">
            {entry.text}
            {entry.error ? <span className="kit-log__detail">{entry.error}</span> : null}
          </span>
        </div>
      )}
    </>
  );
});

export type LogLinesProps = {
  entries: LogEntry[];
  label: string;
  /** Shown while there is no line. */
  empty: string;
  height: number;
  /** Opens at the newest line. */
  startAtEnd?: boolean;
  /** The line to bring into view. Each new object does it once. */
  at?: { number: number } | null;
};

/** All lines of a log in a box that follows the newest one while it is at its end. */
export function LogLines({ entries, label, empty, height, startAtEnd = false, at }: LogLinesProps) {
  const box = useRef<HTMLDivElement>(null);
  const { onScroll, goTo } = useFollowEnd(box, startAtEnd);
  useLayoutEffect(() => {
    const line = at && box.current?.querySelector<HTMLElement>(`[data-line="${at.number}"]`);
    if (line) goTo(line.offsetTop - (height - line.offsetHeight) / 2);
  }, [at, height, goTo]);
  return (
    <div
      ref={box}
      className="kit-log__lines"
      style={{ height }}
      // biome-ignore lint/a11y/noNoninteractiveTabindex: a scrolling region must be reachable by keyboard
      tabIndex={0}
      role="log"
      aria-label={label}
      onKeyDown={selectAll}
      onScroll={onScroll}
    >
      {entries.length ? (
        <div className="kit-log__sheet">
          {entries.map((entry) => (
            <LogEntryLine key={entry.number} entry={entry} here={at?.number === entry.number} />
          ))}
        </div>
      ) : (
        <p className="kit-log__none">{empty}</p>
      )}
    </div>
  );
}

/** Ctrl+A takes this log, not the page. */
function selectAll(event: KeyboardEvent<HTMLElement>) {
  if (!(event.ctrlKey || event.metaKey) || event.key.toLowerCase() !== "a") return;
  event.preventDefault();
  getSelection()?.selectAllChildren(event.currentTarget);
}

export function CopyLog({ entries, label, doneLabel }: { entries: LogEntry[]; label: string; doneLabel: string }) {
  const [done, setDone] = useState(false);
  useEffect(() => {
    if (!done) return;
    const timer = setTimeout(() => setDone(false), 1500);
    return () => clearTimeout(timer);
  }, [done]);
  const copy = () =>
    navigator.clipboard.writeText(entries.map(asText).join("\n")).then(
      () => setDone(true),
      () => {}, // refused by the system: the button keeps its label
    );
  const now = done ? doneLabel : label;
  return (
    <IconButton size={26} label={now} title={now} onClick={copy}>
      <Icon name={done ? "checkmark" : "copy"} size={15} />
    </IconButton>
  );
}
const asText = ({ timestamp, level, text, error, divider, only }: LogEntry) =>
  [only ? "" : `${formatDateTime(timestamp)} [${level}] ${text}`, error ?? ""].reduce(
    (all, part) => (part ? `${all}${all ? "\n" : ""}${part}` : all),
    divider ? `--- ${divider} ---` : "",
  );
