import { createStore, type StoreApi } from "zustand/vanilla";
import type { DaemonClient } from "@/daemon/client";
import type { At, Events, LogLine, Name } from "@/daemon/contract";
import type { Mirror } from "@/daemon/mirror";
import { en } from "@/i18n/en";
import type { Files } from "@/platform/platform";
import { keyOf } from "./runs";

/** A line without its place, which the log it is in says. `message` is kept only for a content that has no words. */
export type Line = Omit<LogLine, "at" | "message"> & { message?: string };

export type SheetLog = {
  own: Line[];
  /** The lines of each row. The map is changed in place: the object around it is new when it was. */
  rows: Map<number, Line[]>;
  /** The slide of every row that is made. */
  slides: Map<number, number>;
};
export type RunLog = { own: Line[]; books: Record<Name, Line[]>; sheets: Record<string, SheetLog> };
/** The row a worksheet is making. */
export type Live = { row: number; stage: Events["run.row.progressed"]["stage"] };

export type LogState = {
  /** The logs that are open somewhere. */
  logs: Record<Name, RunLog>;
  live: Record<string, Live>;
};

const READ_DELAY = 100;
const LIVE_DELAY = 100;
const SHOWN = new Set(["Information", "Warning", "Error", "Critical"]);
/** What needs no sentence of the daemon. Every language has the same. */
const WORDS = { ...en.log.lines, ...en.problems.short };
const EMPTY: RunLog = { own: [], books: {}, sheets: {} };

export const isWarning = (line: Line) => line.level === "Warning";
export const isError = (line: Line) => line.level === "Error" || line.level === "Critical";

export type RunLogs = ReturnType<typeof createRunLogs>;

/** Follows the log files of the runs that are being looked at. An event only says that there is more to read. */
export function createRunLogs(client: DaemonClient, mirror: StoreApi<Mirror>, files: Pick<Files, "readLog">) {
  const store = createStore<LogState>(() => ({ logs: {}, live: {} }));
  const watched = new Map<Name, Follower>();

  client.on("run.logged", ({ run }) => watched.get(run)?.later());
  client.onConnection((connected) => {
    if (connected) for (const follower of watched.values()) follower.later();
  });

  // Rows pass by the dozen each second; only where a worksheet is now matters.
  let live: Record<string, Live> | null = null;
  client.on("run.row.progressed", (body) => {
    if (!live) {
      live = { ...store.getState().live };
      setTimeout(() => {
        store.setState({ live: live ?? {} });
        live = null;
      }, LIVE_DELAY);
    }
    const key = keyOf(body);
    if (body.status === "Processing") live[key] = { row: body.row, stage: body.stage };
    else delete live[key];
  });

  class Follower {
    watchers = 0;
    private end = 0;
    private log = EMPTY;
    private timer: ReturnType<typeof setTimeout> | undefined;
    private reading = false;
    private again = false;

    constructor(readonly run: Name) {}

    later(): void {
      this.timer ??= setTimeout(() => {
        this.timer = undefined;
        void this.read();
      }, READ_DELAY);
    }

    async read(): Promise<void> {
      if (this.reading) {
        this.again = true;
        return;
      }
      this.reading = true;
      try {
        do {
          this.again = false;
          await this.readOn();
        } while (this.again);
      } catch {
        // The run was deleted, or its folder is away. The next event tries again.
      } finally {
        this.reading = false;
      }
      if (watched.get(this.run) === this) show(this.run, this.log);
    }

    private async readOn(): Promise<void> {
      const path = mirror.getState().runs?.find((run) => run.name === this.run)?.logPath;
      if (!path) return;
      for (;;) {
        const { text, end } = await files.readLog(path, this.end);
        // Closed meanwhile.
        if (watched.get(this.run) !== this) return;
        // A new file under the same name.
        if (end < this.end) this.log = EMPTY;
        if (end === this.end) return;
        this.end = end;
        this.log = withLines(this.log, text);
        show(this.run, this.log);
      }
    }

    stop(): void {
      clearTimeout(this.timer);
    }
  }

  const show = (run: Name, log: RunLog) => {
    if (store.getState().logs[run] !== log) store.setState(({ logs }) => ({ logs: { ...logs, [run]: log } }));
  };

  return {
    store,
    /** Reads the log of a run and follows it until the returned function is called. */
    watch(run: Name): () => void {
      let follower = watched.get(run);
      if (!follower) {
        follower = new Follower(run);
        watched.set(run, follower);
        void follower.read();
      }
      follower.watchers++;
      const mine = follower;
      return () => {
        if (--mine.watchers) return;
        mine.stop();
        watched.delete(run);
        // The log of a large run takes a lot of memory.
        store.setState(({ logs: { [run]: _, ...logs } }) => ({ logs }));
      };
    },
  };
}

/** `log` with the lines of `text`. What gets no line stays the same object. */
export function withLines(log: RunLog, text: string): RunLog {
  const next: RunLog = { ...log, books: { ...log.books }, sheets: { ...log.sheets } };
  const fresh = new Set<unknown>();
  /** The list to add to: a copy, made once. */
  const open = <T extends object>(list: T, copy: (list: T) => T, keep: (list: T) => void): T => {
    if (fresh.has(list)) return list;
    const mine = copy(list);
    fresh.add(mine);
    keep(mine);
    return mine;
  };
  const lines = (list: Line[], keep: (list: Line[]) => void) => open(list, (old) => [...old], keep);

  for (const raw of text.split("\n")) {
    const parsed = raw && parse(raw);
    if (!parsed) continue;
    const { at, line } = parsed;
    if (at.workbook === null)
      lines(next.own, (list) => {
        next.own = list;
      }).push(line);
    else if (at.worksheet === null) {
      const book = at.workbook;
      lines(next.books[book] ?? [], (list) => {
        next.books[book] = list;
      }).push(line);
    } else {
      const key = keyOf({ run: at.run, workbook: at.workbook, worksheet: at.worksheet });
      const old = next.sheets[key] ?? { own: [], rows: new Map(), slides: new Map() };
      const sheet = open(
        old,
        (it) => ({ ...it }),
        (it) => {
          next.sheets[key] = it;
        },
      );
      if (at.row === null) {
        lines(sheet.own, (list) => {
          sheet.own = list;
        }).push(line);
        if (line.content?.type === "Worksheet.StartedOver") sheet.slides.clear();
      } else {
        const { row } = at;
        lines(sheet.rows.get(row) ?? [], (list) => void sheet.rows.set(row, list)).push(line);
        if (line.content?.type === "Row.Done") sheet.slides.set(row, line.content.slide);
      }
    }
  }
  return next;
}

function parse(raw: string): { at: At; line: Line } | null {
  let whole: LogLine;
  try {
    whole = JSON.parse(raw);
  } catch {
    return null; // cut off by a crash
  }
  const { at, message, ...line } = whole;
  if (!SHOWN.has(line.level)) return null;
  return { at, line: line.content && line.content.type in WORDS ? line : { ...line, message } };
}
// #region Rows of a worksheet

export type Row = { row: number; slide: number | null; lines: Line[]; live: Live | null };
const NO_LINES: Line[] = [];

/** The rows with a slide in the file, by slide, and at the end the one being made. */
export function rowsOf(log: SheetLog | undefined, sheet: { status: string; current: number }, live?: Live): Row[] {
  const rows: Row[] = [];
  if (log) {
    for (const [row, slide] of log.slides) {
      // A slide past those in the file was lost, whatever older lines say.
      if (slide <= sheet.current) rows.push({ row, slide, lines: log.rows.get(row) ?? NO_LINES, live: null });
    }
    rows.sort((a, b) => (a.slide as number) - (b.slide as number));
  }
  if (sheet.status === "Running" && live && !rows.some(({ row }) => row === live.row)) {
    rows.push({ row: live.row, slide: null, lines: log?.rows.get(live.row) ?? NO_LINES, live });
  }
  return rows;
}

// #endregion

// #region The present of a log

/** Whether the item was set going again with this line, and the line itself does not say so. */
export const isNewAttempt = (lines: Line[], index: number) =>
  index > 0 && !isResumed(lines[index]) && lines[index].attempt > lines[index - 1].attempt;
export const isResumed = (line: Line) =>
  line.content?.type === "Run.Resumed" || line.content?.type === "Worksheet.Resumed";

/**
 * Where the present begins: at the last time the item went on after an error. What is above was given up, so it is dimmed
 * and not counted. Going on after a pause changes nothing.
 */
export function presentFrom(lines: Line[]): number {
  let from = 0;
  let failed = false;
  lines.forEach((line, index) => {
    if (isError(line)) failed = true;
    else if (failed && (isResumed(line) || isNewAttempt(lines, index))) {
      from = index;
      failed = false;
    }
  });
  return from;
}

/** The number of the line that says the worksheet began again at slide 1, or 0. Warnings before it are of lost slides. */
export const startedOver = (own: Line[]) =>
  own.findLast((line) => line.content?.type === "Worksheet.StartedOver")?.number ?? 0;

// #endregion
