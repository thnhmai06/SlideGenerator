# Talking to the daemon

This document is for authors of a SlideFiller client in any language. A C# client can use `SlideFiller.Client`
(`DaemonClient`), which connects, sends every request and delivers every event. Reading the state again after a lost
connection is left to you.

The daemon is one background process per user. It owns the runs and the settings. Any number of clients can connect at
the same time, every client receives every event, and a client that disconnects does not affect a run.

## The ideas

**The daemon decides, a client shows.** Order, status, progress and counting happen in the daemon. A client sends what the
user did and draws what the daemon says. With two windows open, or after a crash, only one place knows the truth. When the
user drags a file up, the client sends "put this worksheet before that one". It does not send a list of new positions, because
its list may already be old. Searching and filtering stay in the client, since they change only what one window shows.

**Shared state arrives by event, a passing question gets an answer.** If several clients were open, would they all show
it? Then it arrives as an event, like a server-sent event. What one client wants for a moment, such as a preview, is a
request with an answer, like REST. Sending everything by event would force the daemon to remember what each client is
looking at. So the reply to a command only says whether it was accepted, and what changed arrives as events, also to the
client that asked.

**Whatever events keep up to date can also be read whole.** `run.list`, `settings.get` and `update.get` give the full
state. You use them at the first connection and after losing it, so there is one way to get the state and it is used every
day. The daemon sends no snapshot event at connection, which would be a second way to do the same thing.

**Who it is, where it stands and how urgent it is are three things.** A run, a workbook and a worksheet are known by
their names, which never change. An address reads from the oldest ancestor down: `{run, workbook, worksheet, row}`.
`order` says how urgent it is, and the user changes it at any time. An index that also meant priority would change its
meaning when the user drags, and a command on its way would hit another worksheet.

A name is unique inside its parent only. The user names a run. A workbook is named after its file without the extension,
and a worksheet after its sheet; when one run holds two workbooks of one name, or one sheet twice, the later ones are
`DiemHK2 (1)` or `Lop10A (1)`. Names are told apart composed the same way (NFC) and ignoring case, in events as in
requests. The name of a run is also taken by any name that would give the same folder (`a?b` and `a*b`), and it is free
again only when a deleted run has stopped and its log and cache are gone.

**Order is priority.** The list the user sees is the queue. The worksheets at the top run.

**Data, not sentences.** An error or a log line is a type with data, and you write the sentence in your user's language.
Each one also carries `message`, one English sentence, for whoever reads the log in a text editor. Given `Workbook.Locked`
with a path, one client writes "DiemHK2.xlsx đang mở trong chương trình khác", another writes it in English, and neither
searches in text.

**The log file is the record.** The daemon writes the log of a run to a file and tells you where it is. You read the file
yourself. The state of each finished row comes from there, so no request pages through rows.

## Connecting

The daemon listens on a named pipe called `SlideFiller-{hash}`, where `{hash}` is the first 16 characters of the
lowercase hexadecimal SHA-256 of the operating system user name in UTF-8. The hash keeps different user names apart and
the socket path short.

| System | Address |
|---|---|
| Windows | `\\.\pipe\SlideFiller-{hash}` |
| Linux, macOS | Unix socket `CoreFxPipe_SlideFiller-{hash}` in the temp folder: `$TMPDIR` when set, else `/tmp` |

On Windows the pipe can be missing or busy for a moment while the daemon accepts another client, so repeat a failed
attempt for a few seconds before you conclude that nothing listens.

Only the same user may connect. `SlideFiller serve --pipe <name>` makes the daemon listen on another name, which is useful
for tests. Set `SLIDEFILLER_USER_PATH` to another folder as well, or both daemons share one database.

If nothing listens, start `SlideFiller serve` detached and try again every few hundred milliseconds. A daemon that finds
another one running exits with code 0, so starting it twice is harmless. After `daemon.shutdown` the old process may
still be saving its work when the new one starts, and the new one then exits. A client that restarts the daemon waits for
the old process to exit, or starts the daemon again while it retries.

The daemon stops by itself after 5 minutes with no client and no running run.

## Frames

Each message is a 4-byte big-endian length followed by that many bytes of UTF-8 JSON. The JSON is JSON-RPC 2.0 with
positional parameters.

A request calls the method `send` with the message name and its body. The body is an object, `{}` when the message has no
fields:

```json
{"jsonrpc":"2.0","id":1,"method":"send","params":["run.pause",{"runs":["Diem HK2"]}]}
```

The answer carries the same `id` and either `result` or `error`. Answers may arrive in another order than the requests.

An event is a notification without `id`. It can arrive at any moment, also between a request and its answer:

```json
{"jsonrpc":"2.0","method":"event","params":["run.deleted",{"revision":12,"run":"01a28523-57a1-79ed-9600-dce19da8e3c8","timestamp":"2026-12-17T17:55:23.16+00:00"}]}
```

A broken frame ends the connection. So does falling 10,000 events behind: read all the time, also while you wait for an
answer.

## Conventions

- Field names are camelCase and enum values PascalCase strings. Times are ISO 8601.
- A name is a plain string. Addresses are flat: `"worksheet": "Lop10C"`.
- A field marked `?` may be left out of a request. In a reply or an event every field is present, and `null` means that
  there is no value.
- Paths are absolute. A path that is not is refused.
- Ignore events and fields you do not know, so that a newer daemon keeps working with your client. The daemon refuses
  unknown messages.
- Every event has a `timestamp`.

The shapes below use TypeScript notation because it is short.

## Shared types

```ts
type Name = string
type Time = string

type WorksheetName = { workbook: Name, worksheet: Name }   // inside one run
type WorksheetRef = { run: Name, workbook: Name, worksheet: Name }
type At = { run: Name, workbook: Name | null, worksheet: Name | null, row: number | null }

type Status = "Pending" | "Running" | "Paused" | "Complete" | "Failed" | "Cancelled"
type Outcome = "Accepted" | "NotAllowed" | "NotFound"

type Run = {
  name: Name, status: Status,
  order: number | null,                     // null: it is not in the queue
  created: Time, finished: Time | null,
  saveFolder: string, logPath: string,
  warnings: number,                         // the sum of its worksheets
  workbooks: Workbook[]
}
type Workbook = {
  name: Name, path: string, status: Status,
  warnings: number,                         // the sum of its worksheets
  worksheets: Worksheet[]
}
type Worksheet = {
  name: Name,
  source: string,                           // the name of the sheet in the workbook
  presentation: string,                     // the path of the result
  status: Status, order: number | null,
  current: number, total: number | null,    // rows made and to make, see below
  warnings: number, finished: Time | null,
  error: Problem | null                     // why it is Failed
}
```

`total` is known from the start: it is the number of rows counted when the run was made, also for a worksheet that
is waiting or was paused before its first start. Once the worksheet has read the rows itself, the number it read
counts, and it differs when the workbook changed in between. It is `null` only for a worksheet of a run stored by
an earlier build, until it reads its rows.

`order` is for comparing: a smaller number comes first. Numbers may have gaps, so do not count with them.

`error` is stored. It is still there after a restart of the daemon, and it is cleared when the worksheet goes on.

## Status

| Status of a worksheet | Meaning | How it goes on |
|---|---|---|
| `Pending` | It waits for a place | by itself |
| `Running` | It is being made | |
| `Paused` | The user, a stop of the daemon or a crash paused it | the user resumes it |
| `Failed` | It cannot go on; `error` says why | the user repairs the cause and resumes it |
| `Complete` | The presentation has all its slides, or there was nothing to make | |
| `Cancelled` | The user stopped it; the finished slides stay in the presentation, and `current` says how many | |

`Pending` goes on by itself. `Paused` waits for the user. Never show one as the other.

The status of a workbook and of a run follows from their worksheets. The first line that fits counts: some worksheet is `Running`,
then `Pending`, then `Paused`, then `Failed`, then `Cancelled`. It is `Complete` only when every worksheet is.

## Reading runs

```ts
run.list  {}  ->  { revision: number, runs: Run[] }
```

Every run with its whole tree. There is no filter. Rows are not in the tree: the finished ones are lines of the log file.

```mermaid
flowchart LR
    R["run: Bảng điểm HK2"] --> W["workbook: DiemHK2.xlsx"]
    W --> A["worksheet: Lop10A, Complete"]
    W --> B["worksheet: Lop10B, Running"]
    W --> C["worksheet: Lop10C, Pending, 9 of 32"]
    C -.-> S["rows 1 to 9: log file"]
```

## Commands on runs and worksheets

```ts
run.pause | resume | stop | delete
  { runs: Name[] }  ->  { run: Name, outcome: Outcome }[]

run.worksheet.pause | resume | stop | delete
  { worksheets: WorksheetRef[] }  ->  { run: Name, workbook: Name, worksheet: Name, outcome: Outcome }[]

run.reorder            { runs: Name[], before: Name | null }              ->  Outcome
run.worksheet.reorder  { run: Name, worksheets: WorksheetName[], before: WorksheetName | null }  ->  Outcome
```

The daemon judges every item on its own and answers in the order of the request. One refused item does not affect the
others. There is no command for a workbook: send all its worksheets.

| Command | Accepted for a worksheet that is | Accepted for a run that has |
|---|---|---|
| pause | `Pending`, `Running` | such a worksheet |
| resume | `Paused`, `Failed` | such a worksheet |
| stop | `Pending`, `Running`, `Paused`, `Failed` | such a worksheet |
| delete | `Complete`, `Failed`, `Cancelled` | any status: a run that is not over is stopped first |

- `NotFound`: the name is unknown, or the address does not fit together (the worksheet is not in that workbook or that run).
- `Accepted` means that the daemon took the command, not that the work already stopped. Events tell the rest. Only
  `run.delete` answers after the runs have stopped and their names are free, which can take as long as the slide under way.
- Stopping saves the finished slides first. Stopping and deleting never delete a presentation, whether it is complete or not.
- Deleting removes the item from the lists. A deleted run takes its log file and its picture cache with it, and stays
  deleted after a restart.
- Deleting the last worksheet of a workbook deletes the workbook, and deleting the last worksheet of a run deletes the run. The
  events follow from the inside out: `run.worksheet.deleted`, `run.workbook.deleted`, `run.deleted`.
- A worksheet makes its presentation under the final name from the first save on, which comes about half a minute after
  it starts, or when it pauses, stops or ends before that. An older file of that name stays until then. While the
  worksheet is `Running` the daemon holds the file: on Windows no other program can open it, elsewhere none should. In any
  other status it can be opened and edited, and it holds the slides that are saved.
- A resumed worksheet counts the slides in the file and goes on after them, also when the user added or removed some. Without
  a file it begins at slide 1.

Reordering:

- The named items move together, in the order given, to just before `before`. `null` puts them at the end. When the order
  is A, B, C, D, then `{"runs": ["C", "D"], "before": "A"}` gives C, D, A, B.
- It is all or nothing. An unknown name gives `NotFound`. An item without a place in the queue, or a `before` that is one of
  the moved items, gives `NotAllowed`. Either way nothing moves.
- To drag a workbook, send all its worksheets. A workbook stands where its first worksheet stands.

## Making presentations

```ts
type GenerationRequest = {
  name: string, saveFolder: string, presentationType: "Pptx" | "Ppsx",
  allowLocalPaths: boolean,
  recipe: { mappings: Mapping[] }
}
type Mapping = {
  sources: { workbook: WorkbookFile, worksheet: string,
             usedColumns?: string[], rowFilter?: RowFilter }[],
  template: { path: string, slide: number },                 // slide from 1
  texts:  { placeholders: string[], columns: string[] }[],
  images: { shapes: string[], columns: string[], crops: Crop[], fallbackImagePath?: string }[],
  fillNotes: boolean                                         // replace placeholders in the speaker notes too
}
type WorkbookFile = { path: string, password?: string, separator?: string }
                             // separator of a .csv; left out: found among , ; | and tab
type RowFilter =
  | { mode: "All" }
  | { mode: "IndexRange", start: number, end: number }       // rows, from 1, both included
  | { mode: "PartitionBlock", partitionIndex: number, partitionCount: number }  // index from 0
type Point = { x: number, y: number }
type Crop =
  | { type: "Anchor", anchorRatio: Point, pivot: Point,
      anchorType: "Image" | "Face" | "Eyes" | "LeftEye" | "RightEye"
                | "Nose" | "Mouth" | "LeftMouth" | "RightMouth" }
  | { type: "Interest", interestType: "Attention" | "Entropy" | "Low" | "High" | "All" }
// A crop only cuts a picture to the proportions of its shape: the resolution stays. Every picture goes into
// the presentation as a PNG without metadata.

type CompiledWorksheet = {
  workbook: string, worksheet: string, presentation: string,
  rows: number | null,                                       // after the filter; null when unreadable
  problems: Problem[],                                       // block the run
  warnings: Problem[]                                        // do not
}
type Compilation = {
  problems: Problem[],                   // of the whole run: Generation.NameMissing, Generation.NameTaken
  worksheets: CompiledWorksheet[]
}

generation.compile  GenerationRequest  ->  Compilation
generation.run      GenerationRequest  ->  { run: Name }
```

- `generation.compile` answers "if I started now, which presentations would be made and what is in the way?". It creates nothing
  and remembers nothing. It returns one item for each chosen worksheet, in the order of the recipe, with all its problems.
- `generation.run` compiles again, because files may have changed since. If any item has a problem, or the run has one, it starts
  nothing and fails with `Generation.CompileFailed`, which carries both lists. Otherwise it starts the run and returns its
  name. Of two clients asking for one name, one gets it.
- The daemon does not watch files or remember a form. It becomes responsible at `generation.run`, with the input it gets
  there.
- The new run is last in the queue. Its input is stored, so later changes to the form do not touch it.
- When the connection breaks after you sent `generation.run`, do not send it again. Look in `run.list`.

## Reading documents for the form

```ts
document.workbook.summarize      WorkbookFile
  -> { sheets: { name: string, rows: number, headers: string[] }[] }

document.workbook.previewRows    { workbook: WorkbookFile, worksheet: string, rowFilter: RowFilter }
  -> { total: number, rows: { row: number, values: string[] }[] }

document.template.summarize  { path: string }
  -> { slides: { slide: number, width: number, height: number,
                 placeholders: string[], notePlaceholders: string[],
                 shapes: { name: string, x: number, y: number, width: number, height: number }[] }[] }

document.template.previewSlides  { path: string, slides: number[] }
  -> { slide: number, path: string | null, error: Problem | null }[]
```

- `previewRows` returns at most 20 rows, those the filter keeps. `total` is how many it keeps. `row` is the number in
  the worksheet, header not counted, not in the filtered list. It is the `row` of the log and of `run.row.progressed`. `values` follow the order of `headers`.
- `shapes` are those that can take a picture, listed from back to front. Sizes and positions are pixels at 96 dpi.
- `placeholders` come from every text box of the slide: shapes, cells of tables, SmartArt graphics, and the titles, labels
  and text boxes of charts. `notePlaceholders` come from the speaker notes and are filled only with `fillNotes`. Both are
  names without braces. The names of the series and categories of a chart are data, and are not read or filled.
- A text that is not well formed, such as `{{#a}}` without `{{/a}}`, stays on the slide as it is written.
- The made slides keep the speaker notes, filled or as written. They have no comments.
- `previewSlides` answers with the path of a PNG for each slide. One slide that cannot be drawn does not spoil the others.
- A file that cannot be read fails the whole request with a `Workbook.*` or `Template.*` problem.

| Use | Extensions |
|---|---|
| Workbook | `.xls`, `.xlsx`, `.xltx`, `.xlsb`, `.csv`, `.tsv` |
| Template | `.pptx`, `.potx` |
| Presentation | `.pptx`, `.ppsx` |

Another extension gives `Protocol.InvalidBody`.

## Settings

```ts
type Settings = {
  performance: { maxConcurrentWorksheets: number },
  network: {
    proxy: { useProxy: boolean, proxyAddress: string, domain: string, username: string, password: string },
    retry: { maxRetries: number, timeout: number, maxRetryDelay: number },     // seconds
    maxDownloadBytes: number, maxBytesPerSecond: number                        // 0: unlimited
  },
  preview: { fallbackFont: string },
  update: { autoUpdate: boolean }                                              // true by default
}

settings.get          {}                 ->  { revision: number, settings: Settings }
settings.getDefaults  {}                 ->  Settings
settings.update       Partial<Settings>  ->  {}
```

- `settings.update` takes only what changed, on every level. `{"performance": {"maxConcurrentWorksheets": 3}}` leaves the rest
  as it is, so two clients that edit different fields do not undo each other's work.
- Values out of range are refused with `Settings.OutOfRange`, which names every bad field by its path
  (`"performance.maxConcurrentWorksheets"`), and nothing is stored. `maxConcurrentWorksheets` and `timeout` are at least 1, all other
  numbers at least 0. An unknown field gives `Protocol.InvalidBody`.
- To restore the defaults, send what `settings.getDefaults` answers to `settings.update`.
- A settings file that cannot be read is left as it is: the daemon runs on the defaults, and `settings.update` answers
  `Daemon.Failed` until the file can be read again. A file that is not valid JSON is replaced by the defaults.
- `settings.changed` and `settings.get` carry the proxy password. The pipe is open only to the same user.

## Updates of the app

```ts
type UpdateState = {
  status: "Idle" | "Checking" | "UpToDate" | "Available" | "Downloading" | "RestartRequired" | "Failed",
  lastChecked: Time | null,
  release: { version: string, date: Time | null, size: number,
             added: string[], changed: string[], deprecated: string[],
             removed: string[], fixed: string[], security: string[] } | null,
  downloaded: number,                       // bytes
  error: Problem | null
}

update.get       {}  ->  { revision: number, update: UpdateState }
update.check     {}  ->  {}
update.download  {}  ->  {}
```

- `check` and `download` answer at once, and the result arrives as `update.changed`. Asking for what is already going on,
  or for a download when nothing is available, does nothing.
- With `autoUpdate` on, the daemon checks and downloads by itself. It never applies an update and never restarts anything.
- The lists are the groups of [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), in the language of the release. A
  group the release does not have is an empty list. `date` is `null` when the notes have none.
- A copy that was not packaged, such as one started from the source, stays `Idle`.
- `RestartRequired` means that the update is downloaded and the next opening of the app has it. To restart, send
  `daemon.shutdown`, wait until the daemon has exited, close your app and open it again.

## The daemon

```ts
daemon.getInfo   {}  ->  { version: string, releasedAt: Time, logPath: string, folder: string }
daemon.shutdown  {}  ->  {}
```

`version` is the version number alone. `logPath` is the log file of the current run of the daemon, and `folder` is the
SlideFiller folder of the user, which holds everything the daemon stores.

At start a damaged database is deleted and a new one is made, so `run.list` is empty. The logs and unfinished work of its
runs go too, and finished presentations stay. A stored run that
cannot be read is left out of `run.list`, and a new run of its name replaces it. Both are lines of the daemon's log.

`daemon.shutdown` pauses the runs, saves and exits. The pipe
may close before the answer arrives, which counts as success. Paused runs are still there at the next start, and none
resumes by itself.

## Events

```ts
"run.added"             { revision, run: Run }                      // the whole tree
"run.changed"           { revision, run: Run without workbooks }
"run.deleted"           { revision, run: Name }
"run.reordered"         { revision, runs: Name[] }                            // the whole queue
"run.logged"            { run: Name, line: LogLine }

"run.workbook.changed"  { revision, run: Name, workbook: Workbook without worksheets }
"run.workbook.deleted"  { revision, run: Name, workbook: Name }

"run.worksheet.changed"    { revision, run: Name, workbook: Name, worksheet: Worksheet }
"run.worksheet.deleted"    { revision, run: Name, workbook: Name, worksheet: Name }
"run.worksheet.reordered"  { revision, run: Name, worksheets: WorksheetName[] } // the whole queue of the run

"run.row.progressed"  { run: Name, workbook: Name, worksheet: Name, row: number, slide: number | null,
                               status: "Processing" | "Done",
                               stage: "None" | "Downloading" | "WaitingForNetwork" | "CroppingImage" | "SavingSlide" }

"settings.changed"           { revision, settings: Settings }
"update.changed"             { revision, update: UpdateState }
"daemon.logged"         { line: SystemLine }
```

- `changed` carries the whole row after the change, never a difference. Replace what you have.
- On `run.reordered` and `run.worksheet.reordered`, give each listed item its position in the list, from 1, as its
  `order`.
- Progress may skip numbers: `current` may go from 14 to 17. A change of status is never skipped.
- One change of a worksheet is told for the worksheet, then its workbook, then its run.
- `run.row.progressed` is about the row being made right now. It is not stored, so it has no `revision`. When a
  worksheet stops being `Running`, forget its unfinished row.
- `row` is the row of the worksheet, and `slide` the slide it became, known once the row is `Done`.

## Revision, connecting and losing the connection

`revision` grows with every change. The runs (with workbooks and worksheets), the settings and the update state each have their
own, and each starts over when the daemon starts. A state read with revision *n* holds every change up to *n* and none
after it, and events arrive in the order of their revisions.

When you connect, for the first time or again:

1. Start reading and keep the events you get.
2. Ask `run.list`, `settings.get`, `update.get` and `daemon.getInfo`.
3. Draw from the answers, apply the kept events whose `revision` is larger, and drop the others.
4. Read again the log files you have open.
5. Repeat the compile you are showing.
6. Never send again a command whose answer you did not get.

```mermaid
sequenceDiagram
    participant C as Client
    participant D as Daemon
    C->>D: connect
    D-->>C: event, revision 41 (kept)
    C->>D: run.list
    D-->>C: event, revision 42 (kept)
    D->>C: the whole tree, revision 42
    Note over C: draws the tree, drops 41 and 42
    D-->>C: event, revision 43
    Note over C: applies 43
```

## Errors and problems

A failed request answers a JSON-RPC error whose `data` is a `Problem`.

| Error code | Meaning |
|---|---|
| 1001 | Unknown message name (`Protocol.UnknownMessage`) |
| 1002 | The body does not fit the message (`Protocol.InvalidBody`) |
| 1003 | Everything else; `data` says what |

```ts
type Problem = { type: string, message: string, ...data of the type }
```

The same type is used for the error of a worksheet, for a finding of the compiler and in the log. A type you do not know still
has its `type` and `message`.

| Type | Data | Meaning |
|---|---|---|
| `Workbook.NotFound` | `path` | It does not exist or cannot be reached |
| `Workbook.Locked` | `path` | Another program holds it |
| `Workbook.Corrupt` | `path` | It cannot be read as a workbook |
| `Workbook.PasswordRequired` | `path` | It needs a password and none was given |
| `Workbook.WrongPassword` | `path` | The password does not open it |
| `Workbook.NoRows` | `path` | None of its chosen worksheets has a row |
| `Worksheet.NotFound` | `path`, `worksheet` | The workbook has no such worksheet |
| `Worksheet.InvalidRowFilter` | `path`, `worksheet` | The filter makes no sense, such as an end before its start |
| `Worksheet.NoRows` | `path`, `worksheet` | This worksheet has no row, and others of its workbook do |
| `Worksheet.ColumnNotFound` | `path`, `worksheet`, `column` | The worksheet has none of the columns of a text or image instruction; one finding for each |
| `Worksheet.DuplicateColumn` | `path`, `worksheet`, `column` | Two columns have this header; the first is used |
| `Template.NotFound` | `path` | It does not exist or cannot be reached |
| `Template.Locked` | `path` | Another program holds it |
| `Template.Corrupt` | `path` | It cannot be read as a presentation. On a resume it can also be the unfinished presentation |
| `Template.PasswordProtected` | `path` | It needs a password, which is not supported |
| `Template.InvalidSlide` | `path`, `slide` | It has no such slide |
| `Template.NothingToReplace` | `path`, `slide` | No text and no picture is to be replaced |
| `Template.ShapeNotFound` | `path`, `slide`, `shape` | The slide has no picture shape of this name |
| `Template.PlaceholderNotFound` | `path`, `slide`, `placeholder` | The slide does not hold it (with `fillNotes`, nor do its notes) |
| `Template.Changed` | `path`, `slide` | It was edited during the run and does not fit the unfinished presentation any more |
| `Presentation.Locked` | `path` | The presentation, or the older file of its name, is open in another program |
| `Presentation.FolderNotWritable` | `path` | The folder cannot be created or written to, or it was lost while the worksheet was running |
| `Presentation.OverwritesInput` | `path` | The presentation is also an input of this run |
| `Presentation.UsedByAnotherRun` | `path` | A run that is not over makes the same presentation |
| `Presentation.WillOverwrite` | `path` | A file is there and will be replaced |
| `Picture.LinkUnreachable` | `column`, `source`, `status` | The link or the local file cannot be reached |
| `Picture.NotAPicture` | `column`, `source` | What is there is not a picture |
| `Picture.TooLarge` | `column`, `source` | It is larger than `maxDownloadBytes` |
| `Picture.PathNotFull` | `column`, `source` | A local path that is not absolute |
| `Picture.CropFailed` | `column`, `source` | None of the crops works on it, or its pixels cannot be read |
| `Picture.ProcessingFailed` | `column`, `source` | The app failed while it cut or read it, or its image library does not work; the picture itself may be fine |
| `Picture.FallbackNotFound` | `path` | The fallback picture does not exist |
| `Generation.NameMissing` | | The run has no name |
| `Generation.NameTaken` | `name` | A run of this name, or with the same folder, is there, or a deleted one has not stopped yet |
| `Generation.CompileFailed` | `problems: Problem[]`, `worksheets: CompiledWorksheet[]` | The run was not started |
| `Settings.OutOfRange` | `fields: string[]` | Values that are not allowed |
| `Update.CheckFailed`, `Update.DownloadFailed` | | |
| `Protocol.UnknownMessage`, `Protocol.InvalidBody` | | A mistake of the client |
| `Daemon.DiskFull` | `path` | A disk is full, so this file or folder could not be written. What was saved stays: free space and resume |
| `Daemon.NotWritable` | `path` | The app cannot write to its own folder, though there is room. What was saved stays: allow it and resume |
| `Daemon.Failed` | | Anything unexpected; `message` says what |

The `column` of a `Picture.*` problem is `null` for the fallback picture.

## Log files

Both logs are NDJSON with the extension `.log`: UTF-8, one JSON object per line, with the same field names as on the wire.

```ts
type Level = "Trace" | "Debug" | "Information" | "Warning" | "Error" | "Critical"

type LogLine = {                    // of a run: Run.logPath
  number: number, timestamp: Time, level: Level,
  at: At, attempt: number,
  content: Content | null,          // null: a technical line
  message: string, error: string | null
}
type SystemLine = {                 // of the daemon: daemon.getInfo().logPath
  number: number, timestamp: Time, level: Level, message: string, error: string | null
}
```

`content` is a `Problem` or `{ type, ...data }` with one of the types below. `error` is technical detail, such as a stack
trace.

- `at` is the level the line belongs to. "Cannot open DiemHK2.xlsx" belongs to the workbook and is written once, not on
  each of its worksheets. The worksheets themselves fail with that problem in `Worksheet.error`.
- `attempt` counts how often the item in `at` was set going (for a row: its worksheet): 1 at first, and one more each time it
  goes on after a pause, a failure or a crash. Draw "resumed at …" where it changes and dim older errors. Giving a place to
  another worksheet and getting it back is the same attempt.
- `number` starts at 1 and has no gaps in the file. It goes on when the file is opened again.
- A line is in the file before its event is sent. You may read while the daemon writes, and may hold the file open when a
  run is deleted.
- Ignore a last line without a line end: it is unfinished.
- The file keeps every level. Show `Information` and higher. Events are sent for those only, so a gap in the numbers of
  events is normal and does not mean that one was lost.
- The log of the daemon is in English; show it as it is. The newest 20 files are kept.
- Passwords and the text of cells are never logged. The source of a picture is, because a user needs it to repair the cell.

Content of the log of a run (▲: counted as a warning):

| Level | Type | Data | When |
|---|---|---|---|
| run | `Run.Started` | `worksheets` | |
| run | `Run.Paused`, `Run.Resumed`, `Run.Stopped` | | |
| run | `Run.Finished` | `worksheets`, `warnings`, `failed` | the last line, a summary |
| run | `Run.NetworkLost`, `Run.NetworkBack` | | no server answers, so the pictures that are needed wait; the rows show `WaitingForNetwork` |
| workbook | `Workbook.Opened` | | |
| worksheet | `Worksheet.Waiting` | | it wants to run and has no place |
| worksheet | `Worksheet.Started`, `Worksheet.Resumed` | | |
| worksheet | `Worksheet.Paused`, `Worksheet.Stopped` | | the user did it to this worksheet alone |
| worksheet | `Worksheet.Read` | `rows` | |
| worksheet | `Worksheet.RowsChanged` | `before`, `after` | the total differs from the last attempt |
| worksheet | `Worksheet.StartedOver` | | the saved slides are gone, so it begins at slide 1 |
| worksheet | `Worksheet.SlideLinksRemoved` ▲ | | the template links to other slides; once per worksheet |
| worksheet | `Worksheet.Saved` | `path` | the result is in place |
| worksheet | `Worksheet.NothingToCreate` | | no row was left and no slide was made |
| row | `Row.TextsFilled` | `texts: { placeholder, column, skipped }[]` | the placeholders that have a text and the column it came from |
| row | `Row.TextsMissing` ▲ | `texts: { placeholder, skipped }[]` | the placeholders that stay empty, because no column has a text; once per row |
| row | `Picture.Placed` | `shape`, `column`, `crop`, `skipped: Crop[]` | `skipped`: the crops before it that found nothing to go by, such as a face |
| row | `Picture.Recovered` ▲ | `shape`, `causes: Problem[]` | the picture was placed, but the app failed on the way (`Picture.ProcessingFailed`) and another crop or column was used; once per picture |
| row | `Picture.Missing` ▲ | `shape`, `usedFallback`, `causes: Problem[]` | once per picture, whatever was tried; no `causes`: all columns are blank |
| row | a `Picture.*` problem | | what was wrong with a column before the one that gave the picture |
| row | `Row.Done` | `slide` | |

`skipped` lists the columns that were tried before and gave no text, `{ column: string, error: string | null }[]`: `error` is
the error of Excel in the cell, such as `#N/A`, and `null` when the cell is blank. An error counts as blank. The same text
typed by someone, or in a `.csv` or `.tsv` file, is a text like any other.

An error is written once, on its own level, as a line whose content is the `Problem`. The end of the run only summarizes
it. To build the list of rows of a worksheet, read this log: for a row that appears more than once the last `Row.Done`
counts, and `Worksheet.StartedOver` clears the rows before it. A `Row.Done` whose `slide` is after
`Worksheet.current` is not done, whatever older lines say.

The warnings `Worksheet.ColumnNotFound`, `Worksheet.DuplicateColumn`, `Template.ShapeNotFound` and
`Template.PlaceholderNotFound` are looked for again when a worksheet runs, in the files as they are then, and each is
written once on the worksheet and counted in `warnings`.

## Example

Python 3, no packages, on Linux and macOS. It prints the runs, then follows every event until the daemon closes the
connection. `SLIDEFILLER_PIPE` names another pipe than the current user's.

```python
import getpass, hashlib, itertools, json, os, socket

user = hashlib.sha256(getpass.getuser().encode()).hexdigest()[:16]
name = os.environ.get("SLIDEFILLER_PIPE", f"SlideFiller-{user}")
pipe = socket.socket(socket.AF_UNIX)
pipe.connect(os.path.join(os.environ.get("TMPDIR", "/tmp"), f"CoreFxPipe_{name}"))
stream = pipe.makefile("rb")
ids = itertools.count(1)
kept = []


def read():
    header = stream.read(4)
    if len(header) < 4:
        raise EOFError
    return json.loads(stream.read(int.from_bytes(header, "big")))


def send(message, /, **body):
    request = {"jsonrpc": "2.0", "id": next(ids), "method": "send", "params": [message, body]}
    data = json.dumps(request).encode()
    pipe.sendall(len(data).to_bytes(4, "big") + data)
    while True:
        answer = read()
        if answer.get("id") != request["id"]:
            kept.append(answer["params"])
        elif "error" in answer:
            raise RuntimeError(answer["error"]["data"])
        else:
            return answer["result"]


listed = send("run.list")
for run in listed["runs"]:
    print(run["name"], run["status"])
print("revision", listed["revision"], flush=True)

try:
    while True:
        event, body = kept.pop(0) if kept else read()["params"]
        # An event of the runs that the list already holds is dropped.
        if event.startswith("run.") and body.get("revision", listed["revision"] + 1) <= listed["revision"]:
            continue
        print(event, body, flush=True)
except EOFError:
    print("closed", flush=True)
```
