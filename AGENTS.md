# AGENTS.md

Guidance for AI coding agents (Claude Code, Codex, etc.) working in this repository.

## Basic Rules

### 1. Think Before Coding

**Don't assume it. Don't hide confusion. Surface tradeoffs.**

Before implementing:

- State your assumptions explicitly. If uncertain, ask.
- If multiple interpretations exist, present them – don't pick silently.
- If a simpler approach exists, say so. Push back when warranted.
- If something is unclear, stop. Name what's confusing. Ask.

### 2. Simplicity First

**Minimum code that solves the problem. Nothing speculative.**

- No features beyond what was asked.
- No abstractions for single-use code.
- No "flexibility" or "configurability" that wasn't requested.
- No error handling for impossible scenarios.
- If you write 200 lines, and it could be 50, rewrite it.

Ask yourself: "Would a senior engineer say this is overcomplicated?" If yes, simplify.

### 3. Surgical Changes

**Touch only what you must. Clean up only your own mess.**

When editing existing code:

- Don't "improve" adjacent code, comments, or formatting.
- Don't refactor things that aren't broken.
- Match existing style, even if you'd do it differently.
- If you notice unrelated dead code, mention it – don't delete it.

When your changes create orphans:

- Remove imports/variables/functions that YOUR changes made unused.
- Don't remove pre-existing dead code unless asked.

The test: Every changed line should be traced directly to the user's request.

### 4. Goal-Driven Execution

**Define success criteria. Loop until verified.**

Transform tasks into verifiable goals:

- "Add validation" → "Write tests for invalid inputs, then make them pass"
- "Fix the bug" → "Write a test that reproduces it, then make it pass"
- "Refactor X" → "Ensure tests pass before and after"

For multistep tasks, state a brief plan:

```
1. [Step] → verify: [check]
2. [Step] → verify: [check]
3. [Step] → verify: [check]
```

Strong success criteria let you loop independently. Weak criteria ("make it work") require constant clarification.

## Build & Test Commands

The .NET solution lives in `daemon/`; run every command from there (`cd daemon`).

```bash
# Build
dotnet build SlideFiller.slnx

# Build release
dotnet build SlideFiller.slnx -c Release

# Run the daemon (headless; stops on Ctrl+C)
dotnet run --project src/SlideFiller/SlideFiller.csproj -- serve

# Run all tests
dotnet test SlideFiller.slnx

# Run tests for one project
dotnet test tests/Application/SlideFiller.Application.Generation.Tests/SlideFiller.Application.Generation.Tests.csproj
```

- SDK: .NET 11.0 (`daemon/global.json` pins `11.0.100`, `rollForward: latestMajor`, prerelease allowed) and the
  `Microsoft.Testing.Platform` test runner. The solution uses the XML-based `SlideFiller.slnx` (no `.sln`).
- `.github/workflows/ci.yml` orders the tests: `daemon.yml` (C# only) and `desktop.yml` (Rust and TypeScript only) run at
  the same time, each when its code changed, and `integration.yml` runs both together once neither failed. A change of
  `assets/` starts nothing. Every branch is tested on all 6 systems: Windows, Linux and macOS, each on x64 and
  arm64. `daemon.yml` builds the solution in Release and runs `dotnet test` **per test
  project** (`--report-trx`).
- **Syncfusion license**: only the slide previews use Syncfusion. The `GenerateLicenseKey` target in
  `SlideFiller.Infrastructure.Documents.csproj` reads `SYNCFUSION_LICENSE_KEY` from `.env` at the repository root (copy
  `.env.example`; takes precedence) or from the environment and bakes it (XOR-obfuscated) into a generated
  `SyncfusionLicense` class that `AddDocumentServices()` registers. A missing key becomes `empty`: previews then carry
  a trial watermark, and everything else, tests included, works without it.
- **GitHub Packages**: `SlideFiller.Infrastructure.Images` depends on per-platform
  `SlideFiller.OpenCvSharp4.runtime.*`
  packages hosted at `nuget.pkg.github.com/thnhmai06`. `nuget.config` reads credentials from `%GITHUB_USERNAME%` and
  `%GITHUB_TOKEN%` — set both before restoring.

## Solution Layout

Clean Architecture in four rings; inside each ring the code is a modular monolith: **one project per layer × module**,
named `SlideFiller.{Layer}.{Module}`.

```
├── daemon/                             — the whole .NET solution; every path below is relative to it
│   ├── PROTOCOL.md                 — the wire contract, for client authors
│   ├── SlideFiller.slnx, Directory.Build.props, global.json, nuget.config, Taskfile.yml, .editorconfig
│   ├── src/
│   │   ├── SlideFiller/                — the exe (composition root): Program, Daemon, Composition, AppRelease, SingleInstanceLock, SystemLogs, appsettings.json
│   │   │   └── Server/                 — the only code in the daemon that knows the wire: pipe, sessions, Router and Routes/, RunBoard, EventRelay, WireModels
│   │   ├── SlideFiller.Shared/         — shared kernel: Sha256, Naming, Geometry, Problem, Result
│   │   ├── SlideFiller.Protocol/       — every type that crosses the wire (Contract/), MessageCatalog, ProblemNames, ProtocolJson, pipe name
│   │   ├── SlideFiller.Client/         — DaemonClient: connect to (or start) the daemon, typed requests, events
│   │   ├── Domain/                     — business rules, no I/O
│   │   │   ├── Cloud, Images, Settings, Updates
│   │   │   ├── Documents      presentations, workbooks, RowFilter, and the problems both can have
│   │   │   ├── Generation     Recipes/ (the input of a run), Jobs/ (PresentationPlan, WorksheetState, CompiledWorksheet, output problems), Pictures/
│   │   │   └── Workflows      Workflows/ (Workflow, Queue), Jobs/ (Job, Job<TState>), Control/ (Status, Outcome)
│   │   ├── Application/                — the runtime: live objects, services, ports, messages and handlers
│   │   │   ├── Cloud, Documents, Images, Logging, Storage, Settings, Updates
│   │   │   ├── Generation     Compiler, Generator, GenerationRun, WorksheetJob, PicturePicker, ImageCache
│   │   │   └── Workflows      Runtime, live Workflow and Job/Job<TState>, store/codec/factory ports
│   │   ├── Infrastructure/             — implementations of Application ports that depend on a third-party library
│   │   │   ├── Cloud, Documents (Open XML SDK + ExcelDataReader + Stubble, Syncfusion for previews), Images (NetVips + OpenCV), Logging, Settings, Storage, Updates (Velopack)
│   │   │   ├── Generation     JSON converters of the stored input
│   │   │   ├── Workflows      WorkflowsDbContext (+ migrations), WorkflowStore, StateCodec
│   │   │   └── Persistence    DatabaseMigrator
│   ├── tests/                          — one test project per source project with logic, mirroring src
│   │   ├── SlideFiller.Architecture.Tests   layer rules checked on the csproj files
│   │   ├── SlideFiller.Protocol.Tests       the JSON of every wire type, pinned
│   │   ├── SlideFiller.Tests                the exe: composition, in-process daemon, real daemon process
│   │   └── fixtures/                        shared data; golden/ pins stored shapes, protocol/ pins the wire
│   └── tools/ApplyCopyright/           — build-time tool (in the slnx, not a module)
├── .env(.example)                      — Syncfusion license and MCP key, GitHub Packages credentials (`.env` is git-ignored)
├── CHANGELOG.md                        — what users notice, per version; the source of the release notes
├── assets/                             — logos and other artwork; the app and the daemon only hold links to them (`logo/icons` holds `app-icon.*` and what `bunx tauri icon` makes from `app-icon.svg`). Git on Windows needs the Developer Mode and `core.symlinks` for the links
├── clients/desktop/                    — Tauri 2 + Vite + React + TypeScript (Bun) UI; a client of the daemon, outside `daemon/`
│   └── src/                            — feature-based: `app/` (bootstrap, router), `features/<name>/` (components, store, hooks; features never import each other), `components/ui/` (shared primitives), `daemon/` (client of the daemon), `lib/` (pure helpers)
└── .github/                            — workflows (ci with daemon, desktop, integration; package, release, codeql), codeql config, CODEOWNERS
```

There are no `Utilities` files: a helper is named for what it does and lives in its module, or in `SlideFiller.Shared` when
it is general.

The UI is a separate client of the daemon: `clients/desktop`, described in *The desktop app*. Nothing in `daemon/` may
depend on it. A change to a message, a field, a problem or the pipe updates `daemon/PROTOCOL.md` in the same commit.

Removed in the past and not to be reintroduced by accident: WorkflowCore (and Elsa), `Cryptography`, `Coordinator`,
`Acquisition`, `Collector`, the Recipe `Node`/`Edge` graph model, DbUp and Dapper (EF Core replaced them), the generic
`WorkflowEngine`, the `IService` facade, `Host.Desktop`, the library of saved recipes with its `*.recipe` packages,
dependencies and conditions between jobs, workflows inside workflows, `JobGate`, and logs as text.

## Architecture: a headless daemon, Clean Architecture inside

SlideFiller fills PowerPoint templates with the rows of Excel workbooks. One process, the **daemon** (`SlideFiller serve`,
the default command of the exe), owns the runs, the settings and the database. Clients never call the core: they send
requests over StreamJsonRpc on a per-user named pipe and receive events. Every event goes to every client, so two windows
see each other's work.

The ideas behind the contract (the daemon decides and a client shows, events for what is shared and requests for what one
client asks, data instead of sentences, the log file as the record) are explained in `PROTOCOL.md`. The ideas below are
about the inside.

**A workflow knows nothing about the business.** The workflow module knows runs, jobs, order, status, progress and logs,
and no workbook, slide or picture, neither in names nor in logic. Another kind of work could use it unchanged. That files
are grouped by workbook is known to `Generation`, and the tree a client draws is put together at the wire.

**The protocol is a border.** What crosses the wire is defined for clients, in `Protocol`, and only `Server/` uses it. It
translates between the wire and the internal Mediator messages, so either side can change without the other. Sharing the
internal messages with clients was tried and rejected: renaming a record would have broken every client.

**There is one way to run a job.** A first run, a resume, a retry after a failure and a restart after a crash are the same
call. The job compares what was saved with what really exists and does what is missing. The workflow decides *when* a job
runs, and only the job knows *where it goes on*. A separate recovery path would be used rarely, so it would be the one
that breaks.

**The daemon wants the final input.** While the user fills in a form the daemon answers questions and remembers nothing.
It becomes responsible at `generation.run`, and stores the input it got there.

**The result is the working copy.** The daemon makes a presentation under its final name in the save folder, from the first
save on. Between two saves the new slides are in memory and their pictures in the working folder. A save is whole or it is
undone, so the file always opens and holds every slide that was saved. An older result stays until the first save.

### What each ring holds

- **Domain is the business: what exists even when the system is not running.** Models with their state and the pure
  rules derived from that state (`Statuses.Combine`, `Queue.Placed`, `CanPause`). No lock, no async member, no hook, no
  runtime flag. A model a technology must implement declares its operations as synchronous `abstract` members
  (`Presentation.Save()`), with no body.
- **Application is the runtime: what exists only while the system runs.** Live objects that wrap a Domain model (same
  name, another namespace, exposed as `Model`) and add run state and hooks; services (`Runtime`, `Compiler`, `Updater`);
  ports; messages, handlers and views.
- **Infrastructure only implements Application ports that depend on a third-party library** (EF Core, Open XML SDK,
  NetVips, Serilog, Velopack, System.Text.Json). A service that needs no such library stays in Application.

### Dependency rules (enforced by `SlideFiller.Architecture.Tests`)

- Source dependencies point inward: exe → Infrastructure → Application → Domain. Domain references only Domain and
  `SlideFiller.Shared`; Application references only Domain, Application and Shared (plus `Mediator.Abstractions`).
  Neither references the exe project. The code in `src/SlideFiller/Server` uses no `SlideFiller.Infrastructure`
  namespace: only `Composition` and `Program` wire Infrastructure.
- `SlideFiller.Protocol` references only Domain and Shared. Only the exe and `SlideFiller.Client` reference it, and the
  client references nothing else.
- The workflow projects of every ring do not reference documents, images or generation.
- Domain and Application carry no framework or I/O package: no Serilog, Syncfusion, Open XML SDK, ExcelDataReader, NetVips,
  OpenCV, SQLite, EF, Velopack or `System.Text.Json`. File access goes through `IFileStore`; the paths of the user's
  folders through `IWorkspace`; the log of a run through `ILog`.
- Domain knows nothing of serialization or transport (no JSON attributes, no HTTP wording). Converters and the repair of a
  deserialized model (`RecipeNormalization`) live in Infrastructure.
- Model conventions (set by the Domain, follow them in the other rings): a child model does not repeat its parent's
  identity; members are short and do not repeat the type name (`Path`, `Name`, `SlideCount`, `Created`); a value derived
  from state is a property, not a `GetXxx()` method; a small value is a `readonly record struct`, and its helper types
  (identifier, enum, summary) live in the main type's file.
- A module's Infrastructure project does not reference another module's Infrastructure (the shared helper projects
  `Infrastructure.Persistence` and `Infrastructure.Storage` are the exception).
- Every `ProjectReference` carries `PrivateAssets="all"` (`Directory.Build.props`), so packages never flow to
  referencing projects: each project declares the packages it uses. `Protocol` is the exception for its Domain types,
  which its users need.

### Problems

An expected failure is a **`Problem`**: a record in the module it belongs to (`WorkbookProblem.Locked`,
`PictureProblem.DownloadFailed`) with data and an English `Message`. A method that can fail this way returns
`Result<T>` or a `Problem?`; an exception is for what nobody foresaw. A handler that has to refuse a request calls
`Require()`, which throws `ProblemException`, and the session turns it into an error with the problem as data. An unknown
exception becomes `UnexpectedProblem` (`Daemon.Failed`).

The daemon holds no text for users and no translations. Nothing may depend on the wording of `Message`. A new problem needs
a name in `ProblemNames` (wire) and in `ProblemJsonConverter` (stored error); tests fail when one is missing.

### DI registration

A service implemented in Application is registered by that module's `Registration.cs` in Application, never by an
Infrastructure module; an Infrastructure module registers only the contracts it implements. The exe wires them in
`src/SlideFiller/Composition.cs`:

| Module | Extension method |
|---|---|
| Infrastructure.Logging | `AddLoggingServices()` — `IRunLogFactory`, `ISystemLogReader` |
| Infrastructure.Storage | `AddStorageServices()` — `IFileStore` (`LocalFileStore`), `IWorkspace` (`AppWorkspace`) |
| Infrastructure.Settings | `AddSettingsServices()` — `ISettingManager`, `ISettingProvider` |
| Infrastructure.Cloud | `AddCloudServices()` — the `CloudResolver`s |
| Infrastructure.Documents | `AddDocumentServices()` — workbooks, presentations, previews, template engine (also registers the Syncfusion license) |
| Infrastructure.Images | `AddImageServices()` — image loader, face detector, interest cropper |
| Infrastructure.Generation | `AddGenerationServices()` — the `JsonConverter`s of the stored input |
| Infrastructure.Workflows | `AddWorkflowServices()` — `IWorkflowStore`, `IStateCodec` |
| Infrastructure.Updates | `AddUpdateServices()` — `IUpdateSource` (`VelopackSource`) |
| Application.Workflows | `AddWorkflowRuntime()` — `Runtime` |
| Application.Generation | `AddGenerationApplication()` — `ICompiler`, `IGenerator`, `GenerationRunFactory`, image cache, text composer |
| Application.Images | `AddImageApplication()` — `ICropper`, `IAnchorCropper` |
| Application.Cloud | `AddCloudApplication()` — `ICloudClient`, `BandwidthLimiter` |
| Application.Updates | `AddUpdateApplication()` — `Updater` |
| SlideFiller (`Server/`) | `AddDaemon()` — Mediator (handlers), publisher, `RunBoard`, `EventRelay`, `Router`, `DaemonServer` |

Mediator (martinothamar, source generated) lives in the exe with singleton lifetime and resolves every handler eagerly, so
a handler whose ports are not registered breaks start-up. `SlideFiller.Tests` composes the real container with
`ValidateOnBuild` to catch this. A container built by hand (`WorkflowTestHarness`, `DaemonHarness`) must register every
dependency a new constructor parameter needs: the compiler does not notice a missing one.

### Startup / shutdown sequence

`Program.Main` (`src/SlideFiller/Program.cs`):

1. `VelopackApp.Build().SetAutoApplyOnStartup(false).Run()` (install and update hooks, may exit the process). The daemon
   never applies a waiting update by itself; the app the user opens does.
2. Build the bootstrap configuration (`appsettings.json`, env vars, command line). `serve` (or no command) runs the
   daemon; any other command exits with code 2.
3. Single-instance guard (`SingleInstanceLock`): one daemon **per pipe**, which is one per user by default. The lock is a
   file held open with `FileShare.None` (never deleted), at `{LocalApplicationData}/SlideFiller/{pipe name}.lock`. Its
   scope equals the pipe's, so it does not depend on `UserPath` or the login session, and the operating system frees it
   when the process dies. The pipe name comes from `--pipe <name>` on the command line (no other source; default
   `PipeName.Current`) and may hold only letters, digits, `_` and `-`; tests use it to run a real daemon beside the
   developer's own. A second daemon on the same pipe says that one is already running and exits with code 0.
4. `BootstrapSystemLogger`: Serilog with a file of NDJSON and a **stderr** console sink; sets static `Log.Logger`. The
   minimum level is `Logging:System:MinimumLevel` (`Information` by default). Everything after this runs inside the
   `try` that flushes the log, so what fails is written.
5. `SystemLogs.Prune` keeps the newest 20 files, the folders are made and `Previews` is cleared. `MigrateDatabase` applies
   the EF Core migrations to `Runs/Data.db` and reads every row. Only when SQLite calls the file damaged or no database
   (result codes 11 and 26) is it deleted, with its journals, and a new one made; a locked file, a
   missing permission or a failing migration ends the daemon and leaves the file.
6. `Daemon.RunAsync`: compose the container → attach the log to the event relay → load settings →
   `Runtime.RecoverAsync()` → `Runtime.DeleteOrphans()` (the folders under `Runs/Cache` and `Runs/Working` and the logs in
   `Logs/Runs` of no stored run; skipped when a run could not be read) → listen on the pipe (logs `Ready on pipe X`) →
   start the `Updater` (looks for an update at start and every six hours when `autoUpdate` is on).

The daemon stops on SIGINT/SIGTERM, on `daemon.shutdown`, or after 5 minutes with no client and no run at work. The reason
is logged as `Stopping: ...`. It disconnects the clients first, then `Runtime.ShutdownAsync()` **pauses** every run and
flushes the store, and it exits 0. A normal stop discards no work.

A client that hangs must not keep the daemon alive: once a session stops, the write under way gets one second and the
connection is closed under it. On Unix the last open pipe instance takes the clients waiting to be accepted with it, so
`DaemonServer` always opens the next instance before it serves a client.

After a shutdown request the old process may still hold the lock while it flushes, and a daemon started meanwhile exits 0.
A client that restarts the daemon waits for the old process to exit, or starts it again while it retries.

## The desktop app

`clients/desktop` is a Tauri 2 app. Its Rust side only does what a web page cannot: it carries the messages of the pipe as
opaque text, starts the daemon, opens files and dialogs, and draws the tray, the taskbar and the notifications. Everything
that has a meaning is TypeScript: the contract, the state, the texts and what a notification says. So it can be tested
without a window.

```
src/app/         start, top bar, tabs, `desktop.ts` (what the title, tray, taskbar and notifications say)
src/features/    create, runs (Progress and Results), settings, about; a feature never imports another
src/components/ui/  shared components, each with its stories
src/daemon/      the contract, the client, the mirror of the daemon's state
src/platform/    what is behind the page: `tauri.ts`, or a fake for stories
src/services/    what the features share: navigation, preferences, leaving
src/i18n/        en and vi, one file for each feature
```

- **The mirror** (`daemon/mirror.ts`) holds the runs, the settings and the update as the daemon tells them. It reads
  everything again after a lost connection and applies an event only when its revision is newer. Nothing guesses what the
  daemon will do.
- **No text in the code.** Every text shown is in `src/i18n`. English is the default and the source of the types, so a
  text missing in Vietnamese does not compile. A `Problem` gets its text from its name, never from `message`.
- **Large runs.** Events come in batches, components subscribe to the least they need, rows are memoised and long lists
  draw only what is visible. A worksheet that never came near is an empty row (`use-near.ts`), in New too, so
  dragging and the order still see all rows. What moves many rows at once reads all sizes before it writes any
  (`leaving.tsx`): one row after the other lays the page out for each. A run of 20,000 worksheets has to stay smooth.
- **Messages reach the page in batches.** Rust passes the first message on at once and collects those that follow for 16 ms
  (`pipe.rs`), because each delivery runs a script in the page and a run sends thousands of messages a second. The page
  shows a change that comes alone at once, and more of them at most every 100 ms (`lib/pace.ts`). What moves all the time, such as a progress bar, moves with `transform`: a new width
  lays the page out in every frame.
- **Slide previews** are asked for one slide a request, two at a time, so each is shown as soon as it is drawn. The drawn
  stand-in stays until the picture can be seen.
- **The theme** spreads from the button with a view transition on Windows and macOS. On Linux the colours fade
  (`app/theme.ts`): a view transition can end the process of WebKitGTK, and nothing tells beforehand on which machine.
- **The save folder of a run starts empty**, and is empty again after each run. Without one nothing is compiled.
- **Quitting goes through `services/leaving.ts`**, from the tray, the window and an update. It asks nothing: it stops
  the daemon, which pauses the runs, and they can go on the next time. Quit in the Dock of macOS ends the app without the
  page, so there the Rust side tells the daemon (`Pipe::stop_daemon`).
- **A closed window hides** in the tray, and on macOS in the Dock, where the app has no tray icon. Without a tray, or with
  the setting off, closing is quitting.
- The preferences of the app are in `Settings/DesktopSettings.json` beside those of the daemon. The draft of New is in the
  storage of the web view, without passwords.
- `SLIDEFILLER_PIPE`, `SLIDEFILLER_DAEMON` and `SLIDEFILLER_USER_PATH` run the app beside the installed one.
- The content security policy is in `tauri.conf.json`. Another address the page loads from has to be added there; links
  open in the browser through `shell_open_page`, `https` only.

Tests: logic with Vitest, components as Storybook stories (which also check accessibility), and the app against a real
daemon with Playwright. In the last, `e2e/platform.ts` takes the place of Tauri in a browser. `cargo test` covers the Rust
side. The tray, the taskbar and the notifications are tried by hand.

## Releases

Nothing of this version is released yet. There is no installer: the app is one portable package with the daemon in the
folder `daemon/`, because both programs are called `SlideFiller`. The data is never stored beside the program, because an
update replaces that folder. The packages are not signed.

`bun run pack` in `clients/desktop` makes the package of the system it runs on, with Velopack. The channel of the updates
is the name of the system, such as `linux-x64`. `package.yml` runs it for all six systems, for a release or when it
is started by hand, never on a push. Start it after a change of a library, of the build of the daemon or of the packaging.
`release.yml` puts the packages in a draft release when it is started by hand, and adds them to a release that is published
without. GitHub shows the buttons for both only once the files are on the default branch.

The daemon is published trimmed (`SlideFiller.csproj`): the package is about a tenth smaller. Trimming loses the machine code of
.NET, so all but the large libraries is compiled again (`PublishReadyToRun`), which makes the start faster than uncut. `TieredPGO` is off: with it the
Open XML SDK ran unoptimised for the first ten seconds of a run, so 1,000 rows took twice as long. Only .NET and the libraries
that say they allow it are cut (`TrimMode` is `partial`), and what only reflection uses can be cut by mistake, which shows
when it is called and not when it is built. So `pack` runs `e2e/package.spec.ts` against the daemon it is about to pack. Work
with a new library or a new file format belongs in that test. `SLIDEFILLER_DAEMON` runs any e2e test against such a daemon.

To release a version: raise it in `tauri.conf.json`, `Cargo.toml`, `package.json` and `SlideFiller.csproj` (`pack.ts`
refuses when the first and the last differ), give its section in `CHANGELOG.md` its number, start `release.yml`, and publish
the draft.

`CHANGELOG.md` follows Keep a Changelog and is the source of the release notes. Changes a user notices go under
`[Unreleased]` in the same pull request. `scripts/notes.ts` cuts out the section of the version, or `[Unreleased]` when it
has none, and puts a line `Date: yyyy-MM-dd` before it, which `ReleaseNotes` in `Domain.Updates` reads. The build gets the
same date as `RELEASE_DATE`, which `AppRelease` reads. A build that Velopack did not package has no updates: `update.*`
always says `Idle`.

The daemon downloads an update and the app installs it, when it starts and no daemon runs: installing replaces the files
of the daemon too. The restart in About therefore waits for the lock of the daemon.

## Workflows: a queue of independent jobs

The examples below use one run throughout: workbook `DiemHK2.xlsx` with the worksheets Lop10A, Lop10B and Lop10C, one job
per worksheet, 32 rows each, 9 slides of Lop10C saved.

The model lives in `Domain.Workflows`; the live objects and the executor in `Application.Workflows`. The live `Workflow`
and `Job`/`Job<TState>` have the **same names** as their Domain models (another namespace) and wrap them as `Model`. The
setters of the models are `internal`: only `Runtime` writes a status, an order or an attempt.

- **`Runtime`** (singleton) is the only registry of live runs and the only thing that starts, interrupts and orders jobs.
  One lock covers the queue, the statuses and the executions, and nothing is awaited inside it. Events are published and
  changes handed to the store inside it, so their order is the order of the changes. For the same reason a publisher only
  queues.
- **`Job.RunAsync(ct)`** returns `null` when the work is complete or the `Problem` that stopped it. It continues from
  `State`, whoever calls it and whatever happened before. `SaveAsync(state, warnings)` stores where to go on, `Show` is
  for live progress only. `StoreAsync` stores a state without telling it, for what only matters if the process dies.
  `DiscardAsync` drops the unfinished work of a stopped job, and `RecoverAsync` puts right at start-up what a process that
  died left half done.
- **`Workflow`** adds its jobs in its constructor from its stored input, so the same input gives the same jobs.
  `OnIdleAsync(over)` runs when none of its jobs is at work, `LogOf(job)` places a job in the log, and `LogFailure`
  decides on which level a problem is written.

### Names

There are no ids. A run is known by its name and a job by its name inside its run; the workflow module sees only strings.
One rule, `Naming.Names` in `Shared`, tells names apart (NFC, ignoring case), and `Naming.FolderName` names the log and
cache of a run. A name whose folder form is taken is refused, and it is free again only when the old run has stopped and
its row, log and folder are gone. `IWorkflowStore` drops the buffered writes of what it deletes, and `Job.Announce`
publishes nothing once the job has left, so nothing late reaches a new run of the same name. `Generation` names a job
`{workbook name}/{worksheet name}` and keeps both parts in its `PresentationPlan`; the job name is never parsed.

### Order is priority

The list a user sees is the queue: the order of the runs and, within a run, the order of its jobs. There is no separate
priority. Of the jobs that are `Running` or `Pending`, the first `maxConcurrentWorksheets` have the places (`Queue.Placed`).
`Runtime.Dispatch` applies this after every change: a reorder, a resume, a pause, a job that ends, a new run, a new limit.

A job that loses its place is interrupted with `Interruption.Yield`. It drops the slide under way, saves the finished
ones, becomes `Pending` and goes on by itself when it has a place again. The higher job starts only when the lower one has
left, so there are never more jobs running than places.

```mermaid
sequenceDiagram
    participant U as User
    participant R as Runtime
    participant B as Lop10B (running)
    participant C as Lop10C (pending)
    Note over R: 2 places: Lop10A and Lop10B
    U->>R: move Lop10C to the front
    R->>B: interrupt (Yield)
    B->>R: 14 slides saved
    Note over B: Pending
    R->>C: run
    C->>R: complete
    R->>B: run
    Note over B: goes on at slide 15
```

A `Failed` job keeps its position for when it is resumed. A run that is over has no order, and a resumed one goes last.

### Statuses

```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> Running: gets a place
    Running --> Pending: gives its place up
    Running --> Paused: pause
    Pending --> Paused: pause
    Paused --> Pending: resume
    Running --> Complete
    Running --> Failed: a problem
    Failed --> Pending: resume
    Pending --> Cancelled: stop
    Running --> Cancelled: stop
    Paused --> Cancelled: stop
    Failed --> Cancelled: stop
```

`Pending` goes on by itself, `Paused` waits for the user. The status of a run is derived from its jobs
(`Statuses.Combine`) and never stored. Which command a status accepts is in `Statuses` (`CanPause`, `CanResume`,
`CanStop`, `CanDelete`).

- **Pausing is cancelling.** The job's token is cancelled, and the job saves, closes its files and ends. A user can then
  edit the workbook in Excel.
- **A command takes a list and answers with an `Outcome` for each item** (`Accepted`, `NotAllowed`, `NotFound`); one bad
  item does not affect the others. Reordering is all or nothing.
- **Deleting** a job needs it to be over; a run can be deleted at any time and is stopped first. The rows, the log and the
  picture cache go, the presentations on disk stay.
- **`attempt`** counts how often a user or a failure set a job going again. Giving a place up does not raise it.
- **After a crash** what was `Running` or `Pending` is `Paused`, exactly as after a normal stop. Nothing goes on by
  itself.
- `Runtime.Rebalance()` applies a new `maxConcurrentWorksheets` at once; `RebalanceHandler` calls it when the settings change.

## Messages and events

Inside the daemon every action is a Mediator message: requests are records implementing `IRequest<T>`, events derive from
`Event : INotification`. Messages live in `Messages/` of the owning Application module, handlers in `Handlers/` beside
them; each handler makes one call into an object or port. Objects publish through `IEventPublisher`, never through
`IPublisher`.

On the wire there are other types, defined in `SlideFiller.Protocol/Contract`. `PROTOCOL.md` describes all 25 requests and
14 events. Names are `module.action`, or `module.object.action` when a module has several objects, written by hand in
`MessageCatalog` and never derived from a type name.

`Server/` connects the two:

- **`Router`** and `Routes/` turn a wire request into a Mediator request and its answer back. Translation happens before
  the work starts, and an `ArgumentException` in it (a path that is not absolute, an extension that is not accepted) is
  `Protocol.InvalidBody`. Paths go through `Routes/Paths`.
- **`EventRelay`** turns internal events into wire events. An internal event it does not know stays inside.
- **`RunBoard`** keeps the tree run → workbook → worksheet that a client draws, built from the events. It gives every change its
  revision and sends it under one lock, so `run.list` holds exactly the changes up to the revision it names. A client
  that connects while worksheets run ends with the same tree as one that was there all the time. `Latest<T>` does the same for
  the settings and the update.
- **`WireModels`** gives log lines, settings and updates their wire form.

A new message needs: the wire record, one catalog line, a route or a relay, an example in `tests/fixtures/protocol`, and
its text in `PROTOCOL.md`. Tests fail when one of the first four is missing.

**Transport.** The pipe is `SlideFiller-{hash}` (the first 16 hex characters of the SHA-256 of the user name), opened with
`PipeOptions.CurrentUserOnly | Asynchronous`. StreamJsonRpc offers one method, `send(message, body)`, and one
notification, `event(type, body)`. A name is looked up in `MessageCatalog` and never resolved with `Type.GetType`. A body
is read strictly: a missing field, a `null` that is not allowed or an unknown field in `settings.update` is refused. A
client that falls 10,000 events behind is disconnected and reads again. A client that disconnects does not affect a run.

## Slide generation (`Application.Generation`)

### Before a run

`generation.compile` opens every workbook and template of the request once and reports every finding (`Compiler`): one
`CompiledWorksheet` per mapping × worksheet, with the presentation path, the number of rows, the problems that block and the
warnings, and beside them the problems of the whole run (`Generation.NameMissing`, `Generation.NameTaken`).
`generation.run` compiles again, starts nothing when there is a problem (`Generation.CompileFailed`, with both lists),
and else starts one `GenerationRun`. Runs are started one at a time (`Generator`), so two requests cannot take the same
run name or presentation name.

- The presentation is `{saveFolder}/{workbook name}/{worksheet name}{ext}`. Only presentations whose names give the same
  path after forbidden characters are replaced are numbered. A file already there is the warning
  `Presentation.WillOverwrite`, never a reason for a new number.
- A worksheet without rows beside others that have some is a warning and gets no job.
- A run that is `Pending`, `Running`, `Paused` or `Failed` owns its presentation names, because it may go on.
- What can only be found later, such as a workbook that is open in Excel when the job starts, becomes the error of the
  job.

The input of a run (`GenerationInput`) is stored with it, so later changes to a form do not touch it.

### Where a job goes on

`WorksheetJob` counts the slides in its presentation and goes on after them. The first chosen row is slide 1, and nothing
checks this. The count of the file is right, not the stored number.

| Saved state | What exists | What the job does |
|---|---|---|
| nothing | nothing, or an older result | makes slide 1; the first save replaces the older result |
| 9 slides | a file with 9 slides | goes on at 10 |
| 9 slides | a file with 12: it crashed before the state was saved, or the user added some | goes on at 13 |
| 9 slides | a file with 5: the user removed some | goes on at 6 |
| 9 slides | no file | slide 1, logs `Worksheet.StartedOver` |
| 9 slides | a file that cannot be read | fails with a `Template.*` problem about it and leaves it alone |
| any | a file with as many slides as rows, or more | is done |

`WorksheetState.HasFile` tells the job's own file from an older result. It is stored after the older file was emptied and
before the first save, while the undo record already says that there was no file.

A file the user edited in PowerPoint during a pause is taken as it is. Only what a new slide needs is checked
(`Presentation.Accepts`): without its layout the job fails with `Template.Changed`.

It goes on **from a position, not from content**. The workbook and the template are read as they are now, and positions
count after the row filter. With 50 rows instead of 32 it goes on from 10 to 50; with 5 it keeps its 9 slides and is
complete; a row inserted at the top can make a row appear twice. Guessing what the user meant by an edit would be worse
than a rule that fits in one sentence.

### Making the slides

- **Rows are read once.** The columns in use and the selected rows are read into memory and the workbook is closed
  before any slide work.
- **Working folder.** `{WorkingRoot}/{run}/{workbook}/{worksheet}`, each level `Naming.FolderName`; where two
  worksheets of a run give the same folder, the later one is numbered. It holds the pictures that wait for a save,
  `{SHA-256 of the bytes}.png`, and `save.undo` while a save is under way. A picture is written to a temporary file and
  renamed, and equal pictures are one file. The job empties the folder when it starts: what waited there belongs to slides
  that are made again.
- **Holding the file.** `IPresentationStore.Open` keeps the presentation, or the older result, open without sharing until
  the job stops. A file another program holds is `Presentation.Locked`. When a write fails and the save folder is gone or
  cannot be written to, the problem is `Presentation.FolderNotWritable`.
- **What stays.** Pause, stop, failure and crash keep the slides that are saved. A pause, a stop and giving the place up save
  the finished ones first. Stop and delete remove the working folder (`DiscardAsync`) and never the presentation. The folder of the
  run goes with its cache when the run is over or deleted, and a new run starts with both folders of its name empty.
- **Memory.** 90 rows with 6 MP photos and a face crop peak at about 650 MB, 20 worksheets with 1,000 rows of text at
  about 700 MB, of which some 85 MB are in use and the rest waits for the collector. `System.GC.ConserveMemory` = 6 took
  a tenth to a fifth off both and cost no time. The concurrent collector stays on: without it a run of text alone took a
  fifth less time, but one with a picture on every slide, which is what the app is for, a tenth more.
- **A full disk** fails the worksheet with `Daemon.DiskFull` (`DiskFullProblem.Caused` reads the `HResult`). What is
  durable stays, and a resume goes on.
- **The database is never ahead of the file.** `SaveAsync` runs only after a save. The warnings are stored before it
  (`StoreAsync`), so a crash in between loses none; those of slides the file does not have are dropped on resume.
- **When it saves.** A save goes through all slides in memory, so its cost still grows with their number. `SaveClock` waits 20 times
  as long as the last save took, at least 30 seconds and at most 5 minutes. A pause, a stop, giving the place up and the end save at
  once.
- **One slide at a time**: copy the template slide, fill the text (`TextComposer`, on every `TextBox` of the slide, and on
  the speaker notes when `fillNotes` is on), then place the pictures. `ct.ThrowIfCancellationRequested()` is called before each slide.
  A slide interrupted in the middle is dropped.
- **Text.** For each `TextInstruction` the first column with a non-blank cell wins. A cell with an error of Excel counts as
  blank (`Worksheet.GetRowErrors`, by the type of the cell, so a typed `#N/A` is a text). All blank gives empty text and
  one warning a row, `Row.TextsMissing`. The log names columns and error codes, never what a cell holds. A
  placeholder no column is bound to stays as it is written, so a forgotten one is visible.
- **Pictures** (`PicturePicker`). The columns are tried in turn and the first that gives a *usable* picture wins, then the
  fallback, then the template keeps its own. Example: column "Ảnh" has a dead link and "Ảnh cũ" a good one, so the slide
  gets "Ảnh cũ" and no warning. When no column works, blank ones included, all failed attempts are one `Picture.Missing`,
  also when the fallback took its place. A picture never fails a slide. Only a folder of the app that cannot be written
  stops the worksheet (`Daemon.DiskFull`, `Daemon.NotWritable`).
- **Pictures ahead** (`PictureQueue`). While a slide is made, the pictures of the next 3 rows are fetched and cropped, at
  most 8 at once in a worksheet. The slides take them in order. All worksheets together work on half as many pictures at a
  time as the processor has cores, so the user can go on working. Cutting and encoding is most of the time of a run
  with pictures. A stage is told only for the row at work.
- **Fallbacks and warnings.** What another column or crop makes good is logged as `Information`. What nothing makes good is
  a warning. A failure of the app itself (`Picture.ProcessingFailed`: a crop throws, a native library does not load) is
  always a warning, `Picture.Recovered` when the picture was found another way. There is one warning per picture at most.
- **What a cell may mean** is decided by `ImageSourcePolicy` alone: a full local path (only with `allowLocalPaths`), an
  `http`/`https` URL with a dotted DNS or IP host (a value without `://` gets `https://` first), or nothing usable. The
  fallback picture belongs to the author of the request and is exempt.
- **Warnings** are missing texts, missing pictures, pictures the app failed on, removed links to other slides, and the names the recipe uses that the files do not
  have (`MissingNames`: column, duplicate column, picture shape, placeholder), and nothing else. A missing column counts
  only when the worksheet has none of the columns of its instruction. The compiler and the job share that rule. They
  describe the file as it is: a slide made again is not counted twice, and `WorksheetState.Missing` keeps a name from
  being told twice after a resume.

`ImageCache` is one per run, shared by its jobs, in `Runs/Cache/{run folder name}`. Looking up and downloading a link happen once,
with retries from `Network.Retry` (not for an answer that will not change, such as 404). A link that gave no answer at all is
not remembered: the next row that needs it asks again. At most 4 downloads run at once,
capped by `MaxDownloadBytes`; a file is checked to be a real picture before it gets its final name. `Prefetch` warms the
next 3 rows. The folder is deleted when the run is over.

**A lost network never costs a picture** (`NetworkWatch`). When the retries of a link end without any answer, the servers of
the last 3 pictures, of the last 3 links looked up ahead and `github.com` are asked too: a `HEAD` for the root page, no
redirect followed. An answer, whatever it says, means that the link is broken. Without one the run waits, asks again after 1,
2, 4 … seconds up to `MaxRetryDelay` and shows `WaitingForNetwork`; the stuck link is asked at its own address. When something answers, the
retries start again from zero. The worksheets of a run share one wait, and a pause or a stop leaves it at once.

Downloads share one speed limit, `Network.MaxBytesPerSecond` (0 = unlimited). `CloudClient` asks for it for every part of
a body, so a change applies at once. `BandwidthLimiter` reserves the time each part takes, holds no lock while it waits,
and its wait does not count towards the timeout. The resolved download address of a cloud link may contain a token: it is
never logged, stored or sent.

### Files

Presentations are read from `.pptx` and `.potx` and written as `.pptx` or `.ppsx`. Files with macros are not accepted.
A presentation (`OpenXmlPresentationService`) is read whole into memory and its file closed. The template stays open for
the whole run, because every slide is copied from it. `SlideCopier` relies on the output having started as a copy of the
template:

- Relationship ids are kept, so the XML of the slide is copied as it is.
- The copy uses the output's own layout and notes master, found by URI.
- Template pictures and media are stored once and shared by all copies. `Shape.LinkImage` therefore gives a shape another
  part and never writes into the shared one.
- A template picture is also held by the slide master while the presentation is open, so that replacing it on a new slide
  does not destroy it and write it again for the next one. A save lets it go.
- Charts, diagrams, embedded objects and notes are copied for each slide. Comments, classic and modern, are left out
  without a word, together with the list of their authors.
- Links to other slides are left out and count as one warning per file.

**A run can have 50,000 slides**, so nothing done per slide may walk all slides or all parts. `AddSlide` returns the new
slide (never look it up by index), remembers the count and the next id, and writes the slide before it into the package and
lets its XML tree go. The trees took ten times the memory of the file. `Part.GetParentParts()` walks the whole package.

**Saved pictures are never in memory.** `Shape.LinkImage` gives a shape an image part that holds only the marker
`sf-picture:{hash}.png`, one part for each picture of a session. `PresentationStore` puts the pictures in when it saves:

1. It compares the entries of the presentation in memory with the zip directory of the file. An entry with the same name,
   length and CRC stays where it is. A marker is compared by the picture it names, because a part name is used again
   once its slide is gone.
2. It writes everything behind the last kept entry, which is little, to `save.undo` and flushes it. For a first save the
   record says that there was no file.
3. It cuts the file there and appends the new entries, the pictures uncompressed and streamed from disk. The parts that
   every save changes (`IsAlwaysNew`) go last, then the directory. So the next save cuts them off, and no unused bytes pile up.
4. It flushes, reads the new entries back (.NET checks their CRC), deletes the record and only then those pictures.

While the record is there the save is not done, and undoing it puts the old end back or deletes the file. This happens at
once when a save fails, at the start of the daemon, and before a resume, a stop or a delete. While the save folder is missing
the record waits, because a drive can come back: the working folder then stays, also when the run is stopped, and the next start
of the daemon tries again. A presentation that is whole, every entry with its CRC, is never cut: the save was done, or another
file has taken its place.

`ZipDirectory` writes the zip itself, with Zip64 where it is needed, because `ZipArchive` holds in memory what it adds.
Opening the file again replaces each uncompressed picture by a marker that says it is already there. A picture on slides
made before and after that is stored twice. When another program saved the file and compressed its pictures, they are loaded whole.

A `TextBox` is any element that holds paragraphs, so `OpenXmlTextBox.In` finds shapes, table cells and both forms of an
`mc:AlternateContent` alike. `OpenXmlSlide.WrittenParts` adds the parts beside the slide: charts (titles, labels and the
boxes drawn on them) and SmartArt, whose text is stored twice, as data and as the drawing PowerPoint shows.

`ShapeFrame` computes `Bounds`, which decides how an image is cropped. It applies the transform of every parent group
and takes a missing frame from the layout, then the master. `tests/fixtures/golden/*-shapes.json` pins the result.

Workbooks are read-only (`ExcelWorkbookService`, ExcelDataReader): `.xls`, `.xlsx`, `.xltx`, `.xlsb`, `.csv` and `.tsv`.
The sheets are read into memory on open and the file is closed. `CellText` gives a cell the text Excel shows by applying
the number format stored in the cell, in the culture of the machine; add no formatting of our own. The separator of a CSV
file is found among comma, semicolon, tab and `|`, unless the request names one.

`SummarizeWorkbookAsync` and `SummarizePresentationAsync` open a file, let the model describe itself and close it again.
Previews are apart: `SfSlideRenderer`, the only code that uses Syncfusion, renders the requested slides into
`Previews` and opens the file only when a PNG is missing. The fallback fonts of Syncfusion are used only when a font of
the file lacks a character it uses (`FontCoverage`): with any of them each text is looked up in all fonts of the machine,
which took longer than drawing the slide. Each slide gets a path or a problem.
`Setting.Preview.FallbackFont` replaces fonts the machine lacks; it is part of the cache key and never changes the
presentation. `Previews` is cleared at every start.

## Logs and persistence

**The log of a run is a file of data**, `Logs/Runs/{run folder name}.log`: one JSON object per line (`LogLine`). Clients read the
file themselves, and the state of each finished slide comes from there. There is no second store of slides and no request
to page through one.

- `at` says where a line belongs (`run`, `workbook`, `worksheet`, `row`), `attempt` how often that item was set going,
  `content` is a typed `LogContent` or `Problem`, and `message` one English sentence.
- `ILog.At(level, id)` goes one level deeper; the workflow module does not know what the levels mean. `Generation` writes a
  problem of a workbook once, on the workbook, even when it stops three jobs.
- `LineFile` numbers a line, writes it, flushes it, and only then announces it, so a line that an event announced can be
  read. A file opened again goes on after its last line; a line torn by a crash is ended first.
- Lines of `Information` and higher are sent as `run.logged`. `run.row.progressed` is live only and is
  written nowhere.
- A log that cannot be opened or written costs its lines, never the run.
- **No cell text and no password in any log.** A link from a cell may appear, in a `PictureProblem`.

The daemon's own log is `Logs/System/{start time}.log`, one file per run of the daemon, in the same form without `at` and
`content`. Sending a log line can itself log. Three rules stop a loop: a line produced while one is being announced is
announced after it; `ClientSession.Enqueue` cancels the session **before** it logs that the client fell behind; and a
failure to announce a line is written to the file only.

One SQLite database, `Runs/Data.db`, is accessed with EF Core. `WorkflowsDbContext` owns the tables `Workflows` and `Jobs`
and its migrations (`__EFMigrationsHistory_Workflows`). **No SQL in code**: every query, update and delete goes through EF
Core; the one exception is `DatabaseMigrator`'s `PRAGMA journal_mode=WAL`, which has no EF Core API. A schema change is a
**new EF migration in the module that owns the table**:
`dotnet ef migrations add <Name> --project src/Infrastructure/SlideFiller.Infrastructure.<Module> --context <Module>DbContext --output-dir Persistence/Migrations`
(install `dotnet-ef` 11.0.x as a local/scratch tool). Stored values stay plain text and number columns (UTC text
timestamps, JSON text): never switch a property to an EF value converter or a `DateTimeOffset` column without migrating
the data.

- `WorkflowStore` extends `BufferedRepository<TKey,TValue>`: `Save` keeps the last value per row, a timer writes the batch
  about every second, `FlushAsync` forces it. A batch that fails is merged back. A save only updates existing rows, so a
  late write cannot bring back a deleted one. `AddAsync`, the deletes and `SaveNowAsync` are written before they return.
- `StateCodec` (System.Text.Json, enums as strings, plus every `JsonConverter` registered in DI) is the only serializer of
  the input of a run and the state and error of a job. `fixtures/golden` pins the stored shapes.

## The recipe

`Domain.Generation.Recipes.Recipe` is part of the request of a run: a flat list of `Mapping`s, with no graph and no ids.
One `Mapping` is one template slide with its text and image instructions, fed by one or more worksheets. `RowFilter` has a
closed set of shapes (`AllRowFilter`, `IndexRangeFilter`, `PartitionBlockFilter`). The daemon keeps no library of recipes.
An input read from the database goes through `RecipeNormalization`, which turns `null` lists into empty ones.

## Image Processing

`SlideFiller.Infrastructure.Images` uses **NetVips** (the Domain's abstract `Image`, implemented by `VipsImage`), loaded via
`IImageLoader.Open(path)`. The crop pipeline is fully in-memory and the result goes straight into
the working folder of the worksheet (`Shape.LinkImage` names the file).

- **A picture keeps its own resolution.** It is cut to the proportions of the shape frame, never made smaller and never
  enlarged. The target size of `ICropper` says the proportions; `InterestOption` also chooses its region on a copy that
  just covers that size.
- `Open` gives an upright 8-bit image in sRGB, or grey: other profiles, CMYK and 16 bit are converted. A file cut off in
  the middle is an error, at the latest when its pixels are read.
- **A crop is looked for on a small copy.** `Image.ToPixels(size)` scales while libvips reads, so the detector and the
  interest crop never hold the picture at its own size. Doing so took 17 MB for each copy of a 6 MP photo, and a quarter
  more memory at the peak of a run. The region found is then cut from the original.
- **The PNG level** is 3 with the filter `Up`. Against the defaults of libvips photos take half the time and give files a
  third smaller; flat graphics differ little.
- **What goes into the slide** (`PicturePicker`) is always a PNG without metadata (`Image.Encode`), so nothing is compressed
  with loss a second time. When less than one pixel would be cut off, the whole picture is taken and no crop is looked
  for, so a face crop of such a picture succeeds without a face.
- A file that does not open is `Picture.NotAPicture`; one whose pixels cannot be read, or on which no crop finds anything to
  go by, `Picture.CropFailed`. A crop that throws on a readable picture is `Picture.ProcessingFailed`, and the next option has
  its turn. The message of the library goes to the run log on `Debug`, without the path.

- `ICropper.CropAsync(Image, Size targetSize, params RoiOption[] options)` → `Image?` — tries each `RoiOption` in
  order (`AnchorOption` via `IAnchorCropper`, `InterestOption` via `IInterestCropper`) and returns the first that
  succeeds; `null` if none do or `targetSize` is invalid.
- Image data travels as `Stream` (`ReadOnlyShape.OpenImage()`, `Shape.LinkImage(name)`).
- Face detection: `IFaceDetector.DetectAsync` (OpenCV YuNet; returns `DetectedFace` = `Face` + score), pooled via
  `YuNetPool` (generic `Pool<T>`, bounded by
  `Environment.ProcessorCount` — CPU-bound native work; unrelated to `MaxConcurrentWorksheets`).
- Always `using` for `Image`.

## Testing

### Packages (all test projects)

`Microsoft.NET.Test.Sdk`, `xunit.v3` (**not** `xunit` v2), `xunit.runner.visualstudio`,
`Microsoft.Testing.Extensions.TrxReport`, `FluentAssertions` 8.x, `NSubstitute` where mocking is needed. Match the
versions already used in the sibling test projects. `Directory.Build.props` adds `coverlet.collector` to test projects
(copy an existing test project's `.csproj`).

### Conventions

- Test naming: `[Method]_[Scenario]_[ExpectedResult]` — e.g. `Pause_BlocksAtNextCheckpoint_ButNotMidStep`.
- All test classes and methods carry English XML `<summary>` documentation.
- Tests are split into `Unit/` and `Integration/` folders in the larger projects.
- **InternalsVisibleTo**: when a test needs `internal` types, add
  `<InternalsVisibleTo Include="SlideFiller.XYZ.Tests" />`
  to the **source** project's `.csproj`.
- **NuGet transitivity pitfall**: `Directory.Build.props` sets `PrivateAssets="all"` on every `ProjectReference`, so
  NuGet
  packages from referenced projects do **not** flow into test projects. Add an explicit `PackageReference` for any
  package the test project uses directly (e.g. `Infrastructure.Persistence.Tests` references `Microsoft.Data.Sqlite` and
  EF Core itself).

### What NOT to unit test

`WorksheetJob` needs real `.xlsx`/`.pptx` files and real NetVips/OpenCV work, so it is covered by integration tests
(`Infrastructure.Workflows.Tests/Integration`), which run the real `Runtime` and `GenerationRun`: pause, stop, resume,
every row of the table in *Where a job goes on*, changed sources, crashes. Do not write unit stubs that bypass that
behaviour. The image tests skip when the faces fixtures are not downloaded.

Safe to unit test directly: `ZipDirectory`, `SaveClock`, `WorksheetFiles`, `ImageSourcePolicy`, `ImageCache` with fake ports,
`BufferedRepository`, `WorkflowStore` and `StateCodec` against a real SQLite file, `Runtime` with fake jobs and an
in-memory store, `RunBoard`, and the message handlers.

**Never wait for a guessed time.** A test that pauses "after a while" fails on a fast or a slow CI machine. Stop at an event
instead (`WorkflowTestHarness.PauseAfter(slide)`), or wait for a condition that is certain to come. When a test is red only
on CI, widen the suspected gap with a temporary `Thread.Sleep` in the code until it is red here, then fix it.

- `RuntimeRandomTests` sends random commands and checks the rules of the queue after each.
- `SlideFiller.Tests/Server` runs an in-process daemon on a unique pipe with two clients; `DaemonProcessTests` starts the
  real process. One test runs the Python example of `PROTOCOL.md`.
- `SlideFiller.Protocol.Tests` compares the JSON of every wire type with `fixtures/protocol`. A red test there means the
  contract changed.

## Development Patterns

### Folder structure — technical roles

**Domain** projects are organized by business concept (`Presentations/`, `Jobs/`, `Cropping/`). **Application** and
**Infrastructure** projects are organized by technical role; inside a role folder,
split by object type only when it holds many files, and keep small folders flat. A module creates only the folders it
needs.

- Application: `Ports/` (interfaces a third party implements: `IFileStore`, `IImageLoader`, `IWorkflowStore`),
  `Services/` (runnable classes: `Runtime`, `Compiler`, `Generator`),
  `Logic/` (pure helpers and policies: `ImageSourcePolicy`, `TextComposer`), `Models/` (request/summary/progress data).
- Infrastructure: `Adapters/` (wrappers of a library: `OpenXml*`, `Excel*`, `Vips*`, `YuNet*`), `Services/` (implementations of
  Application contracts), `Persistence/` (DbContext, repositories, `Migrations/`), `Serialization/` (JSON converters and
  repair of deserialized models).
- `Registration.cs` stays at the project root. There is no `Options/`, `Extensions/` or `Contracts/` folder; an
  extension class sits beside the type it extends.
- A file may mix an interface and its implementation (`AnchorCropper.cs`); it goes where its main role is (`Services/`).
- Folder names are plural when the singular would collide with a type inside it (CS0118). **Namespace mirrors the
  physical folder path 1:1** below the project root (e.g. `Application.Workflows/Services/Runtime.cs`
  → `SlideFiller.Application.Workflows.Services`). Rider's *Adjust Namespaces* does the rewrite after a
  `git mv`.

### Coding style

- `record` for DTOs/value objects; `sealed class` for services; `internal` unless it needs to be public.
- File-scoped namespaces.
- `ConfigureAwait(false)` in all library/module async code.
- Primary constructors for services: `public sealed class Foo(IBar bar) : IFoo`.
- Extension members (C# 14) where the surrounding file already uses them (see DI Registration Methods).
- Class names: max three words.
- `#region` / `#endregion` to delimit logical sections within a file — never plain `//` comments as separators.
- All public APIs have XML documentation comments.
- New source files carry the repo's copyright header (`tools/ApplyCopyright` applies it).

## Security Patterns (CodeQL)

CodeQL config lives at `.github/codeql/codeql-config.yml` and excludes `tests/**`. A pull request is scanned for C# and
the workflows, `main` also for TypeScript and Rust.

### Path injection (`cs/path-injection`)

`Path.GetFullPath()` is CodeQL's recognized sanitizer. Apply it at every entry point that receives a user-supplied path:

```csharp
filePath = Path.GetFullPath(filePath); // method entry — breaks the taint chain
```

`NameAndPaths.UserPath` is `%LOCALAPPDATA%\SlideFiller` (the local application data folder on other systems), or the
folder in the environment variable `SLIDEFILLER_USER_PATH` (the tests use it). Both are wrapped in `Path.GetFullPath`, so
all derived paths inherit the sanitization. **Do not remove those wrappers.**

`NameAndPaths` lives in `SlideFiller.Infrastructure.Storage/Services/NameAndPaths.cs`; Application code sees only
`IWorkspace` (cache root, working root, run log folder). Layout under `UserPath`, which is also what `daemon.getInfo`
answers as `folder`:

```
UserPath/                  — per-user, so other users of the machine cannot read or plant files in it (the shared OS
│                            temp folder is deliberately not used)
├── Settings/UserSettings.json   — SettingsFolder
├── Runs/                        — RunsFolder
│   ├── Data.db                  — SQLite: Workflows / Jobs
│   ├── Cache/{run}/{hash(url)}  — IWorkspace.CacheRoot; ImageCache. Shared by the run's jobs, deleted when the run is
│   │                              over (`OnIdleAsync`); a paused run keeps it
│   └── Working/{run}/{workbook}/{worksheet}/ — IWorkspace.WorkingRoot; waiting pictures and undo record of a worksheet
├── Previews/{hash(path)}/{ticks}-{hash(font)}/{n}.png   — PreviewsFolder; slide previews, see ISlideRenderer
├── Logs/System/                 — LogsFolder.SystemPath (the log of the daemon, one file per run)
└── Logs/Runs/{run}.log          — LogsFolder.RunsPath (one NDJSON file per run)
```

`{run}` is `Naming.FolderName(name)`. The single-instance lock is a file at
`{LocalApplicationData}/SlideFiller/{pipe name}.lock`, whatever `UserPath` is. Nothing is moved from the folders of
earlier builds (`Data/`, `Cache/`, `Logs/Workflows/`), and they are not deleted.

### Resource injection (`cs/resource-injection`)

SQLite connection strings must use `SqliteConnectionStringBuilder`, never string interpolation:

```csharp
// ✅
new SqliteConnectionStringBuilder { DataSource = filePath }.ConnectionString
// ❌ — trips cs/resource-injection even with a sanitized filePath
$"Data Source={filePath}"
```

### Log forging (`cs/log-forging`)

Strip line endings from path values before logging. `SettingManager` has a `private static string L(string? s)` helper
for this; replicate the pattern in any new service that logs file paths from external input.

## Known gaps (verified in code — don't "fix" silently, raise with the user)

- A row inserted or deleted above the saved position during a pause shifts the rest, so a row can appear twice or be
  missing. This is intended (see *Where a job goes on*).
- After a crash, the slides since the last save are made again, up to 5 minutes of work with a very large file.
- When a run is deleted while the drive with a half saved presentation is away, that save is not undone.
- When a stopped run still has a save to undo and a newer run with the same presentation is cut off in a save too, the
  older undo runs first and can take saved slides of the newer run.
- When the database is deleted as damaged, a save that was cut off at the same moment is not undone.
- A formula saved without its result (some tools write such files) reads as an empty cell; nothing is calculated.
- The names of the series and categories of a chart come from its data sheet and are not filled. The newer chart types
  (waterfall, treemap, funnel and the like) are copied as they are, titles included.
- A filled SmartArt graphic keeps the text sizes and the layout of the template until someone edits it in PowerPoint.
- The slide preview does not draw a SmartArt graphic of a file the daemon made: the Open XML SDK writes absolute part names,
  and Syncfusion looks for relative ones. Both are allowed by the format, and templates from PowerPoint are drawn.
- A name used both as `{{v}}` and as a section `{{#v}}` in one text box can still print the name of a .NET type.
- A dot in the name of a placeholder reads a property: `{{S.T.T}}` is offered as `S`. A column header with dots needs a
  placeholder without them.
- The password of a workbook is stored in plain text in the database, as part of the input of the run.
- An image URL that points to a private network or the local machine is allowed: `ImageSourcePolicy` checks only the
  scheme and the host shape.
- A full disk is told as `Daemon.DiskFull` only where the daemon writes files of a run; the database and the settings
  still give `Daemon.Failed`.
- StreamJsonRpc sets no message-size limit; the pipe is protected only by `CurrentUserOnly`.
- Installing an update was tried on Linux only, with a package put where the daemon downloads it to.
- Linux has no taskbar progress without an end, and Windows reports a click on a notification only while it is on the screen.

## Invariants Checklist

- [ ] Each module has a root `Registration.cs` with its DI setup
- [ ] Dependencies point inward only, `Protocol` is used only by the exe and the client, and the workflow module has no
  business concept; `SlideFiller.Architecture.Tests` stays green
- [ ] Domain holds only what exists when the system is not running: no `Task`/`ValueTask` member, no `Lock`, no hook,
  no runtime flag
- [ ] Infrastructure implements only ports that need a third-party library
- [ ] Application code has no `File`/`Directory` call and no framework package
- [ ] Only `Runtime` writes a status, an order or an attempt, and only under its lock; nothing is awaited in that lock
- [ ] There are never more jobs running than places, not even while one takes over from another
- [ ] A job is run in one way only; nothing tells it whether it ran before
- [ ] `WorksheetJob` calls `ct.ThrowIfCancellationRequested()` before every slide, never in the middle of one
- [ ] The stored position is never ahead of the presentation, and the slides in the file are what counts
- [ ] A save never touches the bytes before the last kept entry, and writes a flushed undo record before it cuts the file
- [ ] A picture is deleted from the working folder only after it is durable in the presentation
- [ ] Nothing done per slide walks all slides or all parts of the file
- [ ] Every change of a run is sent with a new revision under the lock of `RunBoard`, and `run.list` reads under it
- [ ] Every wire name is listed by hand in `MessageCatalog` or `ProblemNames` (no `Type.GetType` on wire input)
- [ ] An expected failure is a `Problem` with a wire name, not an exception
- [ ] No text for users in the daemon, and nothing depends on the wording of `Message`
- [ ] No cell text, password or resolved download address in a log, an event or a stored error
- [ ] The daemon stops by pausing runs, never by cancelling them, and no client can keep it from stopping
- [ ] An image-source cell value reaches the network or the file system only through `ImageSourcePolicy.Classify`
- [ ] A late or failed store write never brings back a deleted row and never loses a queued one
- [ ] Async library code uses `ConfigureAwait(false)`
- [ ] `record` for data, `sealed` for logic by default
- [ ] Image handling uses `Image` / NetVips; byte arrays only at boundaries
- [ ] All public APIs have XML documentation comments
- [ ] Serilog never writes to stdout, stderr only
- [ ] A path from a client is checked in `Routes/Paths`; any other path from outside goes through `Path.GetFullPath()`
- [ ] SQLite connection strings use `SqliteConnectionStringBuilder`, not string interpolation
- [ ] Only damage that SQLite reports deletes the database; a settings file that cannot be read is never written over
- [ ] No SQL in code, and schema changes are EF migrations in the module that owns the table
- [ ] A deserialized stored input gets its `null` lists replaced by empty ones
