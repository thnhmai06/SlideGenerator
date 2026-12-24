import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { DaemonClient } from "@/daemon/client";
import type { At, LogLine, Run } from "@/daemon/contract";
import { FakePipe } from "@/daemon/fake-pipe";
import { createMirror } from "@/daemon/mirror";
import { createRunLogs, presentFrom, type RunLog, rowsOf, withLines } from "./run-log";
import { keyOf } from "./runs";

const EMPTY: RunLog = { own: [], books: {}, sheets: {} };
const A = keyOf({ run: "R", workbook: "W", worksheet: "A" });
const B = keyOf({ run: "R", workbook: "W", worksheet: "B" });
const onRun: At = { run: "R", workbook: null, worksheet: null, row: null };
const onSheet = (worksheet: string, row: number | null = null): At => ({ run: "R", workbook: "W", worksheet, row });

let number = 0;
const line = (at: At, type: string, more: Partial<LogLine> & { slide?: number } = {}) => {
  const { slide, ...rest } = more;
  const content = { type, ...(slide ? { slide } : {}) } as LogLine["content"];
  const base = { number: ++number, timestamp: "2026-12-24T09:15:00Z", level: "Information", attempt: 1 } as const;
  return `${JSON.stringify({ ...base, at, content, message: "m", error: null, ...rest })}\n`;
};

test("withLines_sortsByLevel_andLeavesOutTechnicalLines", () => {
  const log = withLines(
    EMPTY,
    line(onRun, "Run.Started") +
      line({ ...onRun, workbook: "W" }, "Workbook.Opened") +
      line(onSheet("A"), "Worksheet.Started") +
      line(onSheet("A", 1), "Row.Done", { slide: 1 }) +
      line(onSheet("A", 1), "Picture.Placed", { level: "Debug" }) +
      '{"number":',
  );
  expect([log.own.length, log.books.W.length, log.sheets[A].own.length]).toEqual([1, 1, 1]);
  expect(log.sheets[A].rows.get(1)).toHaveLength(1);
});

test("withLines_changesOnlyWhatGotALine", () => {
  const before = withLines(EMPTY, line(onRun, "Run.Started") + line(onSheet("A"), "Worksheet.Started"));
  const after = withLines(before, line(onSheet("B"), "Worksheet.Started"));
  expect(after.own).toBe(before.own);
  expect(after.sheets[A]).toBe(before.sheets[A]);
  expect(before.sheets[B]).toBeUndefined();
});

test("rowsOf_countsOnlySlidesInTheFile_andPutsTheOneBeingMadeLast", () => {
  const done = (row: number, slide: number) => line(onSheet("A", row), "Row.Done", { slide });
  const first = withLines(EMPTY, done(5, 1) + done(6, 2) + done(7, 3));
  const rows = (log: RunLog, current: number, live?: number) =>
    rowsOf(log.sheets[A], { status: "Running", current }, live ? { row: live, stage: "None" } : undefined).map(
      (r) => r.row,
    );

  expect(rows(first, 2, 7)).toEqual([5, 6, 7]);
  expect(rows(first, 2)).toEqual([5, 6]);
  const over = withLines(first, line(onSheet("A"), "Worksheet.StartedOver") + done(5, 1));
  expect(rows(over, 3)).toEqual([5]);
});

test("presentFrom_startsAgainAfterAnError_notAfterAPause", () => {
  const present = (...parts: string[]) => presentFrom(withLines(EMPTY, parts.join("")).own);
  const failed = line(onRun, "Daemon.Failed", { level: "Error" });
  expect(present(line(onRun, "Run.Started"), line(onRun, "Run.Paused"), line(onRun, "Run.Resumed"))).toBe(0);
  expect(present(line(onRun, "Run.Started"), failed, line(onRun, "Run.Resumed", { attempt: 2 }))).toBe(2);
  expect(present(line(onRun, "Run.Started"), failed, line(onRun, "Worksheet.Read", { attempt: 2 }))).toBe(2);
});

beforeEach(() => {
  vi.useFakeTimers();
});
afterEach(() => {
  vi.useRealTimers();
});

/** A run whose log file is `file.text`. */
async function following() {
  const file = { text: line(onRun, "Run.Started") };
  const pipe = new FakePipe();
  const run = { name: "R", logPath: "/log", workbooks: [] } as unknown as Run;
  pipe.reply = (message) => (message === "run.list" ? { revision: 0, runs: [run] } : undefined);
  const client = new DaemonClient(pipe);
  const mirror = createMirror(client);
  const readLog = vi.fn(async (_: string, from: number) => {
    const start = from > file.text.length ? 0 : from;
    return { text: file.text.slice(start), end: file.text.length };
  });
  const logs = createRunLogs(client, mirror, { readLog });
  pipe.connect();
  await vi.advanceTimersByTimeAsync(0);
  const more = async (text: string) => {
    file.text += text;
    pipe.event("run.logged", { run: "R" });
    await vi.advanceTimersByTimeAsync(200);
  };
  return { file, pipe, logs, readLog, more };
}

test("watch_followsTheFile_readingOnlyWhatIsNew", async () => {
  const { logs, readLog, more, file } = await following();
  await more("");
  expect(readLog, "nobody looks").not.toHaveBeenCalled();

  const stop = logs.watch("R");
  await vi.advanceTimersByTimeAsync(0);
  const end = file.text.length;
  expect(logs.store.getState().logs.R.own).toHaveLength(1);

  readLog.mockClear();
  await more(line(onRun, "Run.Paused"));
  expect(readLog.mock.calls[0]).toEqual(["/log", end]);
  expect(logs.store.getState().logs.R.own).toHaveLength(2);

  stop();
  expect(logs.store.getState().logs).toEqual({});
});

test("watch_aNewFileOfTheSameName_startsAgain", async () => {
  const { logs, more, file } = await following();
  file.text += line(onRun, "Run.Paused") + line(onRun, "Run.Stopped");
  logs.watch("R");
  await vi.advanceTimersByTimeAsync(0);

  file.text = "";
  await more(line(onRun, "Run.Started"));

  expect(logs.store.getState().logs.R.own).toHaveLength(1);
});

test("live_holdsOnlyTheRowBeingMade", async () => {
  const { logs, pipe } = await following();
  const tell = (row: number, status: string) =>
    pipe.event("run.row.progressed", {
      run: "R",
      workbook: "W",
      worksheet: "A",
      row,
      slide: row,
      status,
      stage: "None",
    });
  tell(1, "Processing");
  tell(1, "Done");
  tell(2, "Processing");
  await vi.advanceTimersByTimeAsync(100);
  expect(logs.store.getState().live).toEqual({ [A]: { row: 2, stage: "None" } });
});
