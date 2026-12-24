import type { GenerationRequest, Mapping, RowFilter, WorkbookFile } from "@/daemon/contract";
import {
  type Book,
  countRows,
  type Draft,
  type Filter,
  isReading,
  isSet,
  isValid,
  type Numbers,
  slideOf,
  usable,
} from "./draft";

/** Which worksheet of the draft an item of the answer is about: the daemon answers in the order of the request. */
export type Place = { book: string; sheet: string };

/** The request for the parts of the draft that can be asked about. The others have a problem the app knows itself. */
export function toRequest(draft: Draft, name: string): { request: GenerationRequest; places: Place[] } {
  const places: Place[] = [];
  const mappings: Mapping[] = [];
  for (const book of draft.books) {
    if (isReading(book) || book.problem || !usable(book) || !slideOf(book) || !book.template) continue;
    // One that gives no row makes no file.
    const sheets = book.sheets.filter((sheet) => sheet.included && isValid(sheet.filter) && countRows(sheet));
    if (!sheets.length) continue;
    const workbook = toFile(book);
    mappings.push({
      sources: sheets.map((sheet) => ({ workbook, worksheet: sheet.name, rowFilter: toFilter(sheet.filter) })),
      template: { path: book.template.path, slide: book.template.slide },
      texts: book.texts
        .filter((rule) => !rule.gone && isSet(rule))
        .map((rule) => ({ placeholders: [rule.placeholder], columns: rule.columns })),
      images: book.images
        .filter((rule) => !rule.gone && isSet(rule))
        .map(({ shape, columns, crops, fallback }) => ({
          shapes: [shape],
          columns,
          crops,
          ...(fallback ? { fallbackImagePath: fallback } : {}),
        })),
      fillNotes: book.fillNotes,
    });
    for (const sheet of sheets) places.push({ book: book.id, sheet: sheet.name });
  }
  const { saveFolder, presentationType, allowLocalPaths } = draft;
  return { request: { name, saveFolder, presentationType, allowLocalPaths, recipe: { mappings } }, places };
}

export const toFile = ({ path, password, separator }: Book): WorkbookFile => ({
  path,
  ...(password ? { password } : {}),
  ...(separator ? { separator } : {}),
});

export function toFilter(filter: Filter): RowFilter {
  const { kind } = filter;
  const { from, to, part, parts } = filter as Numbers;
  if (kind === "range") return { mode: "IndexRange", start: from, end: to };
  if (kind === "part") return { mode: "PartitionBlock", partitionIndex: part - 1, partitionCount: parts };
  return { mode: "All" };
}
