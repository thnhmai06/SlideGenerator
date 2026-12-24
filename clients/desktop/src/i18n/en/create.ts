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
    notFull: (os: string) => `A full path is needed, such as ${os === "windows" ? "D:\\Slides" : "/home/me/Slides"}.`,
    badEnd: "The name of a folder or a file cannot end with a space or a dot.",
    reserved: (name: string) => `Windows does not allow the name “${name}”.`,
    tooLong: "The name of a folder or a file is longer than 255 characters.",
    extension: (extensions: string[]) => `Only ${extensions.map((e) => `.${e}`).join(", ")} files are accepted.`,
    refused: 'A path cannot contain < > " | ? * and has a colon only after the drive letter.',
    choose: "Choose…",
    change: "Change",
  },

  clearAll: "Clear all",
  name: "Run name",
  nameTip: "A name that tells this run from the others.",
  noName: "There is no name. Type a name for the run.",
  nameTaken: (where: "progress" | "results") =>
    `There is already a run with this name. Rename it, or delete the old run in ${where === "progress" ? "Progress" : "Results"}.`,
  folder: "Save folder",
  folderTip: "Where the presentations are saved.",
  folderRefused: "Cannot write to this folder. Choose another one.",
  format: "File format",
  formatTip: ".pptx: PowerPoint presentation.\n.ppsx: PowerPoint slide show.",
  formatLabel: "Format of the files to make",
  localPaths: "Allow picture paths on this computer",
  localPathsTip: "Lets pictures be taken from files on this computer, including local paths.",

  books: (count: number) => `Workbooks (${formatCount(count)}):`,
  searchBooks: "Search workbooks",
  noBookMatch: "No workbook matches.",
  drop: "Drop data workbooks here",
  dropHint: "Several files can be dropped. Supported: .xls, .xlsx, .xltx, .xlsb, .csv, .tsv",
  add: "Add workbook",
  pickTitle: "Choose workbooks",
  pickKind: "Workbooks",
  pickFolderTitle: "Choose the save folder",
  skippedKind: (count: number, names: string[]) =>
    `Skipped ${some(count, "file")} that ${count === 1 ? "is not a workbook" : "are not workbooks"}: ${names.slice(0, 3).join(", ")}${names.length > 3 ? "…" : ""}.`,
  skippedKnown: (count: number) => `Skipped ${some(count, "workbook")} already in the list.`,
  onlyOnce: "Each workbook can be added only once to a run.",
  reread: (books: number, templates: number) =>
    `Read ${[books ? some(books, "workbook") : "", templates ? some(templates, "template") : ""].filter(Boolean).join(" and ")} again, saved since.`,

  book: {
    path: "Workbook file path",
    openFile: "Open file",
    openFolder: "Open folder",
    copy: "Copy to…",
    remove: (name: string) => `Remove workbook ${name}`,
    taken: (name: string) => `Workbook ${name} is already in the list.`,
    reading: "Reading the file…",
    readingLong: "Reading the file. You can set up other workbooks meanwhile.",
    notFound: "File not found",
    unread: "Cannot read the file",
    needsPassword: "Password needed",
    failed: {
      missing: "The file does not exist or cannot be reached.",
      corrupt: "Cannot read this file. It may be damaged or in the wrong format.",
      busy: "Another program has the file locked. Close that program and try again.",
    },
    retry: "Try again",
    summary: (presentations: number, slides: number) =>
      `${many(presentations, "presentation")} · ${many(slides, "slide")}`,
  },

  lock: {
    title: "This file has a password.",
    text: "Type the password to read its worksheets.",
    label: "Workbook password",
    placeholder: "Password",
    unlock: "Unlock",
    wrong: "The password is wrong.",
    show: "Show password",
    hide: "Hide password",
  },

  steps: {
    data: "Data",
    template: "Template",
    texts: "Replace text",
    pictures: "Replace pictures",
    output: "Presentations to make",
  },
  dataSummary: (chosen: number, all: number, rows: number) =>
    `${formatCount(chosen)}/${many(all, "worksheet")} · ${many(rows, "row")}`,

  level: { ok: "Fine", warn: "Warning", block: "Problem" },
  means: {
    block: "Has to be fixed before the run can start.",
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
    selectFound: (count: number) => `Select all found (${formatNumber(count)})`,
    search: "Search worksheets",
    sheets: "Worksheets",
    noMatch: "No worksheet matches.",
    noData: "There is no data to go on with.",
    include: (name: string) => `Use worksheet ${name}`,
    rows: (count: number) => some(count, "row"),
    badFilter: "Invalid filter",
    slides: (count: number) => some(count, "slide"),
    skipped: "Skipped",
    orphan: "The data of this worksheet is not used in step 3 or step 4.",
    oneColumn: "Only one column was read. Check the separator above.",
    nameless:
      "The first row does not look like a row of column names. The names have to be in the first row of the worksheet that has content.",
    twice: (names: string) => `Several columns are named ${names}. Only the first one is used.`,
    filter: "Rows to take",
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
    noneInRange: "No content in this range. No file will be made.",
    emptySheet: "This worksheet has no content. No file will be made.",
    showing: (count: number) => `Showing the first ${formatNumber(count)} of the rows used.`,
    previewOf: (name: string) => `Preview of ${name}`,
    rowNumber: "Row number",
    nameLess: "(no name)",
    noContent: "No content.",
  },

  output: {
    noRule: "At least one replacement is needed to go on.",
    none: "No presentation will be made.",
    head: (count: number) => `${many(count, "presentation")} to make in this run:`,
    list: "Presentations to make",
    from: "From worksheet",
    goSheet: "Show this worksheet in step 1",
    tooLong: "Path too long",
    goRun: "A running run",
    goRunTip: "Show this worksheet in its run",
    hints: {
      workbookNotFound: "The workbook file is not there. Put it back, or remove this workbook and add another file.",
      templateNotFound: "No template is chosen, or its file is not there. Choose one in step 2.",
      overwritesInput: "The file to make is also an input file. Change the save folder or leave this worksheet out.",
      usedByRun: " also writes this file. Wait for it to end, or change the save folder.",
      tooLong:
        "The path is longer than 259 characters, so PowerPoint may not open the file. Choose a shorter save folder.",
      willOverwrite: "The file is already in the folder; the new run will replace it.",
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
    titleBooks: "Remove the workbooks?",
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
    locked: "password needed",
    noTemplate: "no template yet",
    same: "same template",
    replaces: (name: string) => `replaces ${name}`,
    noteSame: ["Same template:", "replaces all the old settings, without the columns that workbook does not have."],
    noteOther: ["Different template:", "switches to this template, then does the same."],
    overTitle: "Overwrite old settings?",
    overConfirm: "Overwrite",
    overText: "Some workbooks already have settings. The old ones will be overwritten.",
  },

  footer: {
    books: (count: number) => many(count, "workbook"),
    presentations: (count: number) => many(count, "presentation"),
    slides: (count: number) => many(count, "slide"),
    empty: "No workbook yet.",
    reading: (count: number) => `Reading ${some(count, "workbook")}…`,
    run: "Run",
    runTip: "Run (Ctrl+Enter)",
  },
};
