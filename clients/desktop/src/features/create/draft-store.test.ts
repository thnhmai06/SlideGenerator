import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { DaemonClient } from "@/daemon/client";
import type { CompiledWorksheet, GenerationRequest, Problem, WorkbookFile } from "@/daemon/contract";
import { FakePipe } from "@/daemon/fake-pipe";
import { createMirror } from "@/daemon/mirror";
import type { Files } from "@/platform/platform";
import { isLocked } from "./draft";
import { createDraftStore, totals } from "./draft-store";

const HOLD = undefined;
const BOOK = "/d/DiemHK2.xlsx";
const TEMPLATE = "/t/the.pptx";
const summary = { sheets: [{ name: "Lop10A", rows: 32, headers: ["Tên"] }] };
const template = {
  slides: [{ slide: 1, width: 10, height: 10, placeholders: ["HoTen"], notePlaceholders: [], shapes: [] }],
};

let pipe: FakePipe;
let replies: Record<string, (body: never) => unknown>;
let onDisk: Record<string, number>;
let stored: Map<string, string>;

beforeEach(() => {
  vi.useFakeTimers();
  vi.stubGlobal("window", new EventTarget());
  stored = new Map();
  onDisk = { [BOOK]: 1, [TEMPLATE]: 1 };
  replies = {
    "run.list": () => ({ revision: 0, runs: [] }),
    "document.workbook.summarize": () => summary,
    "document.template.summarize": () => template,
    "generation.compile": (request: GenerationRequest) => ({ problems: [], worksheets: compiled(request) }),
    "generation.run": ({ name }: GenerationRequest) => ({ run: name }),
  };
});
afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

function compiled(request: GenerationRequest, more: Partial<CompiledWorksheet> = {}): CompiledWorksheet[] {
  return request.recipe.mappings.flatMap(({ sources }) =>
    sources.map(({ worksheet }) => ({
      workbook: "DiemHK2",
      worksheet,
      presentation: `/s/DiemHK2/${worksheet}.pptx`,
      rows: 32,
      problems: [],
      warnings: [],
      ...more,
    })),
  );
}

function open() {
  pipe = new FakePipe();
  pipe.reply = (message, body) => replies[message]?.(body as never) ?? HOLD;
  const client = new DaemonClient(pipe);
  const mirror = createMirror(client);
  const files = { modified: async (paths: string[]) => paths.map((path) => onDisk[path] ?? null) } as Files;
  const storage = {
    getItem: (key: string) => stored.get(key) ?? null,
    setItem: (key: string, value: string) => void stored.set(key, value),
  } as Storage;
  return createDraftStore({
    client,
    mirror,
    files,
    storage,
    machine: { os: "linux", tray: true },
  });
}
const settle = () => vi.advanceTimersByTimeAsync(1000);
const books = (draft: ReturnType<typeof open>) => draft.store.getState().draft.books;
const sent = (message: string) => pipe.sent.filter(({ params }) => params[0] === message);
/** The daemon refuses the request that it gets next. */
const refuse = (message: string, problem: Partial<Problem>) => {
  replies[message] = () => {
    const index = pipe.sent.length - 1;
    queueMicrotask(() => pipe.refuse(index, { message: "m", ...problem }));
    return HOLD;
  };
};

/** One workbook with a template and a rule: what a run needs. */
async function ready() {
  const draft = open();
  pipe.connect();
  draft.change((now) => ({ ...now, saveFolder: "/s" }));
  draft.addBooks([BOOK]);
  const [{ id }] = books(draft);
  await settle();
  draft.setTemplate(id, TEMPLATE);
  await settle();
  draft.changeBook(id, (book) => ({ ...book, texts: [{ placeholder: "HoTen", columns: ["Tên"] }] }));
  await settle();
  return { draft, id };
}

test("saveFolder_startsEmpty_andNothingIsAskedOrStartedWithoutOne", async () => {
  expect(open().store.getState().draft.saveFolder).toBe("");
  const { draft } = await ready();
  const asked = sent("generation.compile").length;

  draft.change((now) => ({ ...now, saveFolder: "" }));
  await settle();

  expect(await draft.start(async () => true)).toBeNull();
  expect(sent("generation.compile")).toHaveLength(asked);
  expect(sent("generation.run")).toHaveLength(0);
});

test("addBooks_beforeTheDaemonAnswers_readsOnceConnected", async () => {
  const draft = open();
  draft.addBooks([BOOK]);
  await settle();
  expect(books(draft)[0].reading).toBe(true);

  pipe.connect();
  await settle();

  expect(books(draft)[0]).toMatchObject({
    reading: false,
    problem: null,
    sheets: [{ name: "Lop10A", included: true }],
  });
});

test("addBooks_twiceOrAnotherKind_isTold", () => {
  const draft = open();
  expect(draft.addBooks([BOOK, BOOK, "/d/note.txt"])).toEqual({ known: 1, wrong: ["/d/note.txt"] });
  expect(books(draft)).toHaveLength(1);
});

test("readBook_theConnectionBreaks_readsAgainInsteadOfFailing", async () => {
  replies["document.workbook.summarize"] = () => HOLD;
  const draft = open();
  pipe.connect();
  draft.addBooks([BOOK]);
  await settle();
  pipe.disconnect();
  await settle();
  expect(books(draft)[0]).toMatchObject({ reading: true, problem: null });

  replies["document.workbook.summarize"] = () => summary;
  pipe.connect();
  await settle();
  expect(books(draft)[0].reading).toBe(false);
});

test("unlock_theRightPassword_opensTheFile_andIsNeverStored", async () => {
  const draft = open();
  pipe.connect();
  const encrypted = ({ password }: WorkbookFile) => {
    if (password === "secret-7") return summary;
    const index = pipe.sent.length - 1;
    const type = password ? "Workbook.WrongPassword" : "Workbook.PasswordRequired";
    queueMicrotask(() => pipe.refuse(index, { type, message: "m", path: BOOK }));
    return HOLD;
  };
  replies["document.workbook.summarize"] = encrypted;
  draft.addBooks([BOOK]);
  await settle();
  const [{ id }] = books(draft);
  expect(isLocked(books(draft)[0])).toBe(true);

  const wrong = draft.unlock(id, "nope");
  await settle();
  expect(await wrong).toBe(false);
  const right = draft.unlock(id, "secret-7");
  await settle();
  expect(await right).toBe(true);
  expect([...stored.values()].join()).not.toContain("secret-7");
});

test("compile_anEdit_asksOnceItIsQuiet_andNotAgainForTheSame", async () => {
  const { draft, id } = await ready();
  const before = sent("generation.compile").length;

  for (const to of [5, 6, 7]) {
    draft.changeBook(id, (book) => ({
      ...book,
      sheets: book.sheets.map((sheet) => ({ ...sheet, filter: { kind: "range", from: 1, to } })),
    }));
  }
  draft.change((now) => ({ ...now }));
  await settle();

  const asked = sent("generation.compile").slice(before);
  expect(asked).toHaveLength(1);
  expect(asked[0].params[1]).toMatchObject({
    recipe: { mappings: [{ sources: [{ rowFilter: { mode: "IndexRange", start: 1, end: 7 } }] }] },
  });
});

test("start_twiceAtOnce_startsOneRun_andEmptiesTheDraft", async () => {
  const { draft } = await ready();

  const both = Promise.all([draft.start(async () => true), draft.start(async () => true)]);
  await settle();

  expect(await both).toEqual(["DiemHK2", null]);
  expect(sent("generation.run")).toHaveLength(1);
  expect(books(draft)).toEqual([]);
});

test("start_presentationsExist_asksFirst", async () => {
  const { draft } = await ready();
  replies["generation.compile"] = (request) => ({
    problems: [],
    worksheets: compiled(request, { warnings: [{ type: "Presentation.WillOverwrite", message: "m", path: "/s" }] }),
  });
  const confirm = vi.fn(async () => false);

  const started = draft.start(confirm);
  await settle();

  expect(await started).toBeNull();
  expect(confirm).toHaveBeenCalledExactlyOnceWith(1);
  expect(sent("generation.run")).toHaveLength(0);
  expect(books(draft)).toHaveLength(1);
});

test("start_theDaemonRefuses_keepsTheDraftAndSaysWhy", async () => {
  const { draft } = await ready();
  const problem = { type: "Presentation.UsedByAnotherRun", message: "m", path: "/s/DiemHK2/Lop10A.pptx" } as const;
  const [request] = sent("generation.compile").map(({ params }) => params[1] as GenerationRequest);
  refuse("generation.run", {
    type: "Generation.CompileFailed",
    problems: [],
    worksheets: compiled(request, { problems: [problem] }),
  });

  const started = draft.start(async () => true);
  await settle();

  expect(await started).toBeNull();
  expect(books(draft)).toHaveLength(1);
  expect(totals(draft.store.getState(), "DiemHK2", "linux")).toMatchObject({ blocks: 1, canStart: false });
});

test("start_theConnectionBreaks_looksInTheListAndNeverAsksAgain", async () => {
  const { draft } = await ready();
  replies["generation.run"] = () => HOLD;

  const started = draft.start(async () => true);
  await settle();
  pipe.disconnect();
  replies["run.list"] = () => ({ revision: 1, runs: [{ name: "DiemHK2", workbooks: [] }] });
  pipe.connect();
  await settle();

  expect(await started).toBe("DiemHK2");
  expect(sent("generation.run")).toHaveLength(1);
});

test("refresh_aFileSavedAgain_isReadAgainWithItsChoices", async () => {
  const { draft } = await ready();
  expect(await draft.refresh()).toEqual({ books: 0, templates: 0 });

  onDisk[BOOK] = 2;
  replies["document.workbook.summarize"] = () => ({ sheets: [{ name: "Lop10A", rows: 50, headers: ["Tên"] }] });
  expect(await draft.refresh()).toEqual({ books: 1, templates: 0 });
  expect(books(draft)[0]).toMatchObject({ sheets: [{ rows: 50 }], texts: [{ columns: ["Tên"] }] });
});

test("restore_readsTheFilesAgain_andKeepsTheRulesThatLostTheirPlace", async () => {
  await ready();
  expect([...stored.values()].join()).not.toContain("placeholders");
  replies["document.template.summarize"] = () => ({ slides: [{ ...template.slides[0], placeholders: ["Ten"] }] });

  const draft = open();
  expect(books(draft)[0].reading).toBe(true);
  pipe.connect();
  await settle();

  expect(books(draft)[0]).toMatchObject({ reading: false, sheets: [{ rows: 32 }] });
  expect(books(draft)[0].texts).toEqual([
    { placeholder: "Ten", columns: [] },
    { placeholder: "HoTen", columns: ["Tên"], gone: true },
  ]);
});

test("name_followsTheFirstWorkbook_pastTheOnesTaken", async () => {
  replies["run.list"] = () => ({ revision: 1, runs: [{ name: "diemhk2", workbooks: [] }] });
  const { draft } = await ready();
  expect(draft.nameNow()).toBe("DiemHK2 (2)");
});

test("compile_theSameAnswerForAWorkbook_keepsItsEntries", async () => {
  const { draft, id } = await ready();
  const before = draft.store.getState().preflight.entries.get(id);

  draft.change((now) => ({ ...now, name: "Again", named: true }));
  await settle();

  expect(sent("generation.compile").length).toBeGreaterThan(1);
  expect(draft.store.getState().preflight.entries.get(id)).toBe(before);
});
