# The daemon behind the desktop UI

This is the agreed plan for changing the daemon to fit the desktop UI. It says **what must be true when the work is
done**: the contract with the clients, the behaviour behind it, what disappears, what has to be tested and what the
documentation must say.

It does not say how to build any of it. It has no phases and no order, and it names no class, table or file to create.
Names in `code` are part of the contract or exist today. Whoever does the work chooses the design, within
[section 5](#5-rules-for-the-code).

Nothing here is built yet. Statements about "today" were read from the code on 2026-12-23.

**Where things are**

| Section | Holds |
|---|---|
| [1](#1-the-ideas-behind-the-design) | The ideas behind the design, and why each was chosen |
| [2](#2-the-contract) | The contract: requests, events, types, errors, log files |
| [3](#3-behaviour-of-runs-and-files) | Status, priority, control, recovery |
| [4](#4-behaviour-of-making-presentations) | Checks, pictures, text, comments, saving |
| [5](#5-rules-for-the-code) | Rules the code must keep |
| [6](#6-what-changes-from-today) | What goes, what is new, what changes, what stays |
| [7](#7-what-the-tests-must-prove) | What the tests must prove |
| [8](#8-documentation) | What the documentation must say, and ideas to keep for it |
| [9](#9-not-settled-or-not-verified) | What is not settled or not verified |
| [10](#10-left-to-the-client) | What the client does itself |

**Words**

| Word | Meaning | On screen |
|---|---|---|
| run, `workflow` | one press of "Chạy" | lượt chạy |
| `workbook` | an Excel or text file that a run reads; it groups the files made from its worksheets | workbook |
| file, `job` | one presentation being made from one worksheet | file |
| `slide` | one slide of a file, made from one record; the first is 1 | slide |
| record | one row of a worksheet below the header; the first is 1 | bản ghi |
| place | the right to run now; `maxConcurrentJobs` says how many there are | |
| working file | the unfinished presentation, `{name}.partial{ext}` beside the result | never shown |
| ▲ | something the user should look at, though the file was made | ▲ |
| ⊘ | something failed | ⊘ |

---

## 1. The ideas behind the design

Keep these when a detail below is missing: the detail should follow from them. They are also the raw material for the
documentation ([section 8](#8-documentation)).

### 1.1 The daemon decides, a client shows

Flow, priority, status, counting, searching and filtering happen in the daemon. A client sends what the user did and
draws what the daemon says.

- *Why*: with two windows open, or after a crash, only one place knows the truth.
- *Example*: the user drags a file up. The client sends "put this file before that one". It does not send a list of new
  positions, because its list may already be old.

### 1.2 Shared state arrives by event, a passing question gets an answer

The test is: **if several clients were open, would they all show this?** Then it arrives by event, like server-sent
events. What only one client wants for a moment, such as a search or a preview, is a request with an answer, like REST.

- *Why*: sending everything by event forces the daemon to remember what each client is looking at.
- *Consequence*: the reply to a command only says whether it was accepted. What changed arrives as events, also to the
  client that asked.

### 1.3 Whatever events keep up to date can also be read whole

`workflow.list`, `settings.get` and `update.get` give the full state. A client uses the same requests at the first
connection and after losing it, so there is one way to get the state and it is used every day.

- *Rejected*: a snapshot event at connection. It did the same as the reads and gave two ways to do one thing.

### 1.4 Who it is, where it stands and how urgent it is are three things

- **Who**: a random id for a run, a workbook and a file. It never changes and is never reused.
- **Where**: an address reads from the oldest ancestor down: `{workflow, workbook, job, slide}`.
- **How urgent**: `order`, which the user changes at any time.

*Why*: today a file is known by its index. An index that also means priority changes its meaning when the user drags,
and a command that is on its way would hit another file.

### 1.5 Order is priority

The list the user sees is the queue. The files at the top run. There is no separate setting for priority.

### 1.6 Data, not sentences

An error or a log line is a type with data. The client writes the sentence in its own language. The daemon stores no
language at all: it has no translations and does not know which language is shown. Each item also carries `message`, one
English sentence, for whoever opens the file in a text editor or prints it.

- *Example*: the daemon sends `Workbook.Locked` with a path. One client writes "DiemHK2.xlsx đang mở trong chương trình
  khác", another writes it in English, and neither searches in text.

### 1.7 The log file is the record

The daemon writes the log of a run as a file of data and tells clients where it is. Clients read the file themselves. The
state of each finished slide comes from there, so there is no second store of slides and no request to page through it.

### 1.8 A job always starts from the beginning, and carries on

There is no separate path for "new" and "recovered". Each time the workflow runs a job, the job compares **what was
saved** with **what really exists**, and does what is missing. The first run, a resume, a retry after an error and a
restart after a crash are the same call.

- *Why*: a separate recovery path is used rarely, so it is the one that breaks.
- *Consequence*: the workflow decides *when* a job runs. Only the job knows *where it goes on*.

### 1.9 It carries on from a position, not from content

If the source changed meanwhile, the job continues at the next position and does not compare the old content with the new.

- *Why*: guessing what the user meant by an edit is worse than a simple rule that can be explained in one sentence.

### 1.10 A workflow knows nothing about the business

The workflow module knows jobs, order, status, progress and logs. It does not know what a workbook, a slide or a picture
is. Another kind of work could use it unchanged.

### 1.11 The protocol is a border

What goes over the wire is defined for clients and only at the wire. Inside, the daemon is free to change its own
messages without changing the contract, and the other way round.

### 1.12 The daemon wants the final input

While the user fills in the form, the daemon only answers questions and remembers nothing. It does not watch files; the
client does that if it wants to. The daemon becomes responsible at `generation.run`, with the input it gets there.

### 1.13 A result is whole or it is not there

A presentation is made in a working file and moved into place when it is complete. A file with the final name is always a
finished one, and an older result stays until the new one is ready.

### 1.14 Names follow the module

A request is `module.action`, or `module.object.action` when a module has several objects. It is never named after the
nature of the data ("state", "shared"). On the wire, `workflow.workbook.*` and `workflow.slide.*` follow the tree the
client draws, although workbooks and slides are not a matter of the workflow module in the code.

### 1.15 One way to do each thing

What nobody uses goes, and what repeats something else goes. `workflow.pauseAll` is `workflow.pause` with every id;
resetting the settings is `settings.update` with the defaults.

---

## 2. The contract

The complete contract has **26 requests and 14 events**.

| Module | Requests | Events |
|---|---|---|
| workflow | `workflow.{list, search, pause, resume, stop, delete, reorder}` | `workflow.{added, changed, deleted, reordered, logWritten}` |
| – workbook | | `workflow.workbook.{changed, deleted}` |
| – job | `workflow.job.{pause, resume, stop, delete, reorder}` | `workflow.job.{changed, deleted, reordered}` |
| – slide | | `workflow.slide.progressed` |
| generation | `generation.{compile, run}` | |
| document | `document.workbook.{summarize, previewRows}`, `document.presentation.{summarize, previewSlides}` | |
| settings | `settings.{get, getDefaults, update}` | `settings.changed` |
| update | `update.{get, check, download}` | `update.changed` |
| daemon | `daemon.{getInfo, shutdown}` | `daemon.logWritten` |

### 2.1 Conventions

- The pipe, the frames, JSON-RPC, the method `send(message, body)`, the notification `event(type, body)`, the limit of
  10,000 unread events and the idle time of 5 minutes stay as `PROTOCOL.md` describes them.
- Field names are camelCase and enum values PascalCase strings.
- An id is a plain string, `"01a28523-…"`. Today it is an object, `{"value": "…"}`.
- Names are flat: `"worksheet": "Lop10C"`, not `{"name": "Lop10C"}`.
- A field marked `?` may be left out of a request. In a reply or an event every field is present, and `null` means that
  there is no value.
- Paths are absolute. A path that is not is refused with `Protocol.InvalidBody`.
- Clients ignore events and fields they do not know. The daemon refuses unknown messages.
- Every event also has a `timestamp`.

The shapes below use TypeScript notation because it is short. It says nothing about the language of the code.

### 2.2 Shared types

```ts
type Id = string
type Time = string                          // ISO 8601

type JobRef = { workflow: Id, workbook: Id, job: Id }
type At = { workflow: Id, workbook?: Id, job?: Id, slide?: number }

type Status = "Pending" | "Running" | "Paused" | "Complete" | "Failed" | "Cancelled"
type Outcome = "Accepted" | "NotAllowed" | "NotFound"

type Workflow = {
  id: Id, name: string, status: Status,
  order: number | null,                     // null: it is not in the queue
  created: Time, finished: Time | null,
  saveFolder: string, logPath: string,
  warnings: number,                         // the sum of its files
  workbooks: Workbook[]
}
type Workbook = {
  id: Id, path: string, status: Status,
  warnings: number,                         // the sum of its files
  jobs: Job[]
}
type Job = {
  id: Id, worksheet: string, output: string,
  status: Status, order: number | null,
  current: number, total: number | null,    // slides made; total is null until it is known
  warnings: number, finished: Time | null,
  error: Problem | null                     // why it is Failed
}
```

- `order` is for comparing: a smaller number comes first. Numbers may have gaps. A client never counts with them.
- `Accepted` means that the daemon took the command, not that the work already stopped. Events tell the rest.
- `error` is stored. It is still there after a restart of the daemon, and it is cleared when the file goes on.

### 2.3 Reading and searching runs

```ts
workflow.list  {}  ->  { revision: number, workflows: Workflow[] }

workflow.search
  { tab: "Progress" | "Results", text: string, statuses: Status[] }
  -> { workflow: Id, workbooks: { workbook: Id, jobs: Id[] }[] }[]
```

`workflow.list` returns every run with its whole tree and has no filter.

`workflow.search`:

- `Results` holds the runs that ended: `Complete`, `Cancelled` and `Failed`. `Progress` holds the others.
- `text` is looked for in the name of the run, the file name of the workbook, the name of the worksheet and the file name
  of the output. An empty text matches everything.
- `statuses` are the accepted statuses of files. An empty list accepts all.
- The answer is a tree of ids, the best match first. It holds no data, because the client already has it from
  `workflow.list` and the events.
- When a run or a workbook matches by its own name, all its files with an accepted status belong to the answer.
- The daemon remembers nothing about a search. A client asks again when it wants a newer answer.

### 2.4 Commands on runs and files

```ts
workflow.pause | resume | stop | delete
  { workflows: Id[] }  ->  { workflow: Id, outcome: Outcome }[]

workflow.job.pause | resume | stop | delete
  { jobs: JobRef[] }   ->  { workflow: Id, workbook: Id, job: Id, outcome: Outcome }[]

workflow.reorder      { workflows: Id[], before: Id | null }            ->  Outcome
workflow.job.reorder  { workflow: Id, jobs: Id[], before: Id | null }   ->  Outcome
```

The daemon judges every item on its own and answers in the order of the request. One refused item does not affect the
others. There is no command for a workbook: a client sends all its files.

| Command | Accepted for a file that is | Accepted for a run that has |
|---|---|---|
| pause | `Pending`, `Running` | such a file |
| resume | `Paused`, `Failed` | such a file |
| stop | `Pending`, `Running`, `Paused`, `Failed` | such a file |
| delete | `Complete`, `Failed`, `Cancelled` | any status: a run that is not over is stopped first |

- `NotFound`: the id is unknown, or the address does not fit together (the file is not in that workbook or that run).
- Deleting removes the item from the lists. It never deletes a finished presentation. A deleted `Failed` file leaves no
  working file behind. A deleted run takes its log file and its picture cache with it.
- Deleting the last file of a workbook deletes the workbook, and deleting the last file of a run deletes the run. The
  events follow from the inside out: `workflow.job.deleted`, `workflow.workbook.deleted`, `workflow.deleted`.
- A deleted file stays deleted after a restart of the daemon.

Reordering:

- The named items move together, in the order given, to just before `before`. `null` puts them at the end.
- It is all or nothing. An unknown id gives `NotFound`. An item without a place in the queue, or a `before` that is one
  of the moved items, gives `NotAllowed`. Either way nothing moves.
- Dragging a workbook sends all its files. A workbook stands where its first file stands.
- Example: the order is A, B, C, D. `{ workflows: ["C", "D"], before: "A" }` gives C, D, A, B.

### 2.5 Making presentations

```ts
type GenerationRequest = {
  name: string, saveFolder: string, outputType: "Pptx" | "Ppsx",
  allowLocalPaths: boolean, fillComments: boolean,
  recipe: { mappings: Mapping[] }
}
type Mapping = {
  sources: { workbook: WorkbookFile, worksheet: string,
             usedColumns?: string[], rowFilter?: RowFilter }[],
  template: { path: string, slide: number },                 // slide from 1
  texts:  { placeholders: string[], columns: string[] }[],
  images: { shapes: string[], columns: string[], crops: Crop[], fallbackImagePath?: string }[]
}
type WorkbookFile = { path: string, password?: string, separator?: string }
type RowFilter =
  | { mode: "All" }
  | { mode: "IndexRange", start: number, end: number }       // records, from 1, both included
  | { mode: "PartitionBlock", partitionIndex: number, partitionCount: number }  // index from 0
type Point = { x: number, y: number }
type Crop =
  | { type: "Anchor", anchorRatio: Point, pivot: Point,
      anchorType: "Image" | "Face" | "Eyes" | "LeftEye" | "RightEye"
                | "Nose" | "Mouth" | "LeftMouth" | "RightMouth" }
  | { type: "Interest", interestType: "Attention" | "Entropy" | "Low" | "High" | "All" }

type CompiledJob = {
  workbook: string, worksheet: string, output: string,
  records: number | null,                                    // after the filter; null when unreadable
  problems: Problem[],                                       // block the run
  warnings: Problem[]                                        // do not
}

generation.compile  GenerationRequest  ->  CompiledJob[]
generation.run      GenerationRequest  ->  { workflow: Id }
```

- `generation.compile` answers "if I pressed Chạy now, which files would be made and what is in the way?". It creates
  nothing and remembers nothing. It returns one item for each chosen worksheet, in the order of the recipe, with **all**
  its problems and not only the first.
- `generation.run` compiles again, because files may have changed since. If any item has a problem it starts nothing and
  fails with `Generation.CompileFailed`, which carries the list. Otherwise it starts the run and returns its id.
- Two requests at the same time can never both take the same output file.
- The new run is last in the queue. Its input is stored, so later changes to the form do not touch it.
- A client whose connection breaks after sending `generation.run` must not send it again. It looks in `workflow.list`.

What compiling checks is in [section 4.1](#41-checks-before-a-run).

### 2.6 Reading documents for the form

```ts
document.workbook.summarize      WorkbookFile
  -> { sheets: { name: string, records: number, headers: string[] }[] }

document.workbook.previewRows    { workbook: WorkbookFile, worksheet: string, rowFilter: RowFilter }
  -> { total: number, rows: { record: number, values: string[] }[] }

document.presentation.summarize  { path: string }
  -> { slides: { slide: number, width: number, height: number,
                 placeholders: string[], commentPlaceholders: string[],
                 shapes: { name: string, x: number, y: number, width: number, height: number }[] }[] }

document.presentation.previewSlides  { path: string, slides: number[] }
  -> { slide: number, path: string | null, error: Problem | null }[]
```

- `previewRows`: at most 20 rows, those the filter keeps. `total` is how many it keeps. `record` is the number in the
  worksheet, not in the filtered list. `values` follow the order of `headers`.
- `shapes` are those that can take a picture, listed from back to front. Sizes and positions are pixels at 96 dpi.
- `placeholders` come from the shapes and the speaker notes, `commentPlaceholders` from the comments. Both are bare
  names, without braces.
- `previewSlides` answers with the path of a PNG for each slide. One slide that cannot be drawn does not spoil the others.
  The PNG is sharp at 300 % zoom.
- A file that cannot be read fails the whole request with a `Workbook.*` or `Template.*` problem.
- There is no last-write time here. Watching files is the client's work.

Accepted files:

| Use | Extensions |
|---|---|
| Workbook | `.xls`, `.xlsx`, `.xltx`, `.xlsb`, `.csv`, `.tsv` |
| Template | `.pptx`, `.potx` |
| Output | `.pptx`, `.ppsx` |

Files with macros are not accepted any more. An extension outside the table gives `Protocol.InvalidBody`.

### 2.7 Settings

```ts
type Settings = {
  performance: { maxConcurrentJobs: number },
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

- `settings.update` takes only what changed, on every level. `{"performance": {"maxConcurrentJobs": 3}}` leaves
  everything else as it is, so two clients that edit different fields do not undo each other's work.
- It refuses values out of range with `Settings.OutOfRange`, which names every bad field by its path
  (`"performance.maxConcurrentJobs"`), and then stores nothing. Ranges: `maxConcurrentJobs` and `timeout` at least 1, all
  other numbers at least 0. An unknown field gives `Protocol.InvalidBody`.
- "Khôi phục về mặc định" is `settings.getDefaults` followed by `settings.update`.
- `settings.changed` and `settings.get` carry the proxy password. The pipe is open only to the same user.

### 2.8 Updates of the app

```ts
type UpdateState = {
  status: "Idle" | "Checking" | "UpToDate" | "Available" | "Downloading" | "RestartRequired" | "Failed",
  lastChecked: Time | null,
  release: { version: string, date: Time, size: number,
             added: string[], improved: string[], fixed: string[] } | null,
  downloaded: number,                       // bytes
  error: Problem | null
}

update.get       {}  ->  { revision: number, update: UpdateState }
update.check     {}  ->  {}
update.download  {}  ->  {}
```

- `check` and `download` answer at once; the result arrives as `update.changed`. Asking for what is already going on, or
  for a download when nothing is available, does nothing.
- With `autoUpdate` on, the daemon checks and downloads by itself. Either way it never restarts anything by itself.
- Downloads use the proxy of the settings.
- The lists of the release are passed on as the release wrote them. The daemon does not translate them.
- `RestartRequired` means: downloaded, and the next opening of the app has it. No request applies an update and none
  restarts the app. Velopack replaces the files when the app is opened again.

"Khởi động lại" in the UI is therefore: `daemon.shutdown`, wait until the daemon has exited, close, open again.

**The daemon must never apply an update itself.** On Windows, Velopack replaces the whole installation folder and stops
the programs that run in it. Today the daemon calls `VelopackApp.Build().Run()`, which by default installs a waiting
update when the process starts. If the daemon crashed and the UI started it again while an update was waiting, the UI could
be closed under the user's hands. Only the app the user opens may apply an update.

### 2.9 The daemon

```ts
daemon.getInfo   {}  ->  { version: string, releasedAt: Time, logPath: string,
                           folders: { data: string, app: string, logs: string } }
daemon.shutdown  {}  ->  {}
```

- `logPath` is the log file of the current run of the daemon.
- `daemon.shutdown` pauses the runs, saves and exits, as today. It serves "Tạm dừng và thoát". The pipe may close before
  the answer arrives, which counts as success. There is no `daemon.restart`.

### 2.10 Events

```ts
"workflow.added"             { revision, workflow: Workflow }                      // the whole tree
"workflow.changed"           { revision, workflow: Workflow without workbooks }
"workflow.deleted"           { revision, workflow: Id }
"workflow.reordered"         { revision, workflows: Id[] }                         // the whole queue
"workflow.logWritten"        { workflow: Id, line: LogLine }

"workflow.workbook.changed"  { revision, workflow: Id, workbook: Workbook without jobs }
"workflow.workbook.deleted"  { revision, workflow: Id, workbook: Id }

"workflow.job.changed"       { revision, workflow: Id, workbook: Id, job: Job }
"workflow.job.deleted"       { revision, workflow: Id, workbook: Id, job: Id }
"workflow.job.reordered"     { revision, workflow: Id, jobs: Id[] }                // the whole queue of the run

"workflow.slide.progressed"  { workflow: Id, workbook: Id, job: Id, slide: number,
                               status: "Processing" | "Done",
                               stage: "None" | "Downloading" | "CroppingImage" | "SavingOutput" }

"settings.changed"           { revision, settings: Settings }
"update.changed"             { revision, update: UpdateState }
"daemon.logWritten"          { line: SystemLine }
```

- `changed` carries the whole row after the change, never a difference. A client replaces what it has.
- Progress may skip numbers: `current` may go from 14 to 17. A change of status is never skipped.
- Every change of shared state has an event, whoever caused it: a client, the daemon itself, or another window.
- `workflow.slide.progressed` is about the slide being made right now. It is not stored, so it has no `revision`. When a
  file stops being `Running`, its unfinished slide is gone.
- The reason of a picture problem is only in the log, not in this event.

### 2.11 Revision, connecting and losing the connection

`revision` is a number that grows with every change. The runs (with workbooks and files), the settings and the update state
each have their own. It starts over when the daemon starts.

A client that connects, for the first time or again:

1. starts listening and keeps the events it gets;
2. asks `workflow.list`, `settings.get`, `update.get` and `daemon.getInfo`;
3. draws from the answers, applies the kept events whose `revision` is larger, and drops the others;
4. reads again the log files it has open;
5. repeats the search or the compile it is showing;
6. never sends again a command whose answer it did not get.

The daemon must make step 3 correct: a state read with revision *n* holds every change up to *n* and none after it, and
events arrive in the order of their revisions.

### 2.12 Problems

```ts
type Problem = { type: string, message: string, ...data of the type }
```

A failed request answers a JSON-RPC error whose `data` is a `Problem`. The codes stay: 1001 for
`Protocol.UnknownMessage`, 1002 for `Protocol.InvalidBody`, 1003 for everything else. The same type is used for the error
of a file, for a finding of the compiler and in the log.

| Type | Data | Meaning |
|---|---|---|
| `Workbook.NotFound` | `path` | It does not exist or cannot be reached |
| `Workbook.Locked` | `path` | Another program holds it |
| `Workbook.Corrupt` | `path` | It cannot be read as a workbook |
| `Workbook.PasswordRequired` | `path` | It needs a password and none was given |
| `Workbook.WrongPassword` | `path` | The password does not open it |
| `Workbook.NoRecords` | `path` | None of its chosen worksheets has a record |
| `Worksheet.NotFound` | `path`, `worksheet` | The workbook has no such worksheet |
| `Worksheet.InvalidRowFilter` | `path`, `worksheet` | The filter makes no sense, such as an end before its start |
| `Worksheet.NoRecords` | `path`, `worksheet` | This worksheet has no record, and others of its workbook do |
| `Template.NotFound` | `path` | It does not exist or cannot be reached |
| `Template.Locked` | `path` | Another program holds it |
| `Template.Corrupt` | `path` | It cannot be read as a presentation |
| `Template.PasswordProtected` | `path` | It needs a password, which is not supported |
| `Template.InvalidSlide` | `path`, `slide` | It has no such slide |
| `Template.NothingToReplace` | `path`, `slide` | No text and no picture is to be replaced |
| `Template.Changed` | `path`, `slide` | It was edited during the run and does not fit the unfinished file any more |
| `Output.Locked` | `path` | The old result is open in another program |
| `Output.FolderNotWritable` | `path` | The folder cannot be created or written to |
| `Output.OverwritesInput` | `path` | The output is also an input of this run |
| `Output.UsedByAnotherRun` | `path` | A run that is not over makes the same file |
| `Output.WillOverwrite` | `path` | A file is there and will be replaced |
| `Picture.LinkUnreachable` | `column?`, `source`, `status?` | The link or the local file cannot be reached |
| `Picture.NotAPicture` | `column?`, `source` | What is there is not a picture |
| `Picture.TooLarge` | `column?`, `source` | It is larger than `maxDownloadBytes` |
| `Picture.PathNotFull` | `column?`, `source` | A local path that is not absolute |
| `Picture.CropFailed` | `column?`, `source` | None of the crops works on it |
| `Picture.FallbackNotFound` | `path` | The fallback picture does not exist |
| `Generation.CompileFailed` | `jobs: CompiledJob[]` | The run was not started |
| `Settings.OutOfRange` | `fields: string[]` | Values that are not allowed |
| `Update.CheckFailed`, `Update.DownloadFailed` | | |
| `Protocol.UnknownMessage`, `Protocol.InvalidBody` | | A mistake of the client |
| `Daemon.Failed` | | Anything unexpected; `message` says what |

`Daemon.Failed` is for what nobody foresaw. A case that a user can cause and repair gets a type of its own.

### 2.13 Log files

Both logs are **NDJSON** with the extension `.log`: UTF-8, one JSON object per line, with the same field names as on the
wire. They are written and read with the JSON library of the platform, which streams such files; there is no format of
our own.

```ts
type Level = "Trace" | "Debug" | "Information" | "Warning" | "Error" | "Critical"

type LogLine = {                    // of a run: Workflow.logPath
  number: number, timestamp: Time, level: Level,
  at: At, attempt: number,
  content: Content | null,          // null: a technical line
  message: string, error: string | null
}
type SystemLine = {                 // of the daemon: daemon.getInfo().logPath
  number: number, timestamp: Time, level: Level, message: string, error: string | null
}
```

- `content` is a `Problem` or one of the types below. `error` is technical detail, such as a stack trace.
- **`at` is the level the line belongs to.** "Cannot open DiemHK2.xlsx" belongs to the workbook and is written once, not on
  each of its files. The files themselves fail with that problem in `Job.error`.
- **`attempt`** counts how often the item in `at` was set going: 1 at first, and one more each time it goes on after a
  pause, a failure or a crash. A client draws "Tiếp tục lúc …" where it changes and dims older errors, without reading any
  text. Giving a place to another file and getting it back is the same attempt.
- **`number`** starts at 1 and has no gaps in the file. It goes on when the file is opened again.
- A line is in the file before its event is sent. Clients may read while the daemon writes, and may hold the file open
  when a run is deleted.
- A last line without a line end is unfinished and is ignored by readers. When the daemon opens such a file after a crash,
  the broken line must not swallow the next one.
- Lines the user reads are `Information` or higher. Technical detail is `Debug` or `Trace`. **The file keeps every level**,
  and every log box shows `Information` and higher. Events are sent for `Information` and higher only, so a gap in the
  numbers of events is normal and does not mean that one was lost.
- The system log is shown word for word, in English. The newest 20 files are kept, as today.
- Passwords and the text of cells are never logged. The source of a picture is, because a user needs it to repair the cell.

Content of the log of a run (▲: counted as a warning):

| Level | Type | Data | When |
|---|---|---|---|
| run | `Workflow.Started` | `files` | |
| run | `Workflow.Paused`, `Workflow.Resumed`, `Workflow.Stopped` | | |
| run | `Workflow.Finished` | `files`, `warnings`, `failed` | the last line, a summary |
| workbook | `Workbook.Opened` | | |
| file | `Job.Waiting` | | it wants to run and has no place |
| file | `Job.Started`, `Job.Resumed` | | |
| file | `Job.Paused`, `Job.Stopped` | | the user did it to this file alone |
| file | `Job.Read` | `records` | |
| file | `Job.RecordsChanged` | `before`, `after` | the total differs from the last attempt |
| file | `Job.StartedOver` | | the saved slides are gone, so it begins at slide 1 |
| file | `Job.SlideLinksRemoved` ▲ | | the template links to other slides; once per file |
| file | `Job.Saved` | `path` | the result is in place |
| file | `Job.NothingToCreate` | | no record was left and no slide was made |
| slide | `Slide.TextsFilled` | `count` | |
| slide | `Picture.Placed` | `shape`, `column`, `crop` | |
| slide | `Picture.Missing` ▲ | `shape`, `usedFallback`, `causes: Problem[]` | once per picture, whatever was tried |
| slide | `Slide.Done` | | |

- An error is written once, on its own level, as a line whose content is the `Problem`. The end of the run only
  summarizes; it does not repeat it.
- A retry that worked is not a warning. Neither is a blank cell; the log does not mention it.
- A client builds the list of slides and their state from this file. For a slide that appears more than once, the last
  lines count. Slides after `Job.current` are not done, whatever older lines say.

### 2.14 What becomes of today's messages

| Today | Becomes |
|---|---|
| `workflow.list {filter}` | `workflow.list {}` |
| `workflow.get`, `workflow.getLogs` | gone: `workflow.list`, and the log file |
| `workflow.{pause, resume, stop, delete}` for one id | the same names for a list |
| `workflow.{pauseAll, stopAll, deleteFinished}` | gone: the list commands |
| `job.{pause, resume, stop}` | `workflow.job.{pause, resume, stop}` for a list, with ids instead of indexes |
| `generation.preview` | `generation.compile` |
| `generation.start` | `generation.run` |
| `recipe.*`, requests and events | gone |
| `document.summarizeWorkbook` | `document.workbook.summarize`, without rows |
| `document.summarizePresentation`, `document.getPreviews` | `document.presentation.{summarize, previewSlides}` |
| `settings.reset` | gone: `settings.getDefaults` and `settings.update` |
| `daemon.getLogs` | gone: the log file |
| `workflow.statusChanged` | `workflow.changed` |
| `job.statusChanged`, `job.progressed` | `workflow.job.changed` |
| `generation.rowProgressed` | `workflow.slide.progressed`, without `note`, counting slides |

---

## 3. Behaviour of runs and files

### 3.1 Status

| Status of a file | Meaning | How it goes on |
|---|---|---|
| `Pending` | It waits for a place | by itself |
| `Running` | It is being made | |
| `Paused` | The user, a stop of the daemon or a crash paused it | the user resumes it |
| `Failed` | It cannot go on; `error` says why | the user repairs the cause and resumes it |
| `Complete` | The result is in place, or there was nothing to make | |
| `Cancelled` | The user stopped it; its unfinished work is gone | |

`Pending` and `Paused` must never be confused: one is a promise that it goes on, the other waits for the user. A file that
gave its place up is `Pending` and keeps its saved slides.

The status of a workbook and of a run follows from their files. The first line that fits counts:

1. some file is `Running` → `Running`
2. some file is `Pending` → `Pending`
3. some file is `Paused` → `Paused`
4. some file is `Failed` → `Failed`
5. some file is `Cancelled` and none is `Complete` → `Cancelled`
6. otherwise → `Complete`

So one failed file does not make a run look dead while others can still go on. Today any failed file makes a run that is
not running `Failed`.

`finished` is the time a file became `Complete`, `Failed` or `Cancelled`, and the time a run did. Going on clears it.

### 3.2 Priority and places

- The queue is the order of the runs and, within a run, the order of its files. Of the files that are `Running` or
  `Pending`, the first `maxConcurrentJobs` have the places.
- When the places change hands, a lower file gives its place up to a higher one. It finishes nothing more: it drops the
  slide it was working on, saves the finished ones, becomes `Pending` and goes on later from there.
- This happens whenever the first places change: a reorder, a resume, a pause, a file that ends, a new run, and **a new
  value of `maxConcurrentJobs`, which applies at once, also to files that are running**.
- There are never more files running than places, not even for a moment while one takes over from another.
- Only what is `Running`, `Pending` or `Paused` stands in the queue. A `Failed` file keeps its position for when it is
  resumed. A run that is `Failed`, `Complete` or `Cancelled` has no `order`. A `Failed` run that is resumed goes last,
  like a new one, and `workflow.reordered` says so.
- The order survives a restart.

Example with 2 places and the files A, B, C in this order, A and B running. The user drags C to the top. C runs, B becomes
`Pending` with its 14 slides saved, and A stays untouched. When C is done, B goes on at slide 15 without anyone asking.

### 3.3 Pausing, stopping, crashing

- Pausing drops the slide in progress, saves the finished ones and releases every file the job held. The user can then edit
  the workbook in Excel.
- Stopping drops the working file. The status is `Cancelled` and cannot be resumed.
- A normal stop of the daemon pauses everything and saves. Nothing is lost.
- After a crash, what was `Running` **or `Pending`** is `Paused` when the daemon starts again, and nothing goes on by
  itself. Today a file that was `Pending` stays `Pending`: it would say "Đang chờ" and nobody would ever start it.

### 3.4 Where a job goes on

Each time a job runs it compares the saved state with what is there. No case below is an error.

| Saved state | What exists | What the job does |
|---|---|---|
| nothing | nothing, or a working file left by something else | makes a new working file, slide 1 |
| 9 slides | a working file with 9 slides | goes on at 10 |
| 9 slides | a working file with 12 slides: it crashed before the state was saved | drops 3, goes on at 10 |
| 9 slides | a working file with 5 slides | goes on at 6 |
| 9 slides | no working file, or one that cannot be read | makes a new one, slide 1, logs `Job.StartedOver` |
| all slides | the working file | only moves it into place |
| all slides | no working file, but the result | is done |
| all slides | neither | makes a new working file, slide 1, logs `Job.StartedOver` |

Slides after the saved position are made again, not reused, because the source may have changed since.

Today the job throws when the working file is missing, when it has fewer slides than the state, and when both files are
missing at the end. It also has a flag for "this is a recovery"; the table makes it unnecessary.

### 3.5 When the source changed meanwhile

The job reads the workbook and the template as they are now and goes on at the next position. Positions count **after the
row filter**. Example: Lop10C had 32 records, 9 slides are saved.

| Now | What the job does |
|---|---|
| 50 records | goes on from 10 to 50; the total becomes 50 |
| 20 records | goes on from 10 to 20; the total becomes 20 |
| 5 records, or none | nothing is left to do: keeps the 9 slides, saves the result, is `Complete` |
| record 3 was edited | slide 3 keeps the old data |
| a row was inserted at the top | still goes on at 10, so a record may appear twice |
| the template was edited | new slides follow the new template, old ones stay |
| the workbook, the worksheet or the template is gone or locked | `Failed` with that problem; the 9 slides stay, and after a repair it goes on at 10 |
| the new template needs a layout that the unfinished file does not have | `Failed` with `Template.Changed` |

A different total is logged as `Job.RecordsChanged` and is not a warning. Today a different number of rows makes the job
refuse to go on; that check goes.

A job whose worksheet has lost all its records before the first slide was made is `Complete`, writes no file, leaves an
older result alone and logs `Job.NothingToCreate`.

### 3.6 Warnings

- Counted are pictures that could not be had (`Picture.Missing`, one per picture) and links to other slides that were left
  out (`Job.SlideLinksRemoved`, one per file). Nothing else counts.
- `warnings` describes the file as it is. Slides that are made again are not counted twice, and slides made in an earlier
  attempt still count.
- The number survives a restart. Workbook and run show the sum.

---

## 4. Behaviour of making presentations

### 4.1 Checks before a run

`generation.compile` opens the files. Today it only looks whether they exist, so a missing worksheet or slide is found in
the middle of a run.

| Finding | Blocks | Warns |
|---|---|---|
| `Workbook.{NotFound, Locked, Corrupt, PasswordRequired, WrongPassword}` | yes | |
| `Workbook.NoRecords`: no chosen worksheet of the workbook has a record | yes | |
| `Worksheet.{NotFound, InvalidRowFilter}` | yes | |
| `Worksheet.NoRecords`: others of the workbook have some | | yes |
| `Template.{NotFound, Locked, Corrupt, PasswordProtected, InvalidSlide, NothingToReplace}` | yes | |
| `Output.{FolderNotWritable, OverwritesInput, UsedByAnotherRun}` | yes | |
| `Output.WillOverwrite` | | yes |
| `Picture.FallbackNotFound` | | yes |

- **A worksheet without records is skipped.** The list says so beforehand; the run makes no file for it, and it does not
  appear in "Tiến độ". It does not hold up the others and takes no output name from them.
- Checking a folder leaves nothing behind in it.
- A run that is `Pending`, `Running`, `Paused` or `Failed` still owns its output names, because it may go on. A deleted
  file does not.
- Compiling is asked for after every change of the form, so each workbook and template is opened once per request at most.
- What can only be found later (`Output.Locked`, a file that disappeared) becomes the error of the file.

Output names stay as today: `{saveFolder}/{workbook name}/{worksheet name}{ext}` with forbidden characters replaced, and
` (1)`, ` (2)` when several outputs of one run would get the same name.

### 4.2 Pictures

- **Several columns are tried in turn.** The first that gives a usable picture wins, not the first that is not blank. Then
  comes the fallback picture, then the template keeps its own. Example: column "Ảnh" has a dead link and "Ảnh cũ" a good
  one: the slide gets "Ảnh cũ" and no ▲.
- All failed attempts for one picture are one `Picture.Missing` with every cause in it, also when the fallback was used.
  The slide is done; it never fails because of a picture.
- When all columns are blank, the fallback or the template's picture is used and nothing is logged.
- **Local pictures need a full path**, and only count when `allowLocalPaths` is on. `D:\Anh\an.jpg` works.
  `anh\an.jpg` and `an.jpg` are `Picture.PathNotFull`; today a bare `an.jpg` is taken for a web address. A text such as
  `example.com/an.jpg` is still a link.
- With `allowLocalPaths` off, a local path is `Picture.NotAPicture`.
- What may reach the network stays as strict as today.

### 4.3 Crops

- New anchors: `LeftEye`, `RightEye`, `LeftMouth`, `RightMouth`. The face detector already returns these points.
- **Left and right are the person's own**, as in OpenCV: the right eye is on the left of the picture. The names must match
  the points of the detector and must not be swapped anywhere.
- A face without the wanted point does not fit that crop, and the next crop is tried.
- `All` is left entirely to NetVips. The picture is not cut to the proportions of the shape and is stretched in it. That is
  intended, and the UI says so.

### 4.4 Text

- A placeholder no column is bound to stays as it is written: `{{ten}}` stays `{{ten}}` and `{{{ten}}}` stays
  `{{{ten}}}`, in shapes and in speaker notes, and in comments when they are filled. Today it vanishes when the slide has
  other values. A forgotten placeholder should be visible in the result.
- A bound placeholder whose cells are all blank becomes empty text. For several columns the first that is not blank wins.
- Blank rows between records still make a slide each, without a warning.

### 4.5 Comments and links

- Comments of the template slide are copied to every slide made from it, both the classic and the modern kind. Today they
  are left out.
- `fillComments: false` copies them unchanged. `true` also replaces the placeholders in them.
- Links to other slides are still left out, because the slide they point to is not in the result. The file gets one ▲ for
  them, not one per slide.

### 4.6 Output type

`.ppsx` opens straight into the slide show. It replaces `.potx` as the second output type. Templates may still be `.potx`.

### 4.7 Saving the working file

Each save writes the whole file, so saving every 10 rows, as today, makes long files slow.

- Saving goes by time only, checked after each finished slide. The pause between two saves is 20 times as long as the last
  save took, at least 30 seconds and at most 5 minutes.
- The last slide, a pause, giving the place up and a normal stop save at once.
- The stored position is never ahead of the file: it is written after the save, never before.
- A crash in the middle of a save leaves the previous good file.

### 4.8 Numbers

Everything a client sees counts slides and records from 1. Today `RowProgressed.Row` and the log give the row in the
worksheet, where the first record is 2.

---

## 5. Rules for the code

These limit the design; they do not prescribe it. The rules in `AGENTS.md` still hold unless this section says otherwise.

- **`Protocol` references only Domain** (and the shared kernel). It owns every type that crosses the wire. It does not use
  the types of Application or Infrastructure, not even converters.
- **In the daemon only the host uses `Protocol`**, the part that talks to clients. It translates between the wire and the
  internal messages. Application defines its Mediator messages for use inside the daemon and does not know the protocol.
- `SlideFiller.Client` is on the other side of the pipe and uses `Protocol`. It needs nothing of Application any more.
- **The workflow module has no business concept**, in Domain, Application or Infrastructure: no workbook, worksheet,
  slide, picture or record, neither in names nor in logic. How files are grouped by workbook is known to generation. The
  tree of the contract is put together at the wire.
- **Jobs are independent of each other.** Dependencies between jobs, conditions, workflows inside workflows and the status
  `Skipped` go. Nothing uses them, and priority would have to deal with an urgent job that waits for an unimportant one.
- A job is run in one way only ([1.8](#18-a-job-always-starts-from-the-beginning-and-carries-on)). The workflow does not
  tell it whether it ran before.
- **No text for users in the daemon.** `message` is English and nothing depends on its wording.
- Wire names are listed by hand and are never derived from type names, as today.
- A change of the database is a migration of the module that owns the table, as today. Development databases need not
  survive: nothing has been released.
- An expected failure is a typed result; an exception is for what nobody foresaw.

---

## 6. What changes from today

An overview to check completeness against. The sections above have the details.

**Goes**

- The library of saved recipes: its requests, events, table, import and export of `*.recipe`, and the folders for imported
  files. The recipe itself stays as the input of a run, stored with it.
- Logs as text, the parser for them and the requests that read them.
- The commands for "all" and for "finished", `workflow.get`, `settings.reset`.
- Dependencies, conditions, sub-workflows, `Skipped`.
- The flag that a job is recovering, and the check that the number of rows is unchanged.
- Files with macros, as input and as template. `.potx` as output.
- The database keeps no table that nothing uses.

**New**

- Priority with places that change hands, and reordering.
- Lists in commands, an outcome for each item, deleting single files, ids for workbooks and files.
- Search. Revisions. Typed problems and typed log lines.
- Update of the app. `daemon.getInfo`. Defaults and range checks of the settings.
- Rows of a worksheet after the filter. Comments. Four anchors. `.ppsx`.

**Different**

- Stored with a run and its files, so that a restart loses nothing: order, warnings, end time, the error, and that a file
  was deleted. The last one matters because today the files of a run are derived again from its input, which would bring a
  deleted one back.
- Status of a run; `Pending` after a crash; `maxConcurrentJobs` at once.
- Where a job goes on, and what it does when the source changed.
- Pictures try every column; local paths must be full; unbound placeholders stay.
- `compile` opens the files. Errors of files are told apart. Saving goes by time.
- Counting from 1 everywhere.

**Stays**

- One daemon per user, the lock, the pipe, the frames, the idle time, recovery on start.
- Reading workbooks, copying slides, face detection, cropping, downloads with their limits, slide previews.
- The rings of the architecture and one project for each layer and module.

---

## 7. What the tests must prove

This lists the facts a test must be able to break. How tests are divided and named follows `AGENTS.md`. A test that waits
for real time or depends on luck is not good enough for priority and recovery: these need a controlled clock and controlled
jobs.

### 7.1 Contract

- The full list of request and event names is pinned, and every one can be sent and received.
- The JSON of every shared type, request, event and problem is pinned by an example, including `null`, left out fields and
  each kind of row filter and crop.
- Unknown message, broken body, unknown field in `settings.update` and a relative path give the right problem and code.
- Every problem type of 2.12 can be produced, and carries its data and an English message.
- The Python example in `PROTOCOL.md` still works against a real daemon.
- Two clients: what one does reaches both, and the reply never replaces the event.
- Revisions: a client that connects while files are running ends with the same state as one that was there all the time.
  Repeated many times with changes in between.

### 7.2 Runs, files and priority

- The table of accepted commands in 2.4, for every status. One bad item in a list does not affect the others.
- An address whose parts do not belong together gives `NotFound`.
- The rules for the status of a run, for every combination of two file statuses.
- The first places always run: after a reorder, a resume, a pause, an end, a new run, a lower and a higher
  `maxConcurrentJobs`. Never more than the limit at the same moment.
- A file that gives its place up keeps its slides, is `Pending`, and goes on by itself at the next slide.
- Reorder: to the front, to the end, several at once, a whole workbook, before itself, unknown ids, and with a list the
  client saw too long ago.
- A `Failed` file resumes at its position; a `Failed` run resumes last.
- Deleting: a single file, the last of a workbook, the last of a run, a running run. The result on disk is untouched, and
  the order of the events is right. After a restart it is still gone, and its output name is free.
- Search: each field, no text, statuses, both tabs, order of matches, nothing found.

### 7.3 Recovery

- Every row of the table in 3.4 and in 3.5, with real files, and the content of the result checked: the right records, in
  the right order, none twice unless the table says so.
- A crash at each step: before the first save, between saving the file and storing the position, in the middle of a save,
  before and after the final move.
- The stored position is never ahead of the working file.
- After a crash `Running` and `Pending` are `Paused`. After a normal stop nothing is lost.
- Order, warnings, error, end time and deletion survive a restart.
- An older result stays untouched until the new one is complete, also when the run fails or is stopped.

### 7.4 Making presentations

- Each finding of 4.1 alone, several at once, and that all are reported. A folder that cannot be written to is tested on
  Windows and on Linux or macOS.
- A worksheet without records beside others that have some: a warning, no file, no entry in the run. All without: blocked.
- Pictures: first column dead and second good; all dead with and without fallback; all blank; each kind of local path;
  local paths switched off. For each: the picture in the result, the number of warnings and the log.
- Left and right: with a real face, the right eye lies on the left of the picture.
- Text: unbound placeholders with two and three braces stay, in shapes, notes and comments. A blank cell gives empty text.
- Comments: both kinds are copied to every slide, unchanged or filled. The result opens in PowerPoint; see section 9.
- `.ppsx` has the type of a slide show and opens as one.
- Saving: the pause follows the length of the last save, with its lower and upper limit; pause, end and stop save at once.
- The golden files in `tests/fixtures/golden` still hold, except where this plan changes the behaviour.

### 7.5 Logs

- Every line is one valid JSON object, whatever a cell or a file name contains: line breaks, quotes, emoji.
- Numbers have no gaps, also after opening the file again and after a last line torn by a crash.
- An entry announced by an event can already be read. Reading while the daemon writes works, also on Windows.
- An error that concerns three files of a workbook is one line on the workbook.
- Making slides again after a crash does not count warnings twice.
- `attempt` rises after a pause, a failure and a crash, and not after giving the place up.
- No password and no cell text appears in a log, in a search through the whole file.

### 7.6 Settings, updates, daemon

- A partial update changes only its field; two clients that change different fields both win. Each limit of each number.
  After a refusal nothing is stored and no event is sent.
- Every update status is reached without a network. A daemon that starts while an update is waiting does not apply it.
- `daemon.shutdown` in the middle of a run: the runs are `Paused`, nothing is lost, the exit code is 0.

### 7.7 Architecture

- `Protocol` references only Domain and the shared kernel. Only the host uses it inside the daemon. The client library
  uses nothing of Application.
- The workflow projects do not reference documents, images or generation.
- The existing rules stay. The two that allow today's references of `Protocol` and `Client`
  (`tests/SlideFiller.Architecture.Tests/LayerRuleTests.cs`) change to the new rule.

### 7.8 Speed

Not a pass or fail in CI, but measured once and written down in the pull request: runs of 1,000, 10,000 and 50,000 slides
(time, memory, share of time spent on saving), the size and reading time of their logs, and `workflow.list` and
`workflow.search` with 1,000 runs.

---

## 8. Documentation

### 8.1 Together with the code

Each change of behaviour changes the documentation in the same commit, as `AGENTS.md` already demands for the contract.

**`daemon/PROTOCOL.md`** is for the author of a client in any language and must stand on its own. It takes over the whole
of section 2: conventions, types, every request and event, problems, log files, connecting again, and an example that runs.
It explains the idea of 1.2 (events and requests) and 1.3 (reading again) before the lists, because the lists make sense
only then.

**`AGENTS.md`** describes the code as it is. These parts are wrong once the work is done and must be rewritten:

| Part | What changes |
|---|---|
| Solution Layout | recipes, `SubWorkflowJob`, text log, what `Protocol` holds, the update of the app |
| Dependency rules | `Protocol` references only Domain; only the host uses it; what `Client` references |
| DI registration, Startup / shutdown | what is registered and migrated; who applies updates; `Pending` after a crash |
| Workflows | no dependencies or conditions; places and priority instead of `JobGate`; run rules; one way to run a job; commands on lists; what is stored |
| Messages and events | the internal messages and their translation at the wire; the new names |
| Slide generation | checks that open files; the tables of 3.4 and 3.5; saving by time; pictures; comments; skipped worksheets |
| Files | accepted types, comments, `.ppsx` |
| Logs and persistence | NDJSON, `at`, `attempt`, levels, who reads what; the tables |
| Recipes | only the input of a run is left |
| What NOT to unit test, Known gaps, Invariants Checklist | gaps that are closed go, new ones come; the invariants of section 5 are added |

"Known gaps" that this plan closes: worksheet and slide are checked only at the start, the reason of a failure is lost on
restart, a changed number of rows, passwords in exported packages, import without a size limit, everything about
dependencies and sub-workflows. The others stay unless the work happens to close them.

**README and CONTRIBUTING** describe the old application and are rewritten before the merge into `main`, as `AGENTS.md`
says.

**This plan** describes the target. When the work is done and the ideas of section 1 have a home in the documentation, it
is deleted.

### 8.2 Ideas to keep for the documentation to come

A full documentation will be built later, by reading what exists. So that the reasons are not lost by then, the ideas of
section 1 must be findable in `AGENTS.md` or `PROTOCOL.md`: the idea, why, what was rejected and one example. Writing them
down is part of this work; the documentation system is not.

What each reader should understand in the end:

| Reader | Should come away with | Material |
|---|---|---|
| A user | "The list is the queue." "Đang chờ goes on by itself, Tạm dừng waits for me." "I can fix the Excel file and go on." "What ▲ means." | 1.5, 3.1, 3.2, 3.5, 3.6 |
| The author of a client | Think of REST and server-sent events. Read, then listen, then apply by revision. Never guess a state. Write your own sentences. | 1.1–1.7, 2 |
| A developer of the daemon | Why the workflow is blind to the business. Why a job has one way to run. Why the stored position follows the file. Why the protocol is a border. | 1.8–1.13, 3.4, 5 |
| Whoever investigates a failure | Which log to open, what `at` and `attempt` mean, that every line has English text and a type to search for. | 1.6, 1.7, 2.13 |

Four pictures say more than text and are worth drawing: the tree run → workbook → file → slide with who knows which level;
the statuses of a file and what moves it between them; a file giving its place up and getting it back; and a client that
loses its connection and catches up.

Use the same examples everywhere, as this plan does: `DiemHK2.xlsx` with Lop10A, Lop10B and Lop10C, 32 records, 9 slides
saved. A reader who meets them again needs no new introduction.

---

## 9. Not settled or not verified

### 9.1 To find out while doing the work

- **Comments** copied with the Open XML SDK have not been tried in PowerPoint. The format allows it; that is all that is
  known. If PowerPoint complains, stop and ask.
- **Where the date of a release and its three lists come from.** Velopack hands over the release notes as one Markdown
  text, and progress of a download as a percentage. No release workflow exists yet, so the form of the notes is still free.
- **What `update.*` answers in a copy that Velopack did not install**, such as a development or portable build. It must
  not look like an error the user has to repair.
- **Applying an update**: that the app opened by the user installs it, and the daemon does not, follows from the Velopack
  documentation. It has not been tried with the Tauri client and the daemon in one package.
- **Times to save** long files are not measured. The numbers in 4.7 are a starting point.
- **Previews** at 300 % and the order of shapes have not been checked.
- **`releasedAt`** needs a source at build time.

### 9.2 Filled in while writing, open to objection

These follow from the decisions but were not discussed one by one.

- New types that the decisions need: `Worksheet.NoRecords`, `Template.Changed`, `Job.Paused`, `Job.Stopped`,
  `Job.RecordsChanged`, `Job.StartedOver`.
- The status of a run is `Pending` when files wait and none runs.
- Events are sent only for log lines of `Information` and higher.
- `attempt` does not rise when a file gives its place up.
- Which statuses each command accepts; that reordering is all or nothing.
- The fields that a search looks at, and that a matching run or workbook brings all its files.
- That a value which is a local path counts as `Picture.NotAPicture` when local paths are off.
- That an extension that is not accepted, and a path that is not absolute, are `Protocol.InvalidBody`.
- That a slide saved after the stored position is made again.

---

## 10. Left to the client

The daemon offers nothing for these, on purpose: watching the files of the form, opening files and folders, choosing files,
selecting, folding, stepping through warnings, filtering a log, words and languages, remembering the form, and applying an
update by opening the app again.
