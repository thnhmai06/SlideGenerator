import { formatCount, formatNumber } from "@/lib/format";

/** For heads and totals. */
const many = (count: number, one: string, more = `${one}s`) => `${formatCount(count)} ${count === 1 ? one : more}`;
/** Inside a sentence. */
const some = (count: number, one: string) => `${formatNumber(count)} ${one}${count === 1 ? "" : "s"}`;

/** The screen of New: its workbooks, step 1, step 5 and the footer. */
export const create = {
  title: "New",
  subtitle: "Start a new batch run.",

  path: {
    empty: "Choose a save folder.",
    notFull: (os: string) => `Enter a full path, such as ${os === "windows" ? "D:\\Slides" : "/home/me/Slides"}.`,
    badEnd: "A folder or file name cannot end with a space or a dot.",
    reserved: (name: string) => `Windows does not allow the name “${name}”.`,
    tooLong: "A folder or file name is longer than 255 characters.",
    extension: (extensions: string[]) => `Only ${extensions.map((e) => `.${e}`).join(", ")} files are accepted.`,
    refused: 'A path cannot contain < > " | ? * and a colon can only follow the drive letter.',
    choose: "Choose…",
    change: "Change",
  },

  clearAll: "Clear all",
  name: "Run name",
  nameTip: "A name to tell this run apart from the others.",
  noName: "The run has no name. Enter one.",
  nameTaken: (where: "progress" | "results") =>
    `There is already a run with this name. Rename it, or delete the old run in ${where === "progress" ? "Progress" : "Results"}.`,
  folder: "Save folder",
  folderTip: "Where the presentations are saved.",
  folderRefused: "Cannot write to this folder. Choose another one.",
  format: "File format",
  formatTip: ".pptx: PowerPoint presentation.\n.ppsx: PowerPoint slide show.",
  formatLabel: "Format of the output files",
  localPaths: "Allow pictures from this computer",
  localPathsTip: "Lets cells name picture files on this computer by their local path.",

  books: (count: number) => `Workbooks (${formatCount(count)}):`,
  searchBooks: "Search workbooks",
  noBookMatch: "No matching workbooks.",
  drop: "Drop data workbooks here",
  dropHint: "You can drop several files at once. Supported: .xls, .xlsx, .xltx, .xlsb, .csv, .tsv",
  add: "Add workbook",
  pickTitle: "Choose workbooks",
  pickKind: "Workbooks",
  pickFolderTitle: "Choose the save folder",
  skippedKind: (count: number, names: string[]) =>
    `Skipped ${some(count, "file")} that ${count === 1 ? "is not a workbook" : "are not workbooks"}: ${names.slice(0, 3).join(", ")}${names.length > 3 ? "…" : ""}.`,
  skippedKnown: (count: number) => `Skipped ${some(count, "workbook")} already in the list.`,
  onlyOnce: "A workbook can only be added once per run.",
  reread: (books: number, templates: number) =>
    `Reloaded ${[books ? some(books, "workbook") : "", templates ? some(templates, "template") : ""].filter(Boolean).join(" and ")} after recent changes.`,

  book: {
    path: "Workbook file path",
    openFile: "Open file",
    openFolder: "Open folder",
    copy: "Copy to…",
    remove: (name: string) => `Remove workbook ${name}`,
    taken: (name: string) => `Workbook ${name} is already in the list.`,
    reading: "Reading the file…",
    readingLong: "Reading the file. You can set up other workbooks in the meantime.",
    notFound: "File not found",
    unread: "Cannot read the file",
    needsPassword: "Password required",
    failed: {
      missing: "The file does not exist or cannot be reached.",
      corrupt: "Cannot read this file. It may be damaged or in the wrong format.",
      busy: "The file is locked by another program. Close that program and try again.",
    },
    retry: "Try again",
    summary: (presentations: number, slides: number) =>
      `${many(presentations, "presentation")} · ${many(slides, "slide")}`,
  },

  lock: {
    title: "This file is password-protected.",
    text: "Enter the password to read its worksheets.",
    label: "Workbook password",
    placeholder: "Password",
    unlock: "Unlock",
    wrong: "Incorrect password.",
    show: "Show password",
    hide: "Hide password",
  },

  steps: {
    data: "Data",
    template: "Template",
    texts: "Replace text",
    pictures: "Replace pictures",
    output: "Presentations to create",
  },
  dataSummary: (chosen: number, all: number, rows: number) =>
    `${formatCount(chosen)}/${many(all, "worksheet")} · ${many(rows, "row")}`,

  level: { ok: "OK", warn: "Warning", block: "Problem" },
  means: {
    block: "Must be fixed before the run can start.",
    warn: "The run can start, but the result may not be what you want. Worth a look.",
  },
  warnings: (count: number) => many(count, "warning"),
  problemsCount: (count: number) => many(count, "problem"),

  data: {
    separator: "Separator",
    separators: {
      auto: "Detect automatically",
      comma: "Comma ( , )",
      semicolon: "Semicolon ( ; )",
      tab: "Tab",
      pipe: "Pipe ( | )",
    },
    selectAll: "Select all",
    selectFound: (count: number) => `Select all results (${formatNumber(count)})`,
    search: "Search worksheets",
    sheets: "Worksheets",
    noMatch: "No matching worksheets.",
    noData: "There is no data to continue with.",
    include: (name: string) => `Use worksheet ${name}`,
    rows: (count: number) => some(count, "row"),
    badFilter: "Invalid filter",
    slides: (count: number) => some(count, "slide"),
    skipped: "Skipped",
    orphan: "The data of this worksheet is not used in step 3 or step 4.",
    oneColumn: "Only one column was read. Check the separator above.",
    nameless:
      "The first row does not look like a row of column names. Column names must be in the first row of the worksheet that has content.",
    twice: (names: string) => `Several columns are named ${names}. Only the first one is used.`,
    filter: "Rows to use",
    all: "All",
    range: "Range",
    part: "Parts",
    from: "From",
    to: "To",
    partNumber: "Part",
    partCount: "Number of parts",
    preview: "Preview",
    using: (first: number, last: number, total: number) =>
      `Uses rows ${formatNumber(first)} to ${formatNumber(last)} (total: ${formatNumber(total)}).`,
    noneInRange: "No content in this range. No file will be created.",
    emptySheet: "This worksheet has no content. No file will be created.",
    showing: (count: number) => `Showing the first ${formatNumber(count)} rows used.`,
    previewOf: (name: string) => `Preview of ${name}`,
    rowNumber: "Row number",
    nameLess: "(unnamed)",
    noContent: "No content.",
  },

  output: {
    noRule: "Set up at least one replacement to continue.",
    none: "No presentations will be created.",
    head: (count: number) => `${many(count, "presentation")} to create in this run:`,
    list: "Presentations to create",
    from: "From worksheet",
    goSheet: "Show this worksheet in step 1",
    tooLong: "Path too long",
    goRun: "An active run",
    goRunTip: "Show this worksheet in its run",
    hints: {
      workbookNotFound: "The workbook file was not found. Put it back, or remove this workbook and add another file.",
      templateNotFound: "No template is chosen, or its file was not found. Choose one in step 2.",
      overwritesInput: "The output file is also an input file. Change the save folder or leave this worksheet out.",
      usedByRun: " also writes to this file. Wait for it to finish, or change the save folder.",
      tooLong:
        "The path is longer than 259 characters, so PowerPoint may not open the file. Choose a shorter save folder.",
      willOverwrite: "This file already exists in the folder; the new run will replace it.",
    },
  },

  remove: {
    title: "Remove workbook?",
    confirm: "Remove workbook",
    text: (name: string) => `Remove ${name} from the run.`,
    loses: "The template, filters and replacement rules set for this workbook will be deleted. The file stays on disk.",
  },
  replace: {
    title: "Change workbook?",
    confirm: "Change",
    text: (from: string, to: string) => `Change ${from} to ${to}.`,
    loses: "The template, filters and replacement rules set for this workbook will be deleted.",
  },
  clear: {
    title: "Clear all?",
    titleBooks: "Remove all workbooks?",
    confirm: "Clear all",
    confirmBooks: "Remove workbooks",
    text: "Everything prepared for the run will be deleted.",
    textBooks: "All workbooks and their settings will be removed.",
    undone: "This cannot be undone.",
    onlyBooks: "Only remove the workbooks",
  },
  overwrite: {
    title: (count: number) => `Replace ${some(count, "existing presentation")}?`,
    confirm: "Replace",
    text: "The old presentations are lost as soon as the first slides are saved.",
  },

  copy: {
    title: "Copy settings",
    confirm: "Copy settings",
    intro: (name: string) => `Copy the template, text replacements and picture replacements of ${name} to:`,
    search: "Search by workbook name",
    selectAll: (count: number) => `Select all (${formatNumber(count)})`,
    reading: "reading the file",
    unread: "cannot read the file",
    locked: "password required",
    noTemplate: "no template yet",
    same: "same template",
    replaces: (name: string) => `replaces ${name}`,
    noteSame: ["Same template:", "replaces all the old settings and leaves out columns the workbook does not have."],
    noteOther: ["Different template:", "switches to this template, then does the same."],
    overTitle: "Overwrite old settings?",
    overConfirm: "Overwrite",
    overText: "Some workbooks already have settings. The old ones will be overwritten.",
  },

  footer: {
    books: (count: number) => many(count, "workbook"),
    presentations: (count: number) => many(count, "presentation"),
    slides: (count: number) => many(count, "slide"),
    empty: "No workbooks yet.",
    reading: (count: number) => `Reading ${some(count, "workbook")}…`,
    run: "Run",
    runTip: "Run (Ctrl+Enter)",
  },
};
