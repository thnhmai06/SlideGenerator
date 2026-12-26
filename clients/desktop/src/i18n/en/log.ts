import type { Contents, SkippedColumn } from "@/daemon/contract";
import { formatCount, formatNumber } from "@/lib/format";
import { fileName } from "@/lib/paths";

/** A count in a sentence, with its word in the right number. */
const many = (count: number, one: string, more = `${one}s`) => `${formatNumber(count)} ${count === 1 ? one : more}`;

const skipped = (columns: SkippedColumn[]) =>
  columns.length
    ? ` (${columns.map((c) => `${c.column} ${c.error ? `has the error ${c.error}` : "is blank"}`).join(", ")})`
    : "";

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
  "Run.NetworkLost": () => "Network lost, waiting for it to come back",
  "Run.NetworkBack": () => "The network is back",
  "Workbook.Opened": (_, { workbook }) => `Opened ${workbook}`,
  "Worksheet.Waiting": () => "Waiting for its turn",
  "Worksheet.Started": () => "Started",
  "Worksheet.Resumed": () => "Resumed",
  "Worksheet.Paused": () => "Paused",
  "Worksheet.Stopped": () => "Stopped",
  "Worksheet.Read": (c) => `Read ${many(c.rows, "row")}`,
  "Worksheet.RowsChanged": (c) =>
    `The number of rows changed from ${formatNumber(c.before)} to ${formatNumber(c.after)}`,
  "Worksheet.StartedOver": () => "The finished slides were not found, starting over from slide 1",
  "Worksheet.SlideLinksRemoved": () => "Removed the links to other slides in the template",
  "Worksheet.Saved": (c) => `Saved ${fileName(c.path)}`,
  "Worksheet.NothingToCreate": () => "No rows, so no file was created",
  "Row.TextsFilled": (c) =>
    `Filled ${many(c.texts.length, "placeholder")}: ${c.texts.map((t) => `${t.placeholder} ← ${t.column}${skipped(t.skipped)}`).join(", ")}`,
  "Row.TextsMissing": (c) =>
    `No text for ${many(c.texts.length, "placeholder")}, left empty: ${c.texts.map((t) => `${t.placeholder}${skipped(t.skipped)}`).join(", ")}`,
  "Picture.Placed": (c) =>
    `Placed a picture in “${c.shape}” from column “${c.column}”${c.skipped.length ? ", found no face and used the next crop method" : ""}`,
  "Picture.Recovered": (c, { causes }) => `Had to use another way to get a picture for “${c.shape}”: ${causes}`,
  "Picture.Missing": (c, { causes }) =>
    `No picture for “${c.shape}”, ${c.usedFallback ? "used the alternative picture" : "kept the template picture"}: ${causes || "the columns are blank"}`,
  "Row.Done": (c) => `Created slide ${formatNumber(c.slide)}`,
};

export const log = {
  lines,
  error: (problem: string) => `Error: ${problem}`,
  /** The divider where the item went on again. */
  again: (at: string) => `Resumed at ${at}`,
  rows: {
    of: (sheet: string) => `Rows of ${sheet}`,
    name: (row: string) => `Row ${row}`,
    state: { Error: "Error", Processing: "Processing", Done: "Done" },
    stage: {
      None: "Processing",
      Downloading: "Downloading pictures",
      WaitingForNetwork: "Waiting for the network",
      CroppingImage: "Cropping pictures",
      SavingSlide: "Saving",
    },
    goTo: "Go to row",
    goToOf: (sheet: string) => `Go to a row of ${sheet}`,
    range: (from: string | null, to: string) => (from ? `from ${from} to ${to}` : `/ ${to}`),
    notMade: (row: string) => `Row ${row} has not been created yet.`,
    outside: (from: string, to: string) => `Only rows ${from} to ${to} exist.`,
  },
  box: {
    title: "Log",
    none: "No log yet",
    of: (name: string) => `Log of ${name}`,
    expand: "Click to expand",
    expandOf: (name: string) => `Click to expand the log of ${name}`,
    fold: "Collapse",
    foldOf: (name: string) => `Collapse the log of ${name}`,
    copy: "Copy the log",
    copied: "Copied",
    level: { warn: "Warnings", block: "Errors" },
    count: {
      warn: (count: number) => `${formatCount(count)} ${count === 1 ? "warning" : "warnings"} in the log`,
      block: (count: number) => `${formatCount(count)} ${count === 1 ? "error" : "errors"} in the log`,
    },
    goTo: (what: string) => `Go to ${what}`,
    jump: {
      warn: "This log has warnings. Click to go through them.",
      block: "This log has errors. Click to go through them.",
    },
  },
};
