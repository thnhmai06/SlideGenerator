import type { Crop, Problem, ShapeSummary, SheetSummary, SlideSummary } from "@/daemon/contract";
import { nameKey } from "@/lib/names";
import { fileName, stem } from "@/lib/paths";

/** What the user prepares in New. Everything here is replaced, never changed, so a part that is the same object is the same. */
export type Draft = {
  name: string;
  /** Whether the user typed the name. Otherwise it follows the first workbook. */
  named: boolean;
  saveFolder: string;
  presentationType: "Pptx" | "Ppsx";
  allowLocalPaths: boolean;
  books: Book[];
};

export type Book = {
  id: string;
  path: string;
  /** What separates the columns of a text file. Empty: the daemon finds out. */
  separator: string;
  password?: string;
  reading: boolean;
  /** Why the file could not be read. */
  problem: Problem | null;
  modified: number | null;
  sheets: Sheet[];
  template: Template | null;
  texts: TextRule[];
  images: ImageRule[];
  /** Rules that do not fit the chosen slide. They come back with theirs. */
  spare: { texts: TextRule[]; images: ImageRule[] };
  fillNotes: boolean;
};

export type Sheet = { name: string; rows: number; headers: string[]; included: boolean; filter: Filter };
/** `null` is an emptied field. What was typed for one kind stays while another is chosen. */
export type Filter = {
  kind: "all" | "range" | "part";
  from?: number | null;
  to?: number | null;
  part?: number | null;
  parts?: number | null;
};

export type Template = {
  path: string;
  slide: number;
  /** `null` while it is read. */
  file: TemplateFile | null;
  /** Chosen in an earlier session, so rules that lost their place are kept in sight. */
  restored?: boolean;
};
export type TemplateFile = { slides: SlideSummary[]; problem: Problem | null; modified: number | null };

/** `gone`: the template was saved again without this place, and the user has not decided about the rule yet. */
export type TextRule = { placeholder: string; columns: string[]; note?: boolean; gone?: boolean };
export type ImageRule = { shape: string; columns: string[]; crops: Crop[]; fallback: string; gone?: boolean };

export const emptyDraft = (saveFolder: string): Draft => ({
  name: "",
  named: false,
  saveFolder,
  presentationType: "Pptx",
  allowLocalPaths: false,
  books: [],
});

export const newBook = (id: string, path: string, above?: Book): Book => ({
  id,
  path,
  separator: "",
  reading: true,
  problem: null,
  modified: null,
  sheets: [],
  // A new workbook starts from the one above it.
  ...(above && usable(above)
    ? {
        template: above.template,
        texts: above.texts,
        images: above.images,
        spare: above.spare,
        fillNotes: above.fillNotes,
      }
    : { template: null, texts: [], images: [], spare: NO_RULES, fillNotes: false }),
});
const NO_RULES: Book["spare"] = { texts: [], images: [] };

// #region State of a workbook

export const isLocked = (book: Book) =>
  book.problem?.type === "Workbook.PasswordRequired" || book.problem?.type === "Workbook.WrongPassword";
/** The file gave nothing, and no password would help. */
export const isUnread = (book: Book) => book.problem !== null && !isLocked(book);
export const hasSeparator = (book: Book) => /\.(csv|tsv)$/i.test(book.path);

/** Whether the template was read and has a slide. */
export const usable = (book: Book) =>
  !!book.template?.file && !book.template.file.problem && !isEmpty(book.template.file);
export const isEmpty = (file: TemplateFile) => !file.problem && file.slides.length === 0;
/** The chosen slide, unless the template has it no longer. */
export const slideOf = (book: Book): SlideSummary | undefined => book.template?.file?.slides[book.template.slide - 1];
export const isReading = (book: Book) => book.reading || (book.template !== null && !book.template.file);

/** Something was chosen for this workbook, so taking it out asks first. */
export const hasChoices = (book: Book) =>
  !!book.template || book.sheets.some((sheet) => !sheet.included || sheet.filter.kind !== "all");
/** Something was set in step 3 or 4, also for another slide of the template. */
export const hasRules = (book: Book) =>
  [book, book.spare].some(({ texts, images }) => texts.some(isSet) || images.some(isSet));
export const isSet = (rule: TextRule | ImageRule) => rule.columns.length > 0 || ("fallback" in rule && !!rule.fallback);

// #endregion

// #region Rows

const MOST = 2 ** 31 - 1;
const whole = (value: number | null | undefined): value is number =>
  Number.isInteger(value) && (value as number) >= 1 && (value as number) <= MOST;

export function isValid(filter: Filter): boolean {
  if (filter.kind === "range") return whole(filter.from) && whole(filter.to) && filter.to >= filter.from;
  if (filter.kind === "part") return whole(filter.part) && whole(filter.parts) && filter.part <= filter.parts;
  return true;
}

/** The numbers of a filter that is valid. */
export type Numbers = Record<"from" | "to" | "part" | "parts", number>;

/** The first and last row a worksheet gives, counted from 1. The last is below the first when it gives none. */
export function rowRange({ rows, filter }: Sheet): [first: number, last: number] {
  if (!isValid(filter)) return [1, 0];
  const { kind } = filter;
  const { from, to, part, parts } = filter as Numbers;
  if (kind === "range") return [from, Math.min(rows, to)];
  if (kind === "part") return [Math.floor((rows * (part - 1)) / parts) + 1, Math.floor((rows * part) / parts)];
  return [1, rows];
}

export function countRows(sheet: Sheet): number {
  const [first, last] = rowRange(sheet);
  return Math.max(0, last - first + 1);
}

/** The worksheets that become a presentation. */
export const madeSheets = perBook((book: Book) =>
  book.sheets.filter((sheet) => sheet.included && countRows(sheet) > 0),
);
export const countSlides = (book: Book) => madeSheets(book).reduce((sum, sheet) => sum + countRows(sheet), 0);

/** What was read, with the choices made for the worksheets it still has. New ones join only when all others were in. */
export function withChoices(before: Sheet[], read: SheetSummary[]): Sheet[] {
  const all = before.every((sheet) => sheet.included);
  const known = new Map(before.map((sheet) => [sheet.name, sheet]));
  return read.map(({ name, rows, headers }) => {
    const { included = all, filter = { kind: "all" as const } } = known.get(name) ?? {};
    return { name, rows, headers, included, filter };
  });
}

// #endregion

// #region Columns

/** The daemon compares columns without case and outer spaces. One without a name cannot be used. */
export const columnKey = (column: string) => column.trim().toLowerCase();

/** An answer holds as long as its object, since no object changes. */
function perBook<K extends object, V>(compute: (key: K) => V): (key: K) => V {
  const known = new WeakMap<K, V>();
  return (key) => {
    let value = known.get(key);
    if (value === undefined) {
      value = compute(key);
      known.set(key, value);
    }
    return value;
  };
}

/** The columns of the worksheets in use, each once, spelled as it was met first. */
export const columnsOf = perBook((sheets: Sheet[]): string[] => {
  const seen = new Map<string, string>();
  for (const { included, headers } of sheets) {
    if (!included) continue;
    for (const header of headers) {
      const key = columnKey(header);
      if (key && !seen.has(key)) seen.set(key, header.trim());
    }
  }
  return [...seen.values()];
});
/** The columns of a rule, spelled as the workbook spells them. */
export const spelled = (columns: string[], known: string[]) =>
  columns.map((column) => known.find((name) => columnKey(name) === columnKey(column)) ?? column);

const keysOf = perBook((headers: string[]) => new Set(headers.map(columnKey)));
const hasAny = (sheet: Sheet, rule: { columns: string[] }) =>
  rule.columns.some((column) => keysOf(sheet.headers).has(columnKey(column)));

/** The text rules that count: those of the notes only when notes are filled. */
export const textsOf = perBook((book: Book) => (book.fillNotes ? book.texts : book.texts.filter((rule) => !rule.note)));
export const usedColumns = perBook(
  (book: Book) =>
    new Set(
      [...textsOf(book), ...book.images].filter((rule) => !rule.gone).flatMap((rule) => rule.columns.map(columnKey)),
    ),
);

/** No worksheet in use has a column of the rule. One of them is enough, because the columns are tried in turn. */
export function lacksAll(book: Book, rule: TextRule | ImageRule): boolean {
  if (rule.gone || !rule.columns.length) return false;
  const chosen = book.sheets.filter((sheet) => sheet.included);
  return chosen.length > 0 && !chosen.some((sheet) => hasAny(sheet, rule));
}

/** A worksheet in use without any column of some rule. When none has one, that is told at the rule. */
export const lacksSome = (book: Book, sheet: Sheet) =>
  sheet.included &&
  [...textsOf(book), ...book.images].some(
    (rule) => !rule.gone && rule.columns.length > 0 && !hasAny(sheet, rule) && !lacksAll(book, rule),
  );

export type HeaderIssue = { type: "oneColumn" } | { type: "nameless" } | { type: "twice"; columns: string[] };
/** What is odd about the row the names come from. */
export function headerIssues(book: Book, sheet: Sheet): HeaderIssue[] {
  if (!sheet.included || !sheet.headers.length) return [];
  const keys = sheet.headers.map(columnKey);
  const used = usedColumns(book);
  const issues: HeaderIssue[] = [];
  if (hasSeparator(book) && keys.length === 1 && /[,;\t|]/.test(keys[0])) issues.push({ type: "oneColumn" });
  // A spacer column without a name is common, so only a mostly nameless row is told.
  if (keys.filter((key) => !key).length * 2 >= keys.length) issues.push({ type: "nameless" });
  const first = new Map<string, number>();
  const twice = new Set<string>();
  keys.forEach((key, index) => {
    if (!first.has(key)) first.set(key, index);
    else if (used.has(key)) twice.add(sheet.headers[first.get(key) as number].trim());
  });
  if (twice.size) issues.push({ type: "twice", columns: [...twice] });
  return issues;
}

// #endregion

// #region Rules

const eyes: Crop = { type: "Anchor", anchorType: "Eyes", anchorRatio: { x: 0, y: 0 }, pivot: { x: 0.5, y: 0.33 } };
const face: Crop = { type: "Anchor", anchorType: "Face", anchorRatio: { x: 0, y: 0 }, pivot: { x: 0.5, y: 0.4 } };
const detail: Crop = { type: "Interest", interestType: "Entropy" };
/** What the two kinds of a new crop start with. */
export const NEW_CROP = { anchor: eyes, region: detail };
/** The eyes on the upper third line, else the whole face, else the part with most detail, which always succeeds. */
export const DEFAULT_CROPS: Crop[] = [eyes, face, detail];
export const newImageRule = (shape: string): ImageRule => ({ shape, columns: [], crops: DEFAULT_CROPS, fallback: "" });

/** The picture shapes by name. Shapes of one name are filled together. */
export const shapeNames = (shapes: ShapeSummary[]) => [...new Set(shapes.map((shape) => shape.name))];

/**
 * Fits the rules to the chosen slide. What has no place there waits in `spare`.
 * `file`: the template was saved again, so a rule in use that lost its place stays in sight. `pick`: the user chose
 * another slide or template, which lets those go.
 */
export function fitRules(book: Book, why: "file" | "pick"): Book {
  const slide = slideOf(book);
  if (!slide) return book;
  const { spare } = book;
  const texts = [...book.texts, ...spare.texts.filter((o) => !book.texts.some((r) => r.placeholder === o.placeholder))];
  const images = [...book.images, ...spare.images.filter((o) => !book.images.some((r) => r.shape === o.shape))];
  const kept = <R extends TextRule | ImageRule>(rules: R[], inUse: R[], hasPlace: (rule: R) => boolean) =>
    why === "pick"
      ? []
      : rules
          .filter((rule) => !hasPlace(rule) && inUse.includes(rule) && isSet(rule))
          .map((rule) => ({ ...rule, gone: true }));

  const onSlide = new Set(slide.placeholders);
  const placeholders = [...new Set([...slide.placeholders, ...slide.notePlaceholders])];
  const nextTexts: TextRule[] = placeholders.map((placeholder) => {
    const columns = texts.find((rule) => rule.placeholder === placeholder)?.columns ?? [];
    return onSlide.has(placeholder) ? { placeholder, columns } : { placeholder, columns, note: true };
  });
  const lostTexts = kept(texts, book.texts, (rule) => placeholders.includes(rule.placeholder));

  const shapes = new Set(shapeNames(slide.shapes));
  const nextImages = images.filter((rule) => shapes.has(rule.shape)).map(({ gone: _, ...rule }) => rule);
  const lostImages = kept(images, book.images, (rule) => shapes.has(rule.shape));
  const gone = new Set<string>([...lostTexts.map((r) => r.placeholder), ...lostImages.map((r) => r.shape)]);
  return {
    ...book,
    texts: [...nextTexts, ...lostTexts],
    images: [...nextImages, ...lostImages],
    spare: {
      texts: texts.filter((rule) => !placeholders.includes(rule.placeholder) && !gone.has(rule.placeholder)),
      images: images.filter((rule) => !shapes.has(rule.shape) && !gone.has(rule.shape)),
    },
  };
}

/** `to` with the template and the rules of `from` in place of its own, less the columns it does not have. */
export function copyRules(from: Book, to: Book): Book {
  const known = columnsOf(to.sheets);
  const had = (columns: string[]) => spelled(columns, known).filter((column) => known.includes(column));
  return fitRules(
    {
      ...to,
      template: from.template,
      fillNotes: from.fillNotes,
      texts: from.texts.filter((rule) => !rule.gone).map((rule) => ({ ...rule, columns: had(rule.columns) })),
      images: from.images
        .filter((rule) => !rule.gone)
        .map((rule) => ({ ...rule, columns: had(rule.columns) }))
        .filter(isSet),
      spare: NO_RULES,
    },
    "pick",
  );
}

/** `book` with another template. Rules are kept only when the one before could not be used, such as after a typo. */
export function withTemplate(book: Book, path: string, file: TemplateFile | null): Book {
  const next: Book = {
    ...book,
    template: { path, slide: 1, file },
    ...(usable(book) ? { images: [], spare: NO_RULES } : {}),
  };
  return file ? fitRules(next, "pick") : next;
}

// #endregion

/** The name of the run: the typed one, or that of the first workbook, numbered when a run has it already. */
export function runName(draft: Draft, taken: ReadonlySet<string>): string {
  if (draft.named || !draft.books.length) return draft.name;
  const first = stem(draft.books[0].path);
  let name = first;
  for (let i = 2; taken.has(nameKey(name)); i++) name = `${first} (${i})`;
  return name;
}

/** Whether another workbook has the same file name, so the folder has to tell them apart. */
export const hasTwin = (books: Book[], book: Book) =>
  books.some((other) => other !== book && nameKey(fileName(other.path)) === nameKey(fileName(book.path)));
