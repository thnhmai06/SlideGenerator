import { type MouseEvent, useLayoutEffect, useMemo, useRef } from "react";
import { classNames } from "@/components/ui/class-names";
import { Icon } from "@/components/ui/icon";
import { CopyLog, type LogEntry, LogEntryLine, LogLines } from "@/components/ui/log-lines";
import { EASING, isStill } from "@/components/ui/motion";
import { Why } from "@/components/ui/why";
import type { Words } from "@/i18n/en";
import { logText } from "@/i18n/log-text";
import { formatCount, formatDateTime } from "@/lib/format";
import { useWords } from "@/services/services";
import { isError, isNewAttempt, isResumed, isWarning, type Line, presentFrom } from "./run-log";
import { useRuns, useRunsView } from "./runs-view";

export type LogBoxProps = {
  /** The key of what the log belongs to, unique among all logs. */
  id: string;
  lines: Line[];
  /** Named for a screen reader. */
  name: string;
  /** The file name of the workbook, for the lines of one. */
  workbook?: string;
  /** Lines can still come. */
  live: boolean;
  /** How many lines are in sight when all are shown. */
  rows: number;
  /** Shows the newest lines only, until it is pressed. */
  compact?: boolean;
};

const LINE = 20;
const PREVIEW = 3;

/** The log of a run, a workbook, a worksheet or a row. Only the reader opens and folds it, so a new line never moves the page. */
export function LogBox({ id, lines, name, workbook, live, rows, compact = false }: LogBoxProps) {
  const words = useWords();
  const text = words.log.box;
  const view = useRunsView();
  const opened = useRuns((now) => now.fullLogs.has(id));
  const at = useRuns((now) => (now.line?.log === id ? now.line : null));
  const empty = compact && !lines.length;
  const full = !compact || (!empty && opened);

  const from = useMemo(() => presentFrom(lines), [lines]);
  const start = full ? 0 : Math.max(0, lines.length - PREVIEW);
  const entries = useMemo(() => toEntries(words, lines, from, start, workbook), [words, lines, from, start, workbook]);
  const [warnings, errors] = useMemo(() => {
    const now = lines.slice(from);
    return [now.filter(isWarning), now.filter(isError)];
  }, [lines, from]);

  // It rolls between its two heights, and the focus stays on what folds or opens it.
  const root = useRef<HTMLDivElement>(null);
  const last = useRef<{ full: boolean; empty: boolean; height: number } | null>(null);
  const pressed = useRef(false);
  useLayoutEffect(() => {
    const box = root.current;
    const was = last.current;
    if (!box || (was?.full === full && was.empty === empty)) return;
    last.current = { full, empty, height: box.offsetHeight };
    if (!was) return;
    if (!isStill()) {
      const heights = [{ height: `${was.height}px` }, { height: `${box.offsetHeight}px` }];
      box.animate(heights, { duration: 200, easing: EASING });
    }
    if (!pressed.current) return;
    pressed.current = false;
    box.querySelector<HTMLElement>(".kit-log__fold")?.focus({ preventScroll: true });
    if (!full) box.scrollIntoView({ block: "nearest" });
  }, [full, empty]);
  const toggle = () => {
    pressed.current = true;
    view.toggleLog(id);
  };

  /** To the next one in this log, after the last back to the first; with Shift the other way. */
  const step = (list: Line[], event: MouseEvent) => {
    const now = at ? list.findIndex((line) => line.number === at.number) : -1;
    const next = event.shiftKey ? (now > 0 ? now : list.length) - 1 : (now + 1) % list.length;
    view.goToLine(id, list[next].number);
  };
  const count = (list: Line[], level: "warn" | "block") => {
    if (!list.length) return null;
    const look = `kit-jump kit-jump--${level}`;
    const body = (
      <>
        <Icon name={level === "warn" ? "warning" : "error-circle"} size={14} filled /> {formatCount(list.length)}
      </>
    );
    const label = text.count[level](list.length);
    return full ? (
      <Why
        level={level}
        title={text.level[level]}
        text={text.jump[level]}
        aria-label={text.goTo(label)}
        className={look}
        onClick={(event: MouseEvent) => step(list, event)}
      >
        {body}
      </Why>
    ) : (
      <span className={look} role="img" aria-label={label}>
        {body}
      </span>
    );
  };

  return (
    // biome-ignore lint/a11y/noStaticElementInteractions: the button inside does the same
    // biome-ignore lint/a11y/useKeyWithClickEvents: the button inside does the same
    <div
      ref={root}
      className={classNames("kit-log kit-run__log", full ? "is-full" : empty ? "is-empty" : "is-preview")}
      data-log={id}
      onClick={full || empty ? undefined : toggle}
    >
      <div className="kit-log__head">
        <span className="kit-log__title">{text.title}</span>
        {empty ? <span className="kit-log__none">{text.none}</span> : null}
        {count(warnings, "warn")}
        {count(errors, "block")}
        {full && lines.length ? <CopyLog entries={entries} label={text.copy} doneLabel={text.copied} /> : null}
      </div>
      {empty ? null : full ? (
        <LogLines
          entries={entries}
          label={text.of(name)}
          empty={text.none}
          height={rows * LINE + 24}
          startAtEnd={live || from > 0}
          at={at}
        />
      ) : (
        <div className="kit-log__peek">
          <div>
            {entries.map((entry) => (
              <LogEntryLine key={entry.number} entry={entry} />
            ))}
          </div>
          <button type="button" className="kit-log__fold" aria-expanded="false" aria-label={text.expandOf(name)}>
            <Icon name="chevron-down" size={12} /> {text.expand}
          </button>
        </div>
      )}
      {full && compact ? (
        <button
          type="button"
          className="kit-log__fold"
          aria-expanded="true"
          aria-label={text.foldOf(name)}
          onClick={toggle}
        >
          <Icon name="chevron-up" size={12} /> {text.fold}
        </button>
      ) : null}
    </div>
  );
}

function toEntries(words: Words, lines: Line[], from: number, start: number, workbook?: string): LogEntry[] {
  return lines.slice(start).map((line, step) => {
    const index = start + step;
    const only = isResumed(line);
    // The preview has room for three lines, so a new attempt gets its divider only where all are shown.
    const divided = only || (start === 0 && isNewAttempt(lines, index));
    return {
      number: line.number,
      timestamp: line.timestamp,
      level: line.level,
      text: logText(words, line, workbook),
      error: line.error,
      old: index < from,
      ...(divided ? { divider: words.log.again(formatDateTime(line.timestamp)), only } : {}),
    };
  });
}
