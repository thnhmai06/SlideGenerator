/** What crosses the pipe, as `daemon/PROTOCOL.md` describes it. `contract.test.ts` checks it against the daemon's examples. */

export type Name = string;
/** ISO 8601. */
export type Time = string;

// #region Runs

export type Status = "Pending" | "Running" | "Paused" | "Complete" | "Failed" | "Cancelled";
export type Outcome = "Accepted" | "NotAllowed" | "NotFound";

export type WorksheetName = { workbook: Name; worksheet: Name };
export type WorksheetRef = { run: Name; workbook: Name; worksheet: Name };
export type At = { run: Name; workbook: Name | null; worksheet: Name | null; row: number | null };

export type Worksheet = {
  name: Name;
  /** The name of the sheet in the workbook. */
  source: string;
  /** The path of the result. */
  presentation: string;
  status: Status;
  order: number | null;
  current: number;
  total: number | null;
  warnings: number;
  finished: Time | null;
  error: Problem | null;
};
export type WorkbookHead = { name: Name; path: string; status: Status; warnings: number };
export type Workbook = WorkbookHead & { worksheets: Worksheet[] };
export type RunHead = {
  name: Name;
  status: Status;
  order: number | null;
  created: Time;
  finished: Time | null;
  saveFolder: string;
  logPath: string;
  warnings: number;
};
export type Run = RunHead & { workbooks: Workbook[] };

// #endregion

// #region Making presentations

export type WorkbookFile = { path: string; password?: string; separator?: string };
export type RowFilter =
  | { mode: "All" }
  | { mode: "IndexRange"; start: number; end: number }
  | { mode: "PartitionBlock"; partitionIndex: number; partitionCount: number };
export type Point = { x: number; y: number };
export type AnchorType =
  "Image" | "Face" | "Eyes" | "LeftEye" | "RightEye" | "Nose" | "Mouth" | "LeftMouth" | "RightMouth";
export type InterestType = "Attention" | "Entropy" | "Low" | "High" | "All";
export type Crop =
  | { type: "Anchor"; anchorRatio: Point; pivot: Point; anchorType: AnchorType }
  | { type: "Interest"; interestType: InterestType };

export type Source = { workbook: WorkbookFile; worksheet: string; usedColumns?: string[]; rowFilter?: RowFilter };
export type TextInstruction = { placeholders: string[]; columns: string[] };
export type ImageInstruction = { shapes: string[]; columns: string[]; crops: Crop[]; fallbackImagePath?: string };
export type Mapping = {
  sources: Source[];
  template: { path: string; slide: number };
  texts: TextInstruction[];
  images: ImageInstruction[];
  fillNotes: boolean;
};
export type GenerationRequest = {
  name: string;
  saveFolder: string;
  presentationType: "Pptx" | "Ppsx";
  allowLocalPaths: boolean;
  recipe: { mappings: Mapping[] };
};

export type CompiledWorksheet = {
  workbook: string;
  worksheet: string;
  presentation: string;
  rows: number | null;
  problems: Problem[];
  warnings: Problem[];
};
export type Compilation = { problems: Problem[]; worksheets: CompiledWorksheet[] };

// #endregion

// #region Documents

export type SheetSummary = { name: string; rows: number; headers: string[] };
export type PreviewRow = { row: number; values: string[] };
export type ShapeSummary = { name: string; x: number; y: number; width: number; height: number };
export type SlideSummary = {
  slide: number;
  width: number;
  height: number;
  placeholders: string[];
  notePlaceholders: string[];
  shapes: ShapeSummary[];
};
export type SlidePreview = { slide: number; path: string | null; error: Problem | null };

// #endregion

// #region Settings, updates, the daemon

export type Settings = {
  performance: { maxConcurrentWorksheets: number };
  network: {
    proxy: { useProxy: boolean; proxyAddress: string; domain: string; username: string; password: string };
    /** Seconds. */
    retry: { maxRetries: number; timeout: number; maxRetryDelay: number };
    maxDownloadBytes: number;
    /** 0: unlimited. */
    maxBytesPerSecond: number;
  };
  preview: { fallbackFont: string };
  update: { autoUpdate: boolean };
};
export type DeepPartial<T> = { [K in keyof T]?: T[K] extends object ? DeepPartial<T[K]> : T[K] };

export type Release = {
  version: string;
  date: Time | null;
  size: number;
  added: string[];
  changed: string[];
  deprecated: string[];
  removed: string[];
  fixed: string[];
  security: string[];
};
export type UpdateState = {
  status: "Idle" | "Checking" | "UpToDate" | "Available" | "Downloading" | "RestartRequired" | "Failed";
  lastChecked: Time | null;
  release: Release | null;
  downloaded: number;
  error: Problem | null;
};
export type DaemonInfo = { version: string; releasedAt: Time; logPath: string; folder: string };

// #endregion

// #region Problems

type InFile = { path: string };
type InWorksheet = { path: string; worksheet: string };
type OnSlide = { path: string; slide: number };
/** `column` is `null` for the fallback picture, which no cell names. */
type FromCell = { column: string | null; source: string };

type ProblemData = {
  "Workbook.NotFound": InFile;
  "Workbook.Locked": InFile;
  "Workbook.Corrupt": InFile;
  "Workbook.PasswordRequired": InFile;
  "Workbook.WrongPassword": InFile;
  "Workbook.NoRows": InFile;
  "Worksheet.NotFound": InWorksheet;
  "Worksheet.InvalidRowFilter": InWorksheet;
  "Worksheet.NoRows": InWorksheet;
  "Worksheet.ColumnNotFound": InWorksheet & { column: string };
  "Worksheet.DuplicateColumn": InWorksheet & { column: string };
  "Template.NotFound": InFile;
  "Template.Locked": InFile;
  "Template.Corrupt": InFile;
  "Template.PasswordProtected": InFile;
  "Template.InvalidSlide": OnSlide;
  "Template.NothingToReplace": OnSlide;
  "Template.ShapeNotFound": OnSlide & { shape: string };
  "Template.PlaceholderNotFound": OnSlide & { placeholder: string };
  "Template.Changed": OnSlide;
  "Presentation.Locked": InFile;
  "Presentation.FolderNotWritable": InFile;
  "Presentation.OverwritesInput": InFile;
  "Presentation.UsedByAnotherRun": InFile;
  "Presentation.WillOverwrite": InFile;
  "Picture.LinkUnreachable": FromCell & { status: number | null };
  "Picture.NotAPicture": FromCell;
  "Picture.TooLarge": FromCell;
  "Picture.PathNotFull": FromCell;
  "Picture.CropFailed": FromCell;
  "Picture.ProcessingFailed": FromCell;
  "Picture.FallbackNotFound": InFile;
  "Generation.NameMissing": object;
  "Generation.NameTaken": { name: string };
  "Generation.CompileFailed": Compilation;
  "Settings.OutOfRange": { fields: string[] };
  "Update.CheckFailed": object;
  "Update.DownloadFailed": object;
  "Protocol.UnknownMessage": object;
  "Protocol.InvalidBody": object;
  "Daemon.DiskFull": InFile;
  "Daemon.NotWritable": InFile;
  "Daemon.Failed": object;
};
/** Every problem this version knows, by its type. */
export type Problems = { [T in keyof ProblemData]: { type: T; message: string } & ProblemData[T] };
/** A newer daemon may send a type that is not listed: text for a problem needs a fallback on `message`. */
export type Problem = Problems[keyof Problems];

// #endregion

// #region Logs

export type Level = "Trace" | "Debug" | "Information" | "Warning" | "Error" | "Critical";

/** A column that gave no text: blank, or with an error of Excel such as `#N/A`. */
export type SkippedColumn = { column: string; error: string | null };

type ContentData = {
  "Run.Started": { worksheets: number };
  "Run.Paused": object;
  "Run.Resumed": object;
  "Run.Stopped": object;
  "Run.Finished": { worksheets: number; warnings: number; failed: number };
  "Run.NetworkLost": object;
  "Run.NetworkBack": object;
  "Workbook.Opened": object;
  "Worksheet.Waiting": object;
  "Worksheet.Started": object;
  "Worksheet.Resumed": object;
  "Worksheet.Paused": object;
  "Worksheet.Stopped": object;
  "Worksheet.Read": { rows: number };
  "Worksheet.RowsChanged": { before: number; after: number };
  "Worksheet.StartedOver": object;
  "Worksheet.SlideLinksRemoved": object;
  "Worksheet.Saved": { path: string };
  "Worksheet.NothingToCreate": object;
  "Row.TextsFilled": { texts: { placeholder: string; column: string; skipped: SkippedColumn[] }[] };
  "Row.TextsMissing": { texts: { placeholder: string; skipped: SkippedColumn[] }[] };
  "Picture.Placed": { shape: string; column: string; crop: Crop | null; skipped: Crop[] };
  "Picture.Recovered": { shape: string; causes: Problem[] };
  "Picture.Missing": { shape: string; usedFallback: boolean; causes: Problem[] };
  "Row.Done": { slide: number };
};
export type Contents = { [T in keyof ContentData]: { type: T } & ContentData[T] };
export type Content = Contents[keyof Contents];

export type LogLine = {
  number: number;
  timestamp: Time;
  level: Level;
  at: At;
  attempt: number;
  /** `null`: a technical line. */
  content: Content | Problem | null;
  message: string;
  error: string | null;
};
export type SystemLine = { number: number; timestamp: Time; level: Level; message: string; error: string | null };

// #endregion

// #region Messages

type Nothing = Record<string, never>;
type Runs = { runs: Name[] };
type Worksheets = { worksheets: WorksheetRef[] };
type RunOutcomes = { run: Name; outcome: Outcome }[];
type WorksheetOutcomes = (WorksheetRef & { outcome: Outcome })[];

/** Every request and its answer. */
type Messages = {
  "run.list": [Nothing, { revision: number; runs: Run[] }];
  "run.pause": [Runs, RunOutcomes];
  "run.resume": [Runs, RunOutcomes];
  "run.stop": [Runs, RunOutcomes];
  "run.delete": [Runs, RunOutcomes];
  "run.reorder": [{ runs: Name[]; before: Name | null }, Outcome];
  "run.worksheet.pause": [Worksheets, WorksheetOutcomes];
  "run.worksheet.resume": [Worksheets, WorksheetOutcomes];
  "run.worksheet.stop": [Worksheets, WorksheetOutcomes];
  "run.worksheet.delete": [Worksheets, WorksheetOutcomes];
  "run.worksheet.reorder": [{ run: Name; worksheets: WorksheetName[]; before: WorksheetName | null }, Outcome];
  "generation.compile": [GenerationRequest, Compilation];
  "generation.run": [GenerationRequest, { run: Name }];
  "document.workbook.summarize": [WorkbookFile, { sheets: SheetSummary[] }];
  "document.workbook.previewRows": [
    { workbook: WorkbookFile; worksheet: string; rowFilter: RowFilter },
    { total: number; rows: PreviewRow[] },
  ];
  "document.template.summarize": [{ path: string }, { slides: SlideSummary[] }];
  "document.template.previewSlides": [{ path: string; slides: number[] }, SlidePreview[]];
  "settings.get": [Nothing, { revision: number; settings: Settings }];
  "settings.getDefaults": [Nothing, Settings];
  "settings.update": [DeepPartial<Settings>, Nothing];
  "update.get": [Nothing, { revision: number; update: UpdateState }];
  "update.check": [Nothing, Nothing];
  "update.download": [Nothing, Nothing];
  "daemon.getInfo": [Nothing, DaemonInfo];
  "daemon.shutdown": [Nothing, Nothing];
};
export type Requests = { [M in keyof Messages]: Messages[M][0] };
export type Replies = { [M in keyof Messages]: Messages[M][1] };

type Changed<T> = T & { revision: number; timestamp: Time };
type Told<T> = T & { timestamp: Time };

export type Events = {
  "run.added": Changed<{ run: Run }>;
  "run.changed": Changed<{ run: RunHead }>;
  "run.deleted": Changed<{ run: Name }>;
  "run.reordered": Changed<{ runs: Name[] }>;
  "run.logged": Told<{ run: Name; line: LogLine }>;
  "run.workbook.changed": Changed<{ run: Name; workbook: WorkbookHead }>;
  "run.workbook.deleted": Changed<{ run: Name; workbook: Name }>;
  "run.worksheet.changed": Changed<{ run: Name; workbook: Name; worksheet: Worksheet }>;
  "run.worksheet.deleted": Changed<WorksheetRef>;
  "run.worksheet.reordered": Changed<{ run: Name; worksheets: WorksheetName[] }>;
  "run.row.progressed": Told<
    WorksheetRef & {
      row: number;
      slide: number | null;
      status: "Processing" | "Done";
      stage: "None" | "Downloading" | "WaitingForNetwork" | "CroppingImage" | "SavingSlide";
    }
  >;
  "settings.changed": Changed<{ settings: Settings }>;
  "update.changed": Changed<{ update: UpdateState }>;
  "daemon.logged": Told<{ line: SystemLine }>;
};

// #endregion
