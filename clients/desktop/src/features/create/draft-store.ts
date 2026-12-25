import { createStore, type StoreApi } from "zustand/vanilla";
import { ConnectionLost, type DaemonClient, ProblemError } from "@/daemon/client";
import type { Name, Problem } from "@/daemon/contract";
import type { Mirror } from "@/daemon/mirror";
import { nameKey } from "@/lib/names";
import { isKind, pathKey, pathProblem } from "@/lib/paths";
import type { Files, Machine } from "@/platform/platform";
import { countBook, type Entry, NO_ENTRIES } from "./checks";
import {
  type Book,
  copyRules,
  type Draft,
  emptyDraft,
  fitRules,
  isLocked,
  isReading,
  madeSheets,
  newBook,
  runName,
  type Template,
  type TemplateFile,
  withChoices,
  withTemplate,
} from "./draft";
import { type Place, toFile, toRequest } from "./request";

/** The last answer of `generation.compile`. It can be older than the last edit. */
export type Preflight = { problems: Problem[]; entries: ReadonlyMap<string, Entry[]> };
export type DraftState = { draft: Draft; preflight: Preflight };

type Needs = { client: DaemonClient; mirror: StoreApi<Mirror>; files: Files; machine: Machine; storage: Storage };

const KEY = "create-draft";
const NO_PREFLIGHT: Preflight = { problems: [], entries: new Map() };
const COMPILE_DELAY = 300;
const SAVE_DELAY = 300;
/** Large workbooks take memory in the daemon while they are read. */
const READS_AT_ONCE = 4;

export type DraftStore = ReturnType<typeof createDraftStore>;

/** The draft of New: reads its files through the daemon, asks what a run would do, and keeps it between two starts. */
export function createDraftStore({ client, mirror, files, machine, storage }: Needs) {
  const { os } = machine;
  const blank = emptyDraft();
  const store = createStore<DraftState>(() => ({ draft: restore(storage, blank), preflight: NO_PREFLIGHT }));
  const inTurn = limit(READS_AT_ONCE);
  const same = (a: string, b: string) => pathKey(os, a) === pathKey(os, b);
  const bookOf = (id: string) => store.getState().draft.books.find((book) => book.id === id);

  const change = (edit: (draft: Draft) => Draft) => store.setState(({ draft }) => ({ draft: edit(draft) }));
  const changeBooks = (edit: (book: Book) => Book) => change((draft) => ({ ...draft, books: draft.books.map(edit) }));
  const changeBook = (id: string, edit: (book: Book) => Book) =>
    changeBooks((book) => (book.id === id ? edit(book) : book));

  // #region Reading files

  /** The number of the last read of a file. The answer of an earlier one no longer counts. */
  const reads = new Map<string, number>();
  const isLast = (key: string) => {
    const mine = (reads.get(key) ?? 0) + 1;
    reads.set(key, mine);
    return () => reads.get(key) === mine;
  };

  async function readBook(id: string, quiet = false): Promise<void> {
    if (!quiet) changeBook(id, (book) => ({ ...book, reading: true }));
    const asked = bookOf(id);
    if (!asked) return;
    const last = isLast(id);
    try {
      const [[modified], { sheets }] = await inTurn(() =>
        Promise.all([files.modified([asked.path]), client.send("document.workbook.summarize", toFile(asked))]),
      );
      if (last()) {
        changeBook(id, (book) => ({
          ...book,
          reading: false,
          problem: null,
          modified,
          sheets: withChoices(book.sheets, sheets),
        }));
      }
    } catch (error) {
      // The box keeps saying that it reads, and the next connection reads it.
      if (error instanceof ConnectionLost || !last()) return;
      changeBook(id, (book) => ({ ...book, reading: false, problem: problemOf(error) }));
    }
  }

  /** Reads a template once for all workbooks that use it. */
  async function readTemplate(path: string): Promise<void> {
    const key = pathKey(os, path);
    const last = isLast(`template ${key}`);
    let file: TemplateFile;
    try {
      const [[modified], { slides }] = await inTurn(() =>
        Promise.all([files.modified([path]), client.send("document.template.summarize", { path })]),
      );
      file = { slides, problem: null, modified };
    } catch (error) {
      if (error instanceof ConnectionLost) return;
      file = { slides: [], problem: problemOf(error), modified: null };
    }
    if (!last()) return;
    changeBooks((book) => {
      if (!book.template || pathKey(os, book.template.path) !== key) return book;
      const { restored, file: before, ...template } = book.template;
      return fitRules({ ...book, template: { ...template, file } }, before || restored ? "file" : "pick");
    });
  }

  const readWaiting = () => {
    const { books } = store.getState().draft;
    for (const book of books) if (book.reading) void readBook(book.id);
    const waiting = books.flatMap(({ template }) => (template && !template.file ? [template.path] : []));
    for (const path of new Set(waiting)) void readTemplate(path);
  };

  /** Reads again what was saved on the disk since it was read. Returns how many of each. */
  async function refresh(): Promise<{ books: number; templates: number }> {
    const { books } = store.getState().draft;
    const read = books.filter((book) => !book.reading && !book.problem);
    const templates = new Map<string, Template & { file: TemplateFile }>();
    for (const { template } of books) {
      if (template?.file && !template.file.problem) {
        templates.set(pathKey(os, template.path), template as Template & { file: TemplateFile });
      }
    }
    const used = [...templates.values()];
    if (!read.length && !used.length) return { books: 0, templates: 0 };
    const now = await files.modified([...read, ...used].map(({ path }) => path));
    const oldBooks = read.filter((book, i) => now[i] !== book.modified);
    const oldTemplates = used.filter((template, i) => now[read.length + i] !== template.file.modified);
    await Promise.all([
      ...oldBooks.map((book) => readBook(book.id, true)),
      ...oldTemplates.map((template) => readTemplate(template.path)),
    ]);
    if (oldBooks.length || oldTemplates.length) void compile();
    return { books: oldBooks.length, templates: oldTemplates.length };
  }

  // #endregion

  // #region What a run would do

  const takenNames = () => new Set(mirror.getState().runs?.map((run) => nameKey(run.name)));
  const nameNow = () => runName(store.getState().draft, takenNames()).trim();
  const canStart = () => totals(store.getState(), nameNow(), os).canStart;
  const requestNow = () => toRequest(store.getState().draft, nameNow());

  const accept = (answer: { problems: Problem[]; worksheets: Entry["result"][] }, places: Place[]) => {
    const entries = new Map<string, Entry[]>();
    answer.worksheets.forEach((result, index) => {
      const { book, sheet } = places[index];
      entries.set(book, [...(entries.get(book) ?? []), { sheet, result }]);
    });
    // What a workbook is told again stays the same object, so its card is not drawn anew.
    const before = store.getState().preflight.entries;
    for (const [book, now] of entries) {
      const was = before.get(book);
      if (was && JSON.stringify(was) === JSON.stringify(now)) entries.set(book, was);
    }
    store.setState({ preflight: { problems: answer.problems, entries } });
  };

  // One question at a time: each makes the daemon open every file.
  let compiling = false;
  let again = false;
  async function compile(): Promise<void> {
    if (compiling) {
      again = true;
      return;
    }
    compiling = true;
    try {
      do {
        again = false;
        const { request, places } = requestNow();
        // Without a folder there are no presentations to tell of, and the daemon refuses the question.
        if (request.saveFolder && request.recipe.mappings.length)
          accept(await client.send("generation.compile", request), places);
        else store.setState({ preflight: NO_PREFLIGHT });
      } while (again);
    } catch (error) {
      // The next edit or the next connection asks again; the last answer stays meanwhile.
      if (!(error instanceof ConnectionLost)) console.error("generation.compile failed");
    } finally {
      compiling = false;
    }
  }

  let asked = "";
  let compileTimer: ReturnType<typeof setTimeout> | undefined;
  const considerCompiling = () => {
    clearTimeout(compileTimer);
    compileTimer = setTimeout(() => {
      const question = `${JSON.stringify(requestNow().request)}\n${[...takenNames()].join("\n")}`;
      if (question === asked) return;
      asked = question;
      void compile();
    }, COMPILE_DELAY);
  };

  /**
   * Starts the run and empties the draft. `confirm` is asked when presentations would be replaced. Returns the name of
   * the run, or `null` when nothing was started; the draft then says why.
   */
  async function start(confirm: (replaced: number) => Promise<boolean>): Promise<Name | null> {
    if (starting) return null;
    starting = true;
    try {
      return await tryStart(confirm);
    } finally {
      starting = false;
    }
  }
  let starting = false;

  async function tryStart(confirm: (replaced: number) => Promise<boolean>): Promise<Name | null> {
    if (!canStart()) return null;
    // A file saved since it was read can have lost a worksheet or a slide in use.
    await refresh();
    if (!canStart()) return null;
    const { request, places } = requestNow();
    const answer = await client.send("generation.compile", request);
    accept(answer, places);
    if (answer.problems.length || answer.worksheets.some((sheet) => sheet.problems.length)) return null;
    const replaced = answer.worksheets.filter((sheet) =>
      sheet.warnings.some((warning) => warning.type === "Presentation.WillOverwrite"),
    ).length;
    if (replaced && !(await confirm(replaced))) return null;
    try {
      await client.send("generation.run", request);
    } catch (error) {
      if (error instanceof ProblemError && error.problem.type === "Generation.CompileFailed") {
        accept(error.problem, places);
        return null;
      }
      // Whether it started is unknown. Asking again could start it twice, so the list of runs has to tell.
      if (!(error instanceof ConnectionLost) || !(await appears(request.name))) throw error;
    }
    clear(false);
    return request.name;
  }

  /** Whether a run of that name is there once the daemon is reached again. */
  const appears = (name: Name) =>
    new Promise<boolean>((resolve) => {
      const stop = mirror.subscribe(({ runs }, before) => {
        if (runs === before.runs) return;
        stop();
        resolve(!!runs?.some((run) => run.name === name));
      });
    });

  // #endregion

  // #region Editing

  /** Adds the workbooks that are not there yet. Returns how many were, and the names of files of another kind. */
  function addBooks(paths: string[]): { known: number; wrong: string[] } {
    const wrong = paths.filter((path) => !isKind(path, "workbook"));
    const added: string[] = [];
    let known = 0;
    change((draft) => {
      const books = [...draft.books];
      for (const path of paths) {
        if (wrong.includes(path)) continue;
        if (books.some((book) => same(book.path, path))) {
          known++;
          continue;
        }
        const book = newBook(crypto.randomUUID(), path, books.at(-1));
        books.push(book);
        added.push(book.id);
      }
      return { ...draft, books };
    });
    for (const id of added) void readBook(id);
    return { known, wrong };
  }

  /** Another file in the same box. Nothing chosen for the old one stays. Returns the id of the new box. */
  function replaceBook(id: string, path: string): string {
    const next = crypto.randomUUID();
    change((draft) => ({
      ...draft,
      books: draft.books.map((book, i) => (book.id === id ? newBook(next, path, draft.books[i - 1]) : book)),
    }));
    void readBook(next);
    return next;
  }

  function setTemplate(id: string, path: string): void {
    const known = store
      .getState()
      .draft.books.find(({ template }) => template?.file && !template.file.problem && same(template.path, path));
    changeBook(id, (book) => withTemplate(book, path, known?.template?.file ?? null));
    if (!known) void readTemplate(path);
  }

  function clear(onlyBooks: boolean): void {
    store.setState(({ draft }) => ({ draft: onlyBooks ? { ...draft, books: [] } : blank, preflight: NO_PREFLIGHT }));
  }

  // #endregion

  let saveTimer: ReturnType<typeof setTimeout> | undefined;
  const save = () => storage.setItem(KEY, JSON.stringify(store.getState().draft, withoutContents));
  store.subscribe(({ draft }, before) => {
    if (draft === before.draft) return;
    clearTimeout(saveTimer);
    saveTimer = setTimeout(save, SAVE_DELAY);
    considerCompiling();
  });
  window.addEventListener("pagehide", save);
  mirror.subscribe(({ runs }, before) => {
    if (runs !== before.runs) considerCompiling();
  });
  client.onConnection((connected) => {
    if (!connected) return;
    asked = "";
    readWaiting();
    considerCompiling();
  });
  readWaiting();

  return {
    store,
    change,
    changeBook,
    addBooks,
    replaceBook,
    removeBook: (id: string) => change((draft) => ({ ...draft, books: draft.books.filter((book) => book.id !== id) })),
    readBook,
    setSeparator: (id: string, separator: string) => {
      changeBook(id, (book) => ({ ...book, separator }));
      return readBook(id);
    },
    /** Returns whether the password opened the file. */
    unlock: async (id: string, password: string) => {
      changeBook(id, (book) => ({ ...book, password }));
      await readBook(id, true);
      const book = bookOf(id);
      return !!book && !isLocked(book);
    },
    setTemplate,
    /** Reads the template of a workbook again after it could not be used. */
    retryTemplate: (id: string) => {
      const template = bookOf(id)?.template;
      if (!template) return;
      changeBooks((book) =>
        book.template && same(book.template.path, template.path)
          ? { ...book, template: { ...book.template, file: null, restored: true } }
          : book,
      );
      void readTemplate(template.path);
    },
    copyTo: (from: string, to: ReadonlySet<string>) => {
      const source = bookOf(from);
      if (source) changeBooks((book) => (to.has(book.id) ? copyRules(source, book) : book));
    },
    clear,
    refresh,
    start,
    nameNow,
    samePath: same,
  };
}

/** The numbers of the footer, and whether the run can start. `name` is the name the run gets. */
export function totals({ draft, preflight }: DraftState, name: string, os: Machine["os"]) {
  let presentations = 0;
  let warnings = 0;
  const { noName, nameTaken, folderRefused } = runProblems({ draft, preflight }, name);
  let blocks = (noName || nameTaken ? 1 : 0) + (folderRefused || pathProblem(os, draft.saveFolder, "folder") ? 1 : 0);
  for (const book of draft.books) {
    const entries = preflight.entries.get(book.id) ?? NO_ENTRIES;
    if (!isReading(book) && !book.problem) presentations += madeSheets(book).length;
    warnings += countBook(book, entries, "warn");
    blocks += countBook(book, entries, "block");
  }
  const reading = draft.books.filter(isReading).length;
  return { presentations, warnings, blocks, reading, canStart: !blocks && !reading && presentations > 0 };
}

/** What is wrong with the run as a whole. The daemon says so; a name that was changed since no longer counts. */
export function runProblems({ draft, preflight }: DraftState, name: string) {
  const noName = draft.books.length > 0 && !name;
  const nameTaken = preflight.problems.some(
    (p) => p.type === "Generation.NameTaken" && nameKey(p.name) === nameKey(name),
  );
  const folderRefused = [...preflight.entries.values()].some((entries) =>
    entries.some(({ result }) =>
      result.problems.some(
        (p) => p.type === "Presentation.FolderNotWritable" && result.presentation.startsWith(draft.saveFolder),
      ),
    ),
  );
  return { noName, nameTaken, folderRefused };
}

const problemOf = (error: unknown): Problem =>
  error instanceof ProblemError ? error.problem : { type: "Daemon.Failed", message: String(error) };

// #region The stored draft

/** What the files say is read again, and a password is never stored. */
function withoutContents(key: string, value: unknown): unknown {
  if (key === "password" || key === "file" || key === "headers" || key === "problem" || key === "modified")
    return undefined;
  return value;
}

function restore(storage: Storage, blank: Draft): Draft {
  try {
    const stored = JSON.parse(storage.getItem(KEY) ?? "null") as Draft | null;
    if (!stored) return blank;
    return {
      ...blank,
      ...stored,
      books: stored.books.map((book) => ({
        ...book,
        reading: true,
        problem: null,
        modified: null,
        sheets: book.sheets.map((sheet) => ({ ...sheet, headers: [] })),
        template: book.template && { ...book.template, file: null, restored: true },
      })),
    };
  } catch {
    return blank;
  }
}

// #endregion

/** Lets at most `most` tasks run at once; the others wait in their order. */
function limit(most: number) {
  let running = 0;
  const waiting: (() => void)[] = [];
  return async <T>(task: () => Promise<T>): Promise<T> => {
    if (running < most) running++;
    else await new Promise<void>((resolve) => waiting.push(resolve)); // it is given the place of the one that ends
    try {
      return await task();
    } finally {
      const next = waiting.shift();
      if (next) next();
      else running--;
    }
  };
}
