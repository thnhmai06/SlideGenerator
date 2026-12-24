import { describe, expect, test } from "vitest";
import type { Run, Status, Worksheet } from "@/daemon/contract";
import { ageOf, bookMove, booksOf, findRuns, NO_FIND, runsOf, sharedError, sheetMove, stateOf } from "./runs";

const T = "2026-12-24T09:15:00Z";
type Of = Partial<Worksheet> & { name: string };
const sheet = (of: Of): Worksheet => ({
  source: of.name,
  presentation: `/out/${of.name}.pptx`,
  status: "Pending",
  order: null,
  current: 0,
  total: 32,
  warnings: 0,
  finished: null,
  error: null,
  ...of,
});
const run = (name: string, workbooks: Record<string, Of[]>, more: Partial<Run> = {}): Run => ({
  name,
  status: "Pending",
  order: null,
  created: T,
  finished: null,
  saveFolder: "/out",
  logPath: "/log",
  warnings: 0,
  ...more,
  workbooks: Object.entries(workbooks).map(([book, sheets]) => ({
    name: book,
    path: `/in/${book}`,
    status: "Pending",
    warnings: 0,
    worksheets: sheets.map(sheet),
  })),
});
const none = { whole: new Set<string>(), held: new Set<string>(), byMatch: true };

test("stateOf_failsOnlyOnceNothingCanGoOn", () => {
  const state = (...all: Status[]) => stateOf(all.map((status) => ({ status })));
  expect(state("Failed", "Paused")).toBe("Paused");
  expect(state("Complete", "Failed")).toBe("Failed");
  expect(state("Complete", "Cancelled")).toBe("Cancelled");
  expect(state("Complete")).toBe("Complete");
});

describe("order", () => {
  test("booksOf_whatHasEnded_goesLast_theMostRecentFirst", () => {
    const books = booksOf(
      run("R", {
        "A.xlsx": [{ name: "old", status: "Complete", finished: T }],
        "B.xlsx": [
          { name: "older", status: "Complete", finished: "2026-12-20T00:00:00Z" },
          { name: "newer", status: "Failed", finished: "2026-12-21T00:00:00Z" },
          { name: "waits", order: 2 },
        ],
        "C.xlsx": [{ name: "runs", order: 1 }],
      }),
    );
    expect(books.map((book) => [book.name, book.sheets.map((s) => s.name)])).toEqual([
      ["C.xlsx", ["runs"]],
      ["B.xlsx", ["waits", "newer", "older"]],
      ["A.xlsx", ["old"]],
    ]);
  });

  test("runsOf_aFailedRunIsAResult_unlessItIsHeld", () => {
    const all = [
      run("second", {}, { order: 2 }),
      run("failed", {}, { status: "Failed", finished: T }),
      run("first", {}, { order: 1 }),
    ];
    const names = (held: string[]) => {
      const { progress, results } = runsOf(all, new Set(held));
      return [progress, results].map((some) => some.map((r) => r.name));
    };
    expect(names([])).toEqual([["first", "second"], ["failed"]]);
    expect(names(["failed"])).toEqual([["first", "second", "failed"], []]);
  });

  const mixed = run("R", {
    A: [
      { name: "a1", order: 1 },
      { name: "a2", order: 3 },
      { name: "done", status: "Complete" },
    ],
    B: [{ name: "b1", order: 2 }],
    C: [{ name: "c1", order: 4 }],
  });

  test("bookMove_takesAllThatWait_andNothingThatEnded", () => {
    expect(bookMove(mixed, "A", "C")).toEqual({
      worksheets: [
        { workbook: "A", worksheet: "a1" },
        { workbook: "A", worksheet: "a2" },
      ],
      before: { workbook: "C", worksheet: "c1" },
    });
    expect(bookMove(mixed, "B", null).before).toBeNull();
  });

  test("sheetMove_lastInItsWorkbook_staysBeforeTheOthers", () => {
    const a1 = { workbook: "A", worksheet: "a1" };
    expect(sheetMove(mixed, a1, null)).toEqual({ worksheets: [a1], before: { workbook: "C", worksheet: "c1" } });
    expect(sheetMove(mixed, { workbook: "A", worksheet: "a2" }, "a1").before).toEqual(a1);
    expect(sheetMove(mixed, { workbook: "C", worksheet: "c1" }, null).before).toBeNull();
  });
});

describe("finding", () => {
  const runs = [
    run("Bảng điểm", { "DiemHK2.xlsx": [{ name: "Lop10A", status: "Running" }, { name: "Lop10B" }] }),
    run("Thẻ học sinh", { "The.xlsx": [{ name: "Lop10A" }] }),
  ];
  const found = (typed: string, states: Status[] = [], more: Partial<typeof none> = {}) => {
    const { matching, sheets, partly, runs: listed } = findRuns(runs, { typed, states }, { ...none, ...more });
    return { matching: [...matching], sheets: sheets.size, partly: [...partly], first: listed[0].name };
  };

  test("findRuns_nothingAsked_showsAll", () => {
    expect(findRuns(runs, NO_FIND, none).sheets.size).toBe(3);
  });

  test("findRuns_aNameThatMatches_showsTheWholeRunFirst", () => {
    expect(found("the hoc")).toMatchObject({
      matching: ["Thẻ học sinh"],
      sheets: 1,
      partly: [],
      first: "Thẻ học sinh",
    });
  });

  test("findRuns_aWorksheetThatMatches_showsOnlyThat_unlessTheRunIsWanted", () => {
    expect(found("lop10b")).toMatchObject({ matching: ["Bảng điểm"], sheets: 1, partly: ["Bảng điểm"] });
    expect(found("lop10b", [], { whole: new Set(["Bảng điểm"]) })).toMatchObject({ sheets: 2, partly: [] });
  });

  test("findRuns_aState_countsTheWorksheetsInIt", () => {
    expect(found("", ["Running"])).toMatchObject({ matching: ["Bảng điểm"], sheets: 1 });
    expect(found("", ["Running"], { held: new Set(["Thẻ học sinh"]) }).matching).toHaveLength(2);
  });
});

test("sharedError_onlyWhenAllFailedForTheSameReason", () => {
  const locked = { type: "Workbook.Locked", message: "m", path: "/a" } as const;
  const failed = (path: string) => sheet({ name: path, status: "Failed", error: { ...locked, path } });
  expect(sharedError([failed("/a"), failed("/a"), sheet({ name: "x" })])).toEqual(locked);
  expect(sharedError([failed("/a"), failed("/b")])).toBeNull();
});

test("ageOf_theNearerTheFiner", () => {
  const now = new Date(2026, 11, 24, 0, 30); // a Thursday
  const age = (month: number, day: number, year = 2026) => ageOf(new Date(year, month - 1, day, 23).toISOString(), now);
  expect([age(12, 24), age(12, 23), age(12, 21), age(12, 20), age(12, 13), age(11, 30)]).toEqual([
    "today",
    "yesterday",
    "thisWeek",
    "lastWeek",
    "thisMonth",
    "lastMonth",
  ]);
  expect([age(3, 1), age(12, 31, 2025), age(1, 1, 2024)]).toEqual(["thisYear", "lastYear", "older"]);
});
