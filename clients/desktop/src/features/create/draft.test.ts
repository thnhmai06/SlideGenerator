import { describe, expect, test } from "vitest";
import type { SlideSummary } from "@/daemon/contract";
import {
  type Book,
  columnsOf,
  copyRules,
  countRows,
  DEFAULT_CROPS,
  type Filter,
  fitRules,
  headerIssues,
  isValid,
  lacksAll,
  lacksSome,
  newBook,
  rowRange,
  type Sheet,
  type TemplateFile,
  withChoices,
  withTemplate,
} from "./draft";

const sheet = (name: string, headers: string[], more: Partial<Sheet> = {}): Sheet => ({
  name,
  rows: 32,
  headers,
  included: true,
  filter: { kind: "all" },
  ...more,
});
const slide = (placeholders: string[], shapes: string[] = [], notePlaceholders: string[] = []): SlideSummary => ({
  slide: 1,
  width: 1280,
  height: 720,
  placeholders,
  notePlaceholders,
  shapes: shapes.map((name) => ({ name, x: 0, y: 0, width: 10, height: 10 })),
});
const file = (...slides: SlideSummary[]): TemplateFile => ({ slides, problem: null, modified: 1 });
const book = (more: Partial<Book> = {}): Book => ({ ...newBook("a", "/d/DiemHK2.xlsx"), reading: false, ...more });
const picture = (shape: string, columns: string[] = ["Ảnh"]) => ({
  shape,
  columns,
  crops: DEFAULT_CROPS,
  fallback: "",
});

describe("rows", () => {
  const range = (filter: Filter, rows = 32) => rowRange(sheet("A", [], { rows, filter }));

  test("range_isCutAtTheLastRow", () => {
    expect(range({ kind: "range", from: 30, to: 99 })).toEqual([30, 32]);
    expect(countRows(sheet("A", [], { filter: { kind: "range", from: 40, to: 50 } }))).toBe(0);
  });

  test("part_dividesAsTheDaemonDoes", () => {
    const parts = [1, 2, 3].map((part) => range({ kind: "part", part, parts: 3 }));
    expect(parts).toEqual([
      [1, 10],
      [11, 21],
      [22, 32],
    ]);
  });

  test("isValid_refusesWhatTheDaemonWould", () => {
    const bad: Filter[] = [
      { kind: "range", from: 5, to: 4 },
      { kind: "range", from: 0, to: 4 },
      { kind: "range", from: null, to: 4 },
      { kind: "range", from: 1, to: 2 ** 31 },
      { kind: "part", part: 3, parts: 2 },
      { kind: "part", part: 1.5, parts: 2 },
    ];
    expect(bad.filter(isValid)).toEqual([]);
  });

  test("withChoices_keepsWhatWasChosen_andTakesNewOnesOnlyWhenAllWereIn", () => {
    const before = [sheet("A", ["x"], { filter: { kind: "part", part: 1, parts: 2 } }), sheet("B", ["x"])];
    const read = ["A", "B", "C"].map((name) => ({ name, rows: 5, headers: ["y"] }));

    expect(withChoices(before, read).map((s) => [s.filter.kind, s.included, s.rows])).toEqual([
      ["part", true, 5],
      ["all", true, 5],
      ["all", true, 5],
    ]);
    const without = [before[0], { ...before[1], included: false }];
    expect(withChoices(without, read).map((s) => s.included)).toEqual([true, false, false]);
  });
});

describe("columns", () => {
  test("columnsOf_theWorksheetsInUse_namesEachOnceWithoutCase", () => {
    const sheets = [
      sheet("A", [" Họ tên ", "", "Ảnh"]),
      sheet("B", ["HỌ TÊN", "Lớp"]),
      sheet("C", ["X"], { included: false }),
    ];
    expect(columnsOf(sheets)).toEqual(["Họ tên", "Ảnh", "Lớp"]);
  });

  test("lacksSome_aRuleFedByAnotherWorksheet_isToldAtTheWorksheetOnly", () => {
    const rule = { placeholder: "v", columns: ["Lớp"] };
    const with2 = book({ sheets: [sheet("A", ["Họ tên"]), sheet("B", ["lớp"])], texts: [rule] });
    expect(with2.sheets.map((s) => lacksSome(with2, s))).toEqual([true, false]);
    expect(lacksAll(with2, rule)).toBe(false);

    const with1 = book({ sheets: [sheet("A", ["Họ tên"])], texts: [rule] });
    expect(lacksSome(with1, with1.sheets[0])).toBe(false);
    expect(lacksAll(with1, rule)).toBe(true);
  });

  test("headerIssues_onlyWhatMattersToTheRun", () => {
    const issues = (headers: string[], more: Partial<Book> = {}) => {
      const only = book({ sheets: [sheet("A", headers)], texts: [{ placeholder: "v", columns: ["Tên"] }], ...more });
      return headerIssues(only, only.sheets[0]).map((issue) => issue.type);
    };
    expect(issues(["Tên", "Lớp", "Lớp"])).toEqual([]);
    expect(issues(["Tên", "tên "])).toEqual(["twice"]);
    expect(issues(["Tên", "", ""])).toEqual(["nameless"]);
    expect(issues(["Tên;Lớp"], { path: "/d/a.csv" })).toEqual(["oneColumn"]);
  });
});

describe("rules", () => {
  const start = book({
    sheets: [sheet("A", ["Tên", "Ảnh"])],
    template: {
      path: "/t.pptx",
      slide: 1,
      file: file(slide(["HoTen"], ["Chân dung"], ["GhiChu"]), slide(["Lop"], ["Logo"])),
    },
  });
  const onSlide = (from: Book, number: number) =>
    fitRules({ ...from, template: from.template && { ...from.template, slide: number } }, "pick");

  test("fitRules_anotherSlideAndBack_bringsTheRulesBack", () => {
    const set = {
      ...fitRules(start, "pick"),
      texts: [{ placeholder: "HoTen", columns: ["Tên"] }],
      images: [picture("Chân dung")],
    };

    const away = onSlide(set, 2);
    expect(away.texts).toEqual([{ placeholder: "Lop", columns: [] }]);
    expect(away.images).toEqual([]);

    const back = onSlide(away, 1);
    expect(back.texts).toEqual([
      { placeholder: "HoTen", columns: ["Tên"] },
      { placeholder: "GhiChu", columns: [], note: true },
    ]);
    expect(back.images).toEqual([picture("Chân dung")]);
  });

  test("fitRules_theTemplateLostAPlace_keepsTheRuleInUseInSight", () => {
    const set = {
      ...start,
      texts: [
        { placeholder: "HoTen", columns: ["Tên"] },
        { placeholder: "Cu", columns: [] },
      ],
      images: [picture("Chân dung")],
      template: { path: "/t.pptx", slide: 1, file: file(slide(["Ten"], ["Ảnh thẻ"])) },
    };

    const next = fitRules(set, "file");

    expect(next.texts).toEqual([
      { placeholder: "Ten", columns: [] },
      { placeholder: "HoTen", columns: ["Tên"], gone: true },
    ]);
    expect(next.images).toEqual([{ ...picture("Chân dung"), gone: true }]);
    expect(fitRules(next, "file").images, "read once more").toHaveLength(1);
    expect(fitRules(next, "pick").images, "until another slide is chosen").toEqual([]);
  });

  test("withTemplate_another_dropsPictureRules_butNotAfterATypo", () => {
    const set = { ...start, images: [picture("Chân dung")] };
    const other = file(slide(["HoTen"], ["Chân dung"]));

    expect(withTemplate(set, "/other.pptx", other).images).toEqual([]);
    const typo = withTemplate({ ...set, template: { path: "/x.pptx", slide: 1, file: null } }, "/other.pptx", other);
    expect(typo.images).toEqual([picture("Chân dung")]);
  });

  test("copyRules_leavesOutTheColumnsTheOtherDoesNotHave", () => {
    const from = {
      ...start,
      fillNotes: true,
      texts: [{ placeholder: "HoTen", columns: ["Tên", "Biệt danh"] }],
      images: [picture("Chân dung", ["Ảnh"])],
    };
    const to = book({ sheets: [sheet("Z", ["TÊN"])], images: [picture("Khác", ["TÊN"])] });

    const copied = copyRules(from, to);

    expect(copied.texts[0]).toEqual({ placeholder: "HoTen", columns: ["TÊN"] });
    expect(copied.images, "nothing is left to fill it").toEqual([]);
    expect([copied.fillNotes, copied.sheets]).toEqual([true, to.sheets]);
  });
});
