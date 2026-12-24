import type { Contents } from "@/daemon/contract";
import { formatNumber } from "@/lib/format";
import { fileName } from "@/lib/paths";

/** A count in a sentence, with its word in the right number. */
const many = (count: number, one: string, more = `${one}s`) => `${formatNumber(count)} ${count === 1 ? one : more}`;

type Texts = { [T in keyof Contents]: (content: Contents[T], at: { workbook: string; causes: string }) => string };

/** The lines of the log of a run. `causes` are the words of the problems inside a line. */
const lines: Texts = {
  "Run.Started": (c) => `Run started: ${many(c.worksheets, "worksheet")}`,
  "Run.Paused": () => "Run paused",
  "Run.Resumed": () => "Run resumed",
  "Run.Stopped": () => "Run stopped",
  "Run.Finished": (c) =>
    `Run finished: ${[
      many(c.worksheets, "worksheet"),
      c.warnings ? many(c.warnings, "warning") : "",
      c.failed ? `${formatNumber(c.failed)} failed` : "",
    ]
      .filter(Boolean)
      .join(", ")}`,
  "Workbook.Opened": (_, { workbook }) => `Opened ${workbook}`,
  "Worksheet.Waiting": () => "Waiting for its turn",
  "Worksheet.Started": () => "Started",
  "Worksheet.Resumed": () => "Resumed",
  "Worksheet.Paused": () => "Paused",
  "Worksheet.Stopped": () => "Stopped",
  "Worksheet.Read": (c) => `Read ${many(c.rows, "row")}`,
  "Worksheet.RowsChanged": (c) =>
    `The number of rows changed from ${formatNumber(c.before)} to ${formatNumber(c.after)}`,
  "Worksheet.StartedOver": () => "The finished slides are gone, starting again from slide 1",
  "Worksheet.SlideLinksRemoved": () => "Removed the links to other slides in the template",
  "Worksheet.Saved": (c) => `Saved ${fileName(c.path)}`,
  "Worksheet.NothingToCreate": () => "No rows, so no file was made",
  "Row.TextsFilled": (c) => `Filled ${many(c.count, "placeholder")}`,
  "Picture.Placed": (c) => `Placed a picture in “${c.shape}” from column “${c.column}”`,
  "Picture.Missing": (c, { causes }) =>
    `No picture for “${c.shape}”, ${c.usedFallback ? "used the replacement picture" : "kept the one of the template"}: ${causes}`,
  "Row.Done": (c) => `Made slide ${formatNumber(c.slide)}`,
};

export const log = {
  lines,
  error: (problem: string) => `Error: ${problem}`,
  /** The divider where the item went on again. */
  again: (at: string) => `Resumed at ${at}`,
};
