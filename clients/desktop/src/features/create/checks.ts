import type { CompiledWorksheet, Problem } from "@/daemon/contract";
import {
  type Book,
  countRows,
  headerIssues,
  isLocked,
  isReading,
  isSet,
  isUnread,
  isValid,
  lacksAll,
  lacksSome,
  slideOf,
  textsOf,
  usable,
} from "./draft";

/** What is in the way of the run (`block`) or may surprise the user (`warn`). Counts add up: steps, workbook, whole draft. */
export type Level = "block" | "warn";
export type Step = 1 | 2 | 3 | 4 | 5;
export const STEPS: Step[] = [1, 2, 3, 4, 5];

/** What the daemon would do with one worksheet, from the last answer of `generation.compile`. */
export type Entry = { sheet: string; result: CompiledWorksheet };
export const NO_ENTRIES: Entry[] = [];

/** Told where the user can put it right, so step 5 does not repeat it. */
const TOLD_ELSEWHERE = new Set<Problem["type"]>([
  "Presentation.FolderNotWritable",
  "Workbook.NoRows",
  "Worksheet.NoRows",
  "Worksheet.InvalidRowFilter",
  "Worksheet.ColumnNotFound",
  "Worksheet.DuplicateColumn",
  "Template.InvalidSlide",
  "Template.NothingToReplace",
  "Template.ShapeNotFound",
  "Template.PlaceholderNotFound",
  "Picture.FallbackNotFound",
]);
/** Windows programs, Office among them, cannot open a longer path. The daemon can write one. */
const LONGEST_PATH = 259;
export const isTooLong = (path: string) => /^([A-Za-z]:|\\\\)/.test(path) && path.length > LONGEST_PATH;

/** What step 5 says about a presentation. */
export function entryIssue({ result }: Entry): { level: Level; problem: Problem | "tooLong" } | null {
  const own = (problem: Problem) => !TOLD_ELSEWHERE.has(problem.type);
  const block = result.problems.find(own);
  if (block) return { level: "block", problem: block };
  const warning = result.warnings.find(own);
  if (warning) return { level: "warn", problem: warning };
  return isTooLong(result.presentation) ? { level: "warn", problem: "tooLong" } : null;
}
const countEntries = (entries: Entry[], level: Level) =>
  entries.filter((entry) => entryIssue(entry)?.level === level).length;

/** No worksheet, none chosen, or the chosen ones give no row. A filter that is not valid is told on its own row. */
export const hasNoData = (book: Book) =>
  book.sheets.filter((sheet) => sheet.included).every((sheet) => isValid(sheet.filter) && !countRows(sheet));

/** Nothing would be replaced, so every slide would be a copy of the template. */
export const hasNoRule = (book: Book) =>
  usable(book) &&
  !!slideOf(book) &&
  !textsOf(book).some((rule) => !rule.gone && isSet(rule)) &&
  !book.images.some((rule) => !rule.gone && isSet(rule));

/** The picture rules whose alternative picture is not on the disk. */
export function lostFallbacks(book: Book, entries: Entry[]) {
  const lost = new Set(
    entries.flatMap(({ result }) =>
      result.warnings.flatMap((warning) => (warning.type === "Picture.FallbackNotFound" ? [warning.path] : [])),
    ),
  );
  return lost.size ? book.images.filter((rule) => !rule.gone && lost.has(rule.fallback)) : [];
}

export function countStep(book: Book, entries: Entry[], step: Step, level: Level): number {
  if (level === "block") {
    if (step === 1) return hasNoData(book) ? 1 : book.sheets.filter((s) => s.included && !isValid(s.filter)).length;
    if (step === 2) return usable(book) && slideOf(book) ? 0 : 1;
    if (step === 5) return countEntries(entries, "block") + (hasNoRule(book) ? 1 : 0);
    return 0;
  }
  if (step === 1) {
    return book.sheets.reduce((sum, s) => sum + (lacksSome(book, s) ? 1 : 0) + headerIssues(book, s).length, 0);
  }
  if (step === 5) return countEntries(entries, "warn");
  if (step === 2 || !usable(book)) return 0;
  if (step === 3) return textsOf(book).filter((rule) => rule.gone || !isSet(rule) || lacksAll(book, rule)).length;
  return lostFallbacks(book, entries).length + book.images.filter((rule) => rule.gone || lacksAll(book, rule)).length;
}

/** Kept per book and answer, since neither changes: the totals ask for every workbook after each edit. */
const counted = new WeakMap<Book, WeakMap<Entry[], Partial<Record<Level, number>>>>();

export function countBook(book: Book, entries: Entry[], level: Level): number {
  const byEntries = counted.get(book) ?? new WeakMap<Entry[], Partial<Record<Level, number>>>();
  counted.set(book, byEntries);
  const counts = byEntries.get(entries) ?? {};
  byEntries.set(entries, counts);
  const count = counts[level] ?? countAll(book, entries, level);
  counts[level] = count;
  return count;
}

function countAll(book: Book, entries: Entry[], level: Level): number {
  if (isReading(book)) return 0;
  // Its steps are not shown.
  if (isLocked(book) || isUnread(book)) return level === "block" ? 1 : 0;
  return STEPS.reduce((sum, step) => sum + countStep(book, entries, step, level), 0);
}
