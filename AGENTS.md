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

```bash
# Build
dotnet build SlideGenerator.slnx

# Build release
dotnet build SlideGenerator.slnx -c Release

# Run the desktop app
dotnet run --project src/SlideGenerator/SlideGenerator.csproj

# Run all tests (license-gated tests skip without the key, see below)
dotnet test SlideGenerator.slnx

# Run tests for one project
dotnet test tests/Application/SlideGenerator.Application.Recipes.Tests/SlideGenerator.Application.Recipes.Tests.csproj
```

- SDK: .NET 11.0 (`global.json` pins `11.0.100`, `rollForward: latestMajor`, prerelease allowed) and the
  `Microsoft.Testing.Platform` test runner. The solution uses the XML-based `SlideGenerator.slnx` (no `.sln`).
- CI (`.github/workflows/ci.yml`) restores and builds the solution, then runs `dotnet test` **per test project**
  (`--report-trx`) on 6 OS/arch runners.
- **Syncfusion license** has two moments. At **build time** the `GenerateLicenseKey` target in
  `SlideGenerator.Infrastructure.Documents.csproj` reads `SYNCFUSION_LICENSE_KEY` from the repo-root `.env` (copy
  `.env.example`; takes precedence) or from the environment and bakes it (XOR-obfuscated) into a generated
  `SyncfusionLicense` class that `AddDocumentServices()` registers. At **test run time** the license-gated tests (`WorkflowTestHarness.HasLicense()`) check the same variable in the
  environment and fall back to the repo-root `.env`, so a populated `.env` is enough: `dotnet test SlideGenerator.slnx`.
  A missing key becomes `empty` → evaluation behavior and those tests skip. `HasLicense()` only checks that the variable
  is non-empty, so an invalid key still runs them (and some Documents tests then fail).
- **GitHub Packages**: `SlideGenerator.Infrastructure.Images` depends on per-platform
  `SlideGenerator.OpenCvSharp4.runtime.*`
  packages hosted at `nuget.pkg.github.com/thnhmai06`. `nuget.config` reads credentials from `%GITHUB_USERNAME%` and
  `%GITHUB_TOKEN%` — set both before restoring.

## Solution Layout

Clean Architecture in four rings; inside each ring the code is a modular monolith — **one project per layer × module**,
named `SlideGenerator.{Layer}.{Module}`.

```
├── src/
│   ├── SlideGenerator/                  — the exe (composition root): Program, Composition, SingleInstanceLock, appsettings.json
│   ├── SlideGenerator.Shared/           — shared kernel: Sha256, Naming, TextNormalization, Math (no business rules)
│   ├── Domain/                          — business rules, synchronous, no I/O
│   │   ├── Cloud          ContentInformation
│   │   ├── Documents      Presentation/Slide/Shape/Paragraph/TextPart + Workbook/Worksheet abstract classes, their
│   │   │                  identifiers/types, and the WorkbookSummary / PresentationSummary models
│   │   ├── Generation     JobSpecification, JobSnapshot, JobStatus, JobPhase, WorkflowSnapshot, Request
│   │   ├── Images         cropping options (RoiOption …), Face / DetectedFace
│   │   ├── Recipes        Recipe, Mapping, Instructions, RowFilter, RecipeEntry/RecipeInput
│   │   └── Settings       Setting (+ Network/Performance)
│   ├── Application/                     — contracts that need third-party implementations, plus what is buildable from them
│   │   ├── Cloud, Documents, Images, Logging, Storage     technical ports (IFileStore is the file-system port);
│   │   │                  Documents: IWorkbookService / IPresentationService open and summarize documents
│   │   ├── Generation     IService, Service, JobExecutor, ImageCache, workflow controller, persistence/progress contracts
│   │   ├── Recipes        IRecipeRepository, IRecipePackageService
│   │   ├── Settings       ISettingManager
│   │   └── Workflows      generic Workflow Engine (WorkflowEngine, PauseGate, IWorkflowRunner …)
│   ├── Infrastructure/                  — implementations with a technology
│   │   ├── Cloud, Documents (Syncfusion + Stubble), Images (NetVips + OpenCV), Settings
│   │   ├── Generation     GenerationDbContext (+ migrations), repositories, AppWorkspace, Progress
│   │   ├── Recipes        RecipesDbContext (+ migrations), repository, *.recipe packages, JSON format
│   │   ├── Persistence    DatabaseMigrator (shared by the module contexts)
│   │   ├── Logging        Serilog file/console formats
│   │   └── Storage        NameAndPaths, LocalFileStore, AppWorkspace
│   └── Host/SlideGenerator.Host.Desktop — Avalonia UI library (MVVM, Features/, Services/, Shell/, Bootstrap/)
├── tests/                              — one test project per source project with logic, mirroring src
│   ├── SlideGenerator.Architecture.Tests   layer rules checked on the csproj files
│   ├── SlideGenerator.Tests                tests of the exe project
│   └── fixtures/                           shared data; golden/ pins the persisted JSON shapes, legacy-schema-001.sql the old schema
├── scripts/ApplyCopyright/             — build-time tool (in the slnx, not a module)
├── plans/                              — clean-architecture.md (the refactor plan and its result log); not source of truth for code
└── .github/                            — workflows (ci, codeql, qodana, sponsors), codeql config, CODEOWNERS
```
### Module map (current)

Domain/Application/Infrastructure are split per module: **Cloud** (storage + download), **Documents** (Presentation/Workbook
definitions and ports), **Images** (`Image`, `IImageLoader`, NetVips, plus cropping, face detection and interest
cropping), **Recipes** (recipe definition, planner, per-row generation `JobExecutor`, `RecipeJobRunner`,
`TextComposer`, `ImageCache`; Domain holds `OutputPlan`), **Settings**, **Workflows** (generic engine plus a job layer:
`JobsWorkflow`, `JobGate`, `WorkflowController`, repositories; jobs carry an opaque `Payload`/`Resource` and a string
`Phase`, and the work is supplied through `IJobRunner`/`IJobScope`), **Logging** (ports in Application, Serilog in
Infrastructure). `Domain.Workflows` holds `JobStatus`, `WorkflowStatus`, `JobSnapshot`, `WorkflowSnapshot`, `RequestStatus`.
`Application.Recipes` serializes plans through the `IPlanCodec` port (implemented in `Infrastructure.Recipes`). Network retry uses Polly (`ImageCache.RetryAsync`); `Image.ToPixels()` gives the cropper raw pixels without a PNG round trip; `Architecture.Tests` enforce the module edges. No `Utilities`
files: helpers are named for what they do and live in their module (or `SlideGenerator.Shared` when general).
The former `Generation` module no longer exists. The `Workflows`/`Jobs` tables were redesigned (opaque payload columns):
`WorkflowsDbContext.Migrate` drops the old tables and journals once, so earlier run history is not carried over; the
`Recipes` table is unchanged. Migrate `Recipes` before `Workflows`.


The host is the Avalonia application started by `src/SlideGenerator`, a single in-process process. **There is no IPC
layer.** ViewModels depend on `SlideGenerator.Application.Recipes.Services.IService` and friends directly.

Modules removed in the past and not to be reintroduced by accident: WorkflowCore, `Cryptography`, `Coordinator`,
`Acquisition`, `Collector`, the Recipe `Node`/`Edge` graph model, DbUp and Dapper (EF Core replaced them).

## Architecture: Clean Architecture, modular monolith per ring

SlideGenerator automates PowerPoint generation from Excel data and templates. Each request runs as one `Workflow`
(a plain in-process `Task`, managed by a generic Workflow Engine) that fans out into concurrent `Job`s, driven from the
Avalonia UI through the `IService` facade.

### Dependency rules (enforced by `SlideGenerator.Architecture.Tests`)

- Source dependencies point inward: Host/exe → Infrastructure → Application → Domain. Domain references only Domain and
  `SlideGenerator.Shared`; Application references only Domain, Application and Shared; Infrastructure never references
  the Host.
- Domain and Application carry no framework or I/O package: no Serilog, Syncfusion, NetVips, OpenCV, SQLite, EF, Dapper,
  DbUp, Avalonia or `System.Text.Json`. File access goes through `IFileStore`; the paths of the user's folders through
  `IWorkspace`; logging through `Microsoft.Extensions.Logging` and `IFileLoggerFactory`.
- Domain knows nothing of serialization or transport (no JSON attributes, no HTTP wording): converters, discriminators
  and the repair of a deserialized model (`RecipeNormalization`, `RowFilterJsonConverter`) live in Infrastructure.
- Model conventions (set by the Domain, follow them in the other rings): a child model does not repeat its parent's
  identity (`ShapeSummary` carries no slide); members are short and do not repeat the type name (`Path`, `Name`,
  `SlideCount`, `Created`); a value derived from state is a property, not a `GetXxx()` method; a small value is a
  `readonly record struct`, and its helper types (identifier, enum, summary) live in the main type's file.
- A module's Infrastructure project implements its own Application contracts and does not reference another module's
  Infrastructure (the shared helper projects `Infrastructure.Persistence` and `Infrastructure.Storage` are the exception).
- Every `ProjectReference` carries `PrivateAssets="all"` (`Directory.Build.props`), so packages never flow to
  referencing
  projects: each project, exe and test project declares the packages it uses.
- Predictable failures are outcome enums/results; exceptions are for abnormal situations.
- Known deviation: `Host.Desktop` still references Infrastructure projects (ViewModels use `NameAndPaths`, recipe
  persistence and format types, settings and progress types). Cutting that needs those types behind Application
  contracts.

### DI registration

A service implemented in Application is registered by that module's `Registration.cs` in Application, never by an
Infrastructure module; an Infrastructure module registers only the contracts it implements.

Each module has a root `Registration.cs`. The exe wires them in `src/SlideGenerator/Composition.cs`, which `Program`
passes
to the Host as `new App(Composition.Compose)`:

| Module                    | Extension method                                                                           |
|---------------------------|--------------------------------------------------------------------------------------------|
| Infrastructure.Logging    | `AddLoggingServices()` (needs a Transient `LoggerConfiguration`)                           |
| Infrastructure.Storage    | `AddStorageServices()` — `IFileStore` (`LocalFileStore`) and `IWorkspace` (`AppWorkspace`)  |
| Infrastructure.Settings   | `AddSettingsServices()`                                                                    |
| Infrastructure.Cloud      | `AddCloudServices()`                                                                       |
| Infrastructure.Documents  | `AddDocumentServices()` (also registers the Syncfusion license)                            |
| Infrastructure.Images     | `AddImageServices()`                                                                       |
| Infrastructure.Recipes    | `AddRecipeServices()`                                                                      |
| Application.Workflows     | `AddWorkflowEngine<TKey,TState>()` — generic, called from `AddJobWorkflows()` (job layer, in Application.Workflows) and `AddRecipeApplication()` (the generation use case)     |
| Application.Recipes    | `AddJobWorkflows()` (job layer, in Application.Workflows) and `AddRecipeApplication()` (the generation use case)                                                               |
| Application.Images        | `AddImageApplication()` — `ICropper` and its anchor cropper (needs `IInterestCropper` and `IFaceDetector` from Infrastructure) |
| Application.Documents     | `AddDocumentApplication()` — `TextComposer` (needs `ITemplateEngine` from Infrastructure)  |
| Infrastructure.Workflows | `AddWorkflowServices()`                                                            |
| Host.Desktop              | `AddDesktopServices()` (event bus, progress hub, localization, theme, dialogs, ViewModels) |

Extension-member (C# 14 `extension(IServiceCollection services)`) vs classic `this IServiceCollection` syntax: match the
file you are editing. A container built by hand (the integration `WorkflowTestHarness`) must register every dependency a
new constructor parameter needs — compile does not catch a missing registration and only the license-gated tests fail.

### Startup / shutdown sequence

`Program.Main` (`src/SlideGenerator/Program.cs`):

1. `VelopackApp.Build().Run()` (install/update hooks, may exit the process).
2. Build bootstrap configuration (`appsettings.json`, env vars, command line).
3. Single-instance guard (`SingleInstanceLock`).
4. `BootstrapSystemLogger` — Serilog file + **stderr** console sink, sets static `Log.Logger`. Not passed through DI.
5. Migrate the shared `Data.db`: `Registration.MigrateDatabase` of `Infrastructure.Workflows` and
   `Infrastructure.Recipes`
   (EF Core migrations, one history table per module; creates `Data/` first).
6. Register process-wide exception handlers, then start Avalonia's classic desktop lifetime with
   `App(Composition.Compose)`.

`App.InitializeAsync` then: `NameAndPaths.InitializeDirectories()` → **resolve `IProgressHub` first** → load settings →
apply theme/language → `IService.InitializeAsync()` (crash-resume) → fire-and-forget update check.
`IProgressHub` must be constructed (subscribed) **before** `IService.InitializeAsync()`: crash-resumed workflows are
scheduled
immediately and a late subscriber would miss their first events.
On shutdown (`ShutdownRequested`), `IService.ShutdownAsync()` runs, then settings are saved. Shutdown **cancels** every
running workflow: its jobs end `Cancelled` and their `.partial` files are deleted, so a normal close does not resume on
the next start — only a crash/kill leaves resumable `Pending`/`Running` rows.

## Request → Workflow → Job flow

One **Request** (what the user submits in the Run dialog) is executed by one **Workflow**, which contains one **Job**
per worksheet/presentation pair — a Job produces exactly one output `.pptx`.

`IService` (`Application.Recipes/Services/Service.cs`) is the only surface the UI uses:

- `PreviewAsync(request)` — computes the job list and, per job, a `ConflictKind` (output-path collision, or the
  non-blocking `OverwritesExistingFile` warning) and a `JobProblem` (`WorkbookNotFound`, `TemplateNotFound`,
  `InvalidTemplateSlide`, `InvalidRowFilter`; a blocked job has `PlannedJob.IsBlocked`). Cheap checks only — never opens
  a
  workbook/presentation. Spawns nothing and never throws on conflicts.
- `CreateAsync(request)` — reads the recipe, flattens it to jobs, rejects any job with a `JobProblem` or an output-path
  conflict, persists the `WorkflowRecord` (status `Pending`), then makes a **single**
  `IWorkflowController.StartWorkflowAsync` call that persists one `Pending` job row per job and starts the workflow.
  Calls are serialized by a `SemaphoreSlim` so two concurrent requests cannot both pass the conflict check. Returns
  immediately; not throttled by `MaxConcurrentJobs`. Sheet existence and slide-index upper bound are only checked when
  the job starts.
- `StopAsync` / `PauseAsync` / `ResumeAsync(workflowId)` — act on the **whole workflow** (one controller call, never
  one per job) when its current status makes it eligible, returning `PartialResult(1,0)` or `PartialResult(0,1)`
  (skipped). `StopAllAsync` / `PauseAllAsync` are bulk variants. There is no per-job control.
- `ListActiveAsync` / `ListCompletedAsync(includeLogs)` — `IReadOnlyDictionary<string, Summary>` keyed by workflow id.
  Pass `includeLogs: false` for list views (reading/parsing the `.log` file is the expensive part).
- `DeleteAsync` (stops the workflow first and **waits for it to exit**, so no running job can re-create rows after the
  delete) / `DeleteAllCompletedAsync`. Both also delete the workflow's `.log` file.

**Identity**: `workflowId` is a GUID minted in `CreateAsync` (it is also the id that groups the workflow's jobs);
`JobId` is a plain 0-based `int` ordinal within the workflow.

**Building jobs** (`Service.BuildJobs`): one `JobSpecification` per (mapping × worksheet source) pair, every value
already resolved (workbook path, sheet, template presentation + slide index, instructions, `UsedColumns`, `RowFilter`).
Output path = `{SaveFolder}/{workbook name}/{sanitized sheet name}{ext}`. A job needs nothing else to run or resume — no
recipe or workbook lookup — so editing/deleting a recipe never affects existing workflows.

**Conflict guard**: no recipe-level lock; multiple active workflows for the same recipe are allowed. Instead
`CreateAsync` throws if two jobs of the request share an output path (`FindDuplicateOutputPath`) or if a job's output
path equals one claimed by an already Pending/Running/Paused job of another workflow (`GetActiveOutputPathsAsync`).

**Status** is two-level. A workflow stores its own lifecycle status (`Workflows.Status`: Pending / Running / Paused /
Complete / Cancelled / Error — the `JobStatus` enum is reused), assigned only by `WorkflowObserver`. A job's
status (`Jobs.Status`) is assigned only by `JobsWorkflow`. The status shown for a request is **derived**
and never persisted: `RequestStatusRules.Derive` (`Application.Recipes/RequestStatus.cs`, shared by `Service` and the
Desktop
UI) → any Running/Pending job → `Running` (or `Paused` when the workflow itself is stored as `Paused`, since pause acts
on the workflow without rewriting job rows); else any Paused → `Paused`; else all Cancelled → `Cancelled`; else all
Error → `Error`; else some Error → `CompletedWithError`; else `Complete`. `ListCompletedAsync` returns every request
that
is not `Running`/`Paused`. `Summary.Phase` (`WorkflowPhase`) is recomputed on every list call (`DeriveWorkflowPhase`).

## Workflow Engine (`SlideGenerator.Application.Workflows`)

Fully generic and domain-free: no `Job*`/`Workflow*` Generation types, Syncfusion, settings or SQLite references. It
runs
one unit — a *workflow* — and knows nothing about jobs.

- `IWorkflowEngine<TKey,TState>` / `WorkflowEngine<TKey,TState>` — `InitializeAsync(resumeSource)`, `ShutdownAsync`,
  `StartWorkflowAsync`, `PauseAsync`, `ResumeAsync`, `StopAsync(key, waitForExit = false)` (with `waitForExit` it
  returns
  only once the workflow task has fully unwound). Each workflow runs on its own `Task.Run`, tracked in an
  in-memory `ConcurrentDictionary`. Starting a duplicate key throws. The engine imposes **no** concurrency limit.
- `IWorkflowRunner<TState>.RunAsync(initial, IWorkflowContext<TState>, ct)` — the domain half. `IWorkflowContext` offers
  `IsResume`, `ReportAsync(state, durable, ct)` and `CheckpointAsync(ct)`.
- `IWorkflowObserver<TKey,TState>` — `OnProgressAsync`, `OnPausedAsync`, `OnResumedAsync`, `OnTerminalAsync`. The engine
  never inspects `TState`; every transition is forwarded here. The "starting execution" tick is published before the
  runner starts.
- `IWorkflowResumeSource<TKey,TState>` → `PendingWorkflow` list for crash recovery.

**Pause/stop** use `PauseGate` (one per running workflow, engine-owned): `Pause()`/`Resume()` toggle a swappable
`TaskCompletionSource`; the runner calls `CheckpointAsync` before each row, so pausing is cooperative and happens
**between rows**, never mid-row. Every job of a workflow shares the workflow's gate. `StopAsync` cancels the workflow's
CTS *and* resumes the gate so a paused workflow observes the cancellation immediately. `ShutdownAsync` does the same for
every
workflow, then awaits them all.

**State ownership**: `RunAsync` is the only place that creates a new `TState`. On normal completion its *return value*
is the terminal state; on cancel/fault the terminal state is the last one passed to `ReportAsync` (cached per running
workflow). Outcome mapping: `Completed` / `Cancelled` (`OperationCanceledException` while cancellation was requested) /
`Faulted` (anything else, logged).

## Slide generation (`Application.Recipes` runs, `Application.Workflows` schedules)

**Concurrency (`MaxConcurrentJobs`)** is the *only* concurrency/RAM control (default 5, `Setting.PerformanceSetting`).
It caps **jobs across all workflows**: `JobGate` (`Services/Jobs/JobGate.cs`) wraps a `SemaphoreSlim`. On every `AcquireAsync` it
re-reads the limit (values below 1 are treated as 1) and swaps in a **new** semaphore only when the value changed;
each lease releases the exact instance it acquired from, so a swap mid-job cannot cause `SemaphoreFullException`. A
paused
workflow keeps its running jobs' slots (they hold their workbook/presentation open). There are no per-operation gates
(download/edit/save). A settings change applies to jobs that start afterwards.

`WorkflowController` (`Services/Workflows/WorkflowController.cs`, `IWorkflowController`) is a thin adapter: `StartWorkflowAsync`
persists one `Pending` job row per job and **flushes it immediately** (so conflict checks see them right away), wraps
`JobsWorkflow` in a `LoggingWorkflowRunner`, and hands it to the engine. `ShutdownAsync` shuts the engine
down *then* flushes the jobs repository.

`JobsWorkflow : IWorkflowRunner<WorkflowSnapshot>` (`Services/Workflows/`) loads the workflow's unfinished jobs
(Pending/Running/Paused rows) and runs them concurrently through `JobExecutor`, each throttled by `JobGate` and each
checkpointing through the workflow's gate (also once right after acquiring a slot, so a job queued while paused does not
start). It is the only place a job's `JobStatus` is assigned: reports → `Running`, finish → `Complete`, an exception →
`Error` (the siblings keep going), cancellation → `Cancelled` (rethrown so the engine reports the workflow cancelled).
It owns one `ImageCache` for the whole workflow (see below), disposed when `RunAsync` unwinds — a pause does not unwind,
so a paused workflow keeps its downloads. A job that does not complete always discards its `.partial` working file.

`JobExecutor` (`Services/Jobs/JobExecutor.cs`) runs one job:

```
CreatingOutput → Generating (→ Done)
```

- **Rows are read once.** The source workbook is opened, the used columns of the header map (`UsedColumns`, `null` =
  all)
  and the selected rows are read into memory (`Utilities.ReadRows`), and the workbook is disposed before any slide work.
- **Working file.** The job never writes to its final output path directly. It writes `{name}.partial.pptx` next to it
  (`JobOutput.GetPartialPath`; the extension is kept because the presentation opener derives the type from it) and, once
  every row succeeded, saves, disposes and `File.Move(overwrite: true)` onto the final path. An existing result
  therefore
  survives a failed/cancelled run, and a `.partial` is never mistaken for a result. A crash keeps the `.partial` so the
  job can resume from it. `PreflightCleanup` runs only when `!context.IsResume` and only removes the partial.
- **CreatingOutput**: copy the template to the working path and strip its slides (or reopen the existing partial on
  resume).
- **Generating** — one pipeline **per row**, in order: append the row's cloned template slide (reused if a resume finds
  it already saved), fill its text (`BuildRowTextValues` + `TextComposer`; for each `TextInstruction` the first
  non-empty
  cell across its columns wins), then its images (below). Before each row: `ct.ThrowIfCancellationRequested()` +
  `context.CheckpointAsync(ct)` — never mid-row.
- **Save cadence.** The working file is saved every `SaveEveryRows` (10) rows or `SaveEveryInterval` (5 s), and after
  the
  last row. `CurrentIndex` is persisted (`ReportAsync`, non-durable) **only after a save**, so the database is never
  ahead
  of the file: it always counts rows whose slide is already saved. Live per-row progress goes through
  `IJobContext.Publish` (event bus only, not persisted).
- **Images.** `ImageSourcePolicy.Classify(cell, allowLocalPaths)` decides what a cell may mean: an existing local file
  (only when the request allows local paths), an absolute `http`/`https` URL with a dotted DNS or IP host, or `Ignored`
  — free text, single-label hosts, UNC paths, `file://` and `ftp://` never reach the network. URLs go through the
  workflow's `ImageCache`; the result is cropped with `ISmartCropper`, falling back to `FallbackImagePath` (the recipe
  author's own file, exempt from the policy). A failed crop is logged and skipped, not fatal.

`ImageCache` (`Services/Jobs/ImageCache.cs`, built by `ImageCacheFactory`) is one per workflow, shared by all of its jobs, rooted
at
`{UserPath}\Cache\Workflows\{workflowId}`. Inspection (`ICloudClient.InspectAsync`) and download are on demand and
deduplicated (`Lazy<Task>` keyed by URL), both with retry/backoff from `Network.Retry`; downloads are bounded (4
parallel) and go
through `ICloudClient.DownloadToFileAsync` (`MaxDownloadBytes` cap) into `{hash}.tmp`, are **validated as a real image**
(`IImageLoader.TryGetInfo`) and only then moved to their final name. `Prefetch` warms the next 3 rows. A caller's
cancellation cancels only its own wait, never the shared work. `WorkflowController.InitializeAsync` deletes cache
folders
of workflows that are not about to be resumed.

The template presentation handle must stay open for the whole run (Syncfusion's `ISlide.Clone()` still resolves
layout/master through its source). `IJobContext` (internal, in `JobExecutor.cs`) is what a job sees of its workflow:
`IsResume`, a logger, the shared `Images` cache, `ReportAsync(JobSnapshot, durable)`, `Publish(JobSnapshot)` and
`CheckpointAsync`.

`JobPhase`: `CreatingOutput`, `Generating`, `Done` (the terminal stamp, never "run") are the live values;
`CreatingSlides` / `FillingText` / `FillingImages` are legacy members kept only so job rows written by older builds
still parse — a job resumed from one restarts at row 0 (the work is idempotent). `JobSnapshot` = `JobSpecification` +
`JobStatus` / `Phase` / `CurrentIndex` / `Timestamp` / `TotalRows` (nullable; known once the job starts, drives the UI's
determinate progress bar). `WorkflowSnapshot` = `WorkflowId` + `Status` + `Timestamp` (the engine's `TState`).

**`WorkflowObserver`** maps engine callbacks onto the workflow's own status: `OnProgress` → `Running`,
`OnPaused` → `Paused`, `OnResumed` → `Running`, `OnTerminal` → `Complete`/`Cancelled`/`Error`; each persists via
`IWorkflowsRepository.UpdateStatusAsync` then `eventBus.Publish(WorkflowSnapshot)`.

**Crash-resume**: `JobsResumeSource` loads every Pending/Running/Paused workflow row
(`IWorkflowsRepository.GetNonTerminalAsync`) and rebuilds a `LoggingWorkflowRunner` using the persisted `LogPath` (so
the
resumed run keeps appending to the same `.log`). When it runs, `JobsWorkflow` re-reads the workflow's
unfinished job rows: `Phase` + `CurrentIndex` say where each job continues; the embedded `JobSpecification` says what to
do. A workflow that was `Paused` before the crash resumes as plain `Running`.

Any exception during a job's rows propagates and fails **that job only** (→ `Error`); rows are not individually
try/caught.

## Progress, logs and persistence

**Event flow** (all in-process; there is no JSON-RPC notification layer any more):

```
JobsWorkflow ─Publish(JobSnapshot)──► IEventBus ─┐
JobExecutor ────────────ReportRow──────────────► IEventBus ─┼─► GeneratingEventBus (Desktop) ─► ProgressHub ─► ViewModels
WorkflowObserver ─Publish(WorkflowSnapshot)► IEventBus ┘
LoggingWorkflowRunner ─► ILogNotifier ─► LogNotifier (Desktop) ─────────────────────────────────► ProgressHub
```

- Contracts (`IEventBus`, `ILogNotifier`, `RowProgress`, `RowStatus`, `RowStage`, `WorkflowPhase`) live in
  `Application.Recipes/Ports/` and `Models/`; the module depends only on these interfaces. The concrete `GeneratingEventBus` /
  `LogNotifier`
  live in `Host.Desktop/Services/Progress/` and are registered both as concrete types and as the interfaces (so
  `ProgressHub`
  can subscribe to the C# events).
- `ProgressHub` (`IProgressHub`) drains every **250 ms** on the UI `DispatcherTimer`: workflows coalesce by
  `WorkflowId`, jobs by `(WorkflowId, JobId)`, rows by `(WorkflowId, JobId, RowIndex)` (last write wins); logs are
  append-only (never dropped). `WorkflowRunViewModel` keeps the workflow-level pause flag from `Workflows` snapshots and
  derives its display status from that plus its jobs.
- `RowProgress` is **never persisted** — live only.

**Logging scopes**: log lines go to one `.log` file per workflow (`WorkflowRecord.LogPath`, under `Logs/Workflows/`,
shared by all of its jobs). `LoggingWorkflowRunner` opens **one** `IFileLoggerFactory.CreateFile(...)` scope per
workflow
with ordered property names `["WorkflowId", "JobId", "RowIndex"]` and opens `WorkflowId` with
`ILogger.BeginScope(new Dictionary<string, object>{…})`;
`JobsWorkflow` scopes `JobId` per job and `JobExecutor` scopes `RowIndex` per row, all on the workflow's
logger. `FileLogFormatter` writes the
scope path into each line; `Service.ToSummaryAsync` reads it back via `ILogFileReader`/`LogFileReader` (regex parse) and
filters by scope-path prefix — logs are deliberately not cached in RAM. The logging contracts (`Application.Logging`)
have no notion of what a scope means.

**Persistence** — a **single** SQLite database `Data/Data.db` shared by every module (tables `Recipes`, `Workflows`,
`Jobs`), accessed with EF Core. Each module owns its context and its migrations: `WorkflowsDbContext` (Workflows, Jobs,
history table `__EFMigrationsHistory_Workflows`) in `Infrastructure.Workflows` and `RecipesDbContext` (Recipes,
`__EFMigrationsHistory_Recipes`) in `Infrastructure.Recipes`. `Program.Main` migrates both before the UI starts
(`DatabaseMigrator.Migrate`: WAL pragma, then `Database.Migrate()`); a `Data.db` made by the former DbUp script is
adopted by recording the initial migration as applied. Repositories take an `IDbContextFactory<TContext>` and open a
short-lived context per operation. A schema change is a **new EF migration in the module that owns the table**:
`dotnet ef migrations add <Name> --project src/Infrastructure/SlideGenerator.Infrastructure.<Module> --context <Module>DbContext --output-dir Persistence/Migrations`
(install `dotnet-ef` 11.0.x as a local/scratch tool; check that the model snapshot lands in `Persistence/Migrations`).
`tests/fixtures/legacy-schema-001.sql` is frozen history and is never edited; `DatabaseMigratorTests` compare it with
the EF schema. Stored values stay as plain text/number columns (string `Status`/`Phase`, UTC text timestamps, JSON text
columns): never switch a property to an EF value converter or a `DateTimeOffset` column without a migration of the data.

- `Workflows`: one row per workflow — `WorkflowId` (PK), the originating `Request` fields (`RecipeId`, `Name`,
  `OutputType`, `SaveFolder`, `AllowLocalPaths`), `LogPath`, `CreatedAt`, and `Status`. Written once and only `Status`
  changes afterwards, so `WorkflowsRepository` does not buffer. `RecipeId` is informational only (not used on resume).
- `Jobs`: one explicit column per `JobSpecification` field, except `UsedColumnsJson` / `TextInstructionsJson` /
  `ImageInstructionsJson` (JSON text, serialized with `JobSpecificationJson` options). `RowFilter` →
  `RowFilterType` + 4 nullable scalars. Plus `Status`, `Phase`, `CurrentIndex`, `TotalRows`, `Timestamp`. Composite PK
  `(WorkflowId, JobId)`.
- `JobsRepository` extends `BufferedRepository<TKey,TValue>`: `Enqueue` is coalesced last-write-wins (guarded by a
  lock),
  a ~1 s `PeriodicTimer` drains the dirty set and upserts one batch per tick, then raises `Flushed`; `FlushAsync`
  forces it. Flushes are serialized, and a batch whose write fails is merged back (a newer value for the same key
  wins). The upsert (one raw `INSERT … ON CONFLICT … WHERE Status NOT IN (terminal)` per row, inside one transaction,
  because EF Core has no upsert) never overwrites a row already `Complete`/`Cancelled`/`Error`, so a late buffered
  progress write
  cannot demote a finished job.
- `Service.DeleteAsync` / `DeleteAllCompletedAsync` delete from both `Jobs` and `Workflows`.

## Recipes

`SlideGenerator.Domain.Recipes`' `Recipe` is a **flat list of `Mapping`s** — no graph, `Node`, `Edge` or id lookup:

```csharp
public sealed record Recipe(IReadOnlyList<Mapping> Mappings);

public sealed record Mapping(
    IReadOnlyList<WorksheetSource> Sources,
    PresentationSource Template,                 // Presentation + Slide identifiers
    IReadOnlyList<TextInstruction> Texts,
    IReadOnlyList<ImageInstruction> Images);

public sealed record WorksheetSource(
    WorkbookIdentifier Workbook,
    WorksheetIdentifier Worksheet,
    IReadOnlySet<ColumnIdentifier>? UsedColumns = null,
    RowFilter? RowFilter = null);
```

One `Mapping` = one template slide + its instructions, fed by one or more worksheets that share them. `RowFilter` has a
small closed set of shapes (`AllRowFilter` / `IndexRangeFilter` / `PartitionBlockFilter`). `ImageInstruction` carries
target shapes, source columns, `ImageEditInstruction` (`Edit`, ordered `RoiOption`s) and an optional `FallbackImagePath`.
`RecipeRepository` stores the recipe as JSON; export/import (`RecipePackageService`, partial class split into
`.Export.cs` / `.Import.cs`) works on `*.recipe` zip packages holding `Workbooks/`, `Presentations/` and `Images/` (the
fallback images; extracted to `ImportedFolder.ImagesPath`, extension allow-list, Zip Slip guard, name collisions get a
`_1` suffix). Import only keeps a `FallbackImagePath` whose file the package actually ships — any other fallback path
is cleared, so an imported recipe can never point at an arbitrary local file. Both the import path and the
repository's read path normalize a deserialized `Recipe` with `null` collections (`Infrastructure.Recipes`' `RecipeNormalization.Normalized()`, e.g.
`recipe.json` of `"{}"`, or a crafted archive) to empty lists.

`IWorkbookService.SummarizeWorkbookAsync` / `IPresentationService.SummarizePresentationAsync` open a file read-only,
let the model describe itself (`ReadOnlyWorkbook.Summarize`, `ReadOnlyPresentation.Summarize`), and close it again; the
`WorkbookSummary` / `PresentationSummary` they return are small detached snapshots for the Desktop recipe editor (cached
by `ISummaryCache` per path and last-write time); they are unrelated to `Service.BuildJobs`. A slide's preview is not
part of its summary: `ReadOnlySlide.GetPreview()` renders it on demand into
`{UserPath}\Cache\Previews\{hash(path)}\{last-write ticks}\{slide}.png` and returns that path (`null` when the
slide cannot be rendered). Opening a presentation drops the previews of its older versions, and `Previews\` is cleared
at every start.

## Image Processing

`SlideGenerator.Infrastructure.Images` uses **NetVips** (`IImage`, implemented by `VipsImage`), loaded via
`IImageLoader.Open(path)`. The crop pipeline is fully in-memory and the result goes straight into
`Shape.SetImage(Stream)` — never to a disk file.

- `ISmartCropper.CropAsync(IImage, Size targetSize, params RoiOption[] options)` → `IImage?` — tries each `RoiOption` in
  order (`AnchorOption` via `IAnchorCropper`, `InterestOption` via `IInterestCropper`) and returns the first that
  succeeds; `null` if none do or `targetSize` is invalid.
- `IImage.ToPng(Stream)` writes the PNG into a stream; image data travels as `Stream` (`ReadOnlyShape.OpenImage()`,
  `Shape.SetImage(Stream)`). The only `byte[]` is inside `SfShape`, because Syncfusion's `IPicture.ImageData` and
  `IPictureFill.ImageBytes` accept nothing else.
- Face detection: `IFaceDetector.DetectAsync` (OpenCV YuNet; returns `DetectedFace` = `Face` + score), pooled via `YuNetPool` (generic `Pool<T>`, bounded by
  `Environment.ProcessorCount` — CPU-bound native work; unrelated to `MaxConcurrentJobs`).
- Always `using` / `await using` for `IImage`.

## Desktop host (Avalonia)

MVVM with CommunityToolkit.Mvvm (`[ObservableProperty]` / `[RelayCommand]`), Semi.Avalonia theme, Velopack updates.
Folders are created on demand when a feature is built — no empty placeholder folders.

```
SlideGenerator.Host.Desktop/        (library; the exe is src/SlideGenerator)
├── App.axaml(.cs)        — Avalonia Application; takes the DI wiring as a delegate, builds the Host/DI container, startup/shutdown
├── Bootstrap/            — Metadata, UpdateChecker (used by App startup and the About page)
├── Shell/                — MainWindow, ShellViewModel, SplashViewModel, navigation destinations
├── Features/             — About, RecipeEditor, Recipes, Runs, Settings; each has Views/ ViewModels/ (+ Models/, Services/)
├── Components/           — reusable cross-feature controls
├── Converters/           — Avalonia value converters
├── Services/             — Progress/ (GeneratingEventBus, LogNotifier, ProgressHub), Localization/ (.resx, vi),
│                           Theme/, Dialogs/, Appearance/ (AppearanceSetting + its own store, Data/Appearance.json)
├── Resources/            — Tokens / Primitives / Semantic / Controls .axaml (design system)
└── Assets/
```

Notes: UI strings go through localization (`Resources.resx` + `Resources.vi.resx`, `TrExtension`). Design tokens are
gated by `DesignSystemTests` (e.g. contrast ratios) — change tokens deliberately and keep that test green. Per-run
`RunDialogViewModel`, `RecipeEditorViewModel` and `TemplatePickerViewModel` are transient; page ViewModels are
singletons.

## Testing

### Packages (all test projects)

`Microsoft.NET.Test.Sdk`, `xunit.v3` (**not** `xunit` v2), `xunit.runner.visualstudio`,
`Microsoft.Testing.Extensions.TrxReport`, `FluentAssertions` 8.x, `NSubstitute` where mocking is needed. Match the
versions already used in the sibling test projects. `Directory.Build.props` adds `coverlet.collector` to test projects (copy an existing test project's `.csproj`).

### Conventions

- Test naming: `[Method]_[Scenario]_[ExpectedResult]` — e.g. `Pause_BlocksAtNextCheckpoint_ButNotMidStep`.
- All test classes and methods carry English XML `<summary>` documentation.
- Tests are split into `Unit/` and `Integration/` folders in the larger projects.
- **InternalsVisibleTo**: when a test needs `internal` types, add
  `<InternalsVisibleTo Include="SlideGenerator.XYZ.Tests" />`
  to the **source** project's `.csproj`.
- **NuGet transitivity pitfall**: `Directory.Build.props` sets `PrivateAssets="all"` on every `ProjectReference`, so
  NuGet
  packages from referenced projects do **not** flow into test projects. Add an explicit `PackageReference` for any
  package the test project uses directly (e.g. `Infrastructure.Persistence.Tests` references `Microsoft.Data.Sqlite` and
  EF Core itself).

### What NOT to unit test

`JobExecutor`'s per-row pipeline needs a Syncfusion license plus real `.xlsx`/`.pptx` files and real
NetVips/OpenCV work — it belongs in integration tests (`Infrastructure.Workflows.Tests/Integration`, which run the real
engine: pause,
stop, resume, concurrency cap, failure isolation, crash-resume, the DB-never-ahead-of-file invariant), and they skip
when
the license or fixtures are missing (the key is read from the `SYNCFUSION_LICENSE_KEY` environment variable at test run
time; see Build & Test Commands). The harness paces the row loop (`RecordingEventBus` sleeps 150 ms per Generating
publish) because the fixture has only 18 rows and a fast runner would otherwise finish a job before a test can pause it.
Do not
write unit stubs that bypass that behavior. Safe to unit test directly:

- `PreflightCleanup`, `JobOutput`, `ImageSourcePolicy` (against the real `LocalFileStore` and temp files), and pure
  helpers such as `BuildRowTextValues` /
  `Utilities.ReadRows`.
- `ImageCache` with fake `ICloudClient` / `IImageLoader` (dedupe, validation, size cap, cancellation, orphan cleanup).
- `BufferedRepository<TKey,TValue>` with a fake `UpsertBatchAsync`.
- `JobsRepository` / `WorkflowsRepository` row mapping/schema against a real SQLite DB.
- `Service` logic (`DeriveStatus`, `BuildJobs`, workflow-wide pause/stop/resume, `CreateAsync`) against mocked
  `IWorkflowController` / repositories, and `JobGate` (slot sharing, swap-not-resize).
- `WorkflowEngine<TKey,TState>` with a fake runner/observer (`Application.Workflows.Tests/WorkflowEngineTests.cs`):
  pause/checkpoint cooperation, stop unblocking a paused workflow, non-blocking `InitializeAsync`, terminal state
  ownership.
- Desktop ViewModels/services (`Host.Desktop.Tests`), including headless Avalonia view-construction smoke tests that
  share one
  `HeadlessTestSession.Instance` per assembly (several sessions racing on `Application.Current` fail under parallel
  xUnit).

## Development Patterns

### Folder structure — technical roles

**Domain** projects are organized by business concept (`Presentations/`, `Jobs/`, `Cropping/`). **Application** and
**Infrastructure** projects (and `Host.Desktop`'s `Services/`) are organized by technical role; inside a role folder,
split by object type only when it holds many files, and keep small folders flat. A module creates only the folders it
needs.

- Application: `Ports/` (interfaces a third party implements: `IFileStore`, `IImageLoader`, `IEventBus`),
  `Persistence/` (repository contracts), `Services/` (runnable classes: `Service`, `JobGate`, `JobsWorkflow`),
  `Logic/` (pure helpers and policies: `ImageSourcePolicy`, `TextComposer`), `Models/` (request/summary/progress data).
- Infrastructure: `Adapters/` (wrappers of a library: `Sf*`, `Vips*`, `YuNet*`), `Services/` (implementations of
  Application contracts), `Persistence/` (DbContext, repositories, `Migrations/`), `Serialization/` (JSON converters and
  repair of deserialized models).
- `Registration.cs` stays at the project root. There is no `Options/`, `Extensions/` or `Contracts/` folder; an
  extension class sits beside the type it extends.
- A file may mix an interface and its implementation (`AnchorCropper.cs`); it goes where its main role is (`Services/`).
- Folder names are plural when the singular would collide with a type inside it (CS0118). **Namespace mirrors the
  physical folder path 1:1** below the project root (e.g. `Application.Workflows/Services/JobsWorkflow.cs`
  → `SlideGenerator.Application.Workflows.Services`). Rider's *Adjust Namespaces* does the rewrite after a
  `git mv`.

### Coding style

- `record` for DTOs/value objects; `sealed class` for services; `internal` unless it needs to be public.
- File-scoped namespaces.
- `ConfigureAwait(false)` in all library/module async code (the Desktop UI layer deliberately resumes on the UI thread
  where it needs to).
- Primary constructors for services: `public sealed class Foo(IBar bar) : IFoo`.
- Extension members (C# 14) where the surrounding file already uses them (see DI Registration Methods).
- Class names: max three words.
- `#region` / `#endregion` to delimit logical sections within a file — never plain `//` comments as separators.
- All public APIs have XML documentation comments.
- New source files carry the repo's copyright header (`scripts/ApplyCopyright` applies it).

## Security Patterns (CodeQL)

CodeQL config lives at `.github/codeql/codeql-config.yml` and excludes `tests/**`.

### Path injection (`cs/path-injection`)

`Path.GetFullPath()` is CodeQL's recognized sanitizer. Apply it at every entry point that receives a user-supplied path:

```csharp
filePath = Path.GetFullPath(filePath); // method entry — breaks the taint chain
```

`NameAndPaths.UserPath` resolves to `%LOCALAPPDATA%\SlideGenerator` normally, or to `BasePath` (the executable
directory) when running portable. Both branches are wrapped in `Path.GetFullPath`, so all derived paths inherit the
sanitization. **Do not remove those wrappers.** `NameAndPaths.IsPortable` is checked at each property access (no
caching).

`NameAndPaths` lives in `SlideGenerator.Infrastructure.Storage/Services/NameAndPaths.cs`; Application code sees only
`IWorkspace` (temp root, workflow log folder). Layout under `UserPath`:

```
UserPath/
├── Instance.pid           — AppLocker
├── Logs/System/           — LogsFolder.SystemPath (system logs, one file per run)
├── Logs/Workflows/        — LogsFolder.WorkflowPath (per-workflow .log files; name predates the WorkflowCore removal)
├── Imported/Workbooks/    — ImportedFolder.WorkbooksPath
├── Imported/Presentations/— ImportedFolder.PresentationsPath
├── Imported/Images/       — ImportedFolder.ImagesPath (fallback images shipped in imported .recipe packages)
└── Data/
    ├── Data.db            — DataFolder.DataFile (shared SQLite: Recipes / Workflows / Jobs)
    └── UserSettings.*     — DataFolder.SettingsFile (user settings)

UserPath/Cache/ (TempFolder.RootPath) — per-user, so other users of the machine cannot read or plant files in it
(the shared OS temp folder is deliberately not used):
Cache/Workflows/{workflowId}/{hash(url)}   (TempFolder.WorkflowsPath = IWorkspace.TempRoot; ImageCache). Shared by
                                     the workflow's jobs, deleted when the workflow's run unwinds; orphaned folders
                                     are removed at startup (WorkflowController.InitializeAsync).
Cache/Previews/{hash(path)}/{ticks}/{n}.png (TempFolder.PreviewsPath; slide previews, see ReadOnlySlide.GetPreview).
```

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

- A workflow that faults **outside** any job (e.g. the job list fails to load) leaves its unfinished job rows
  `Pending`/`Running`; they are not marked `Error`.
- `Workflows.Status` reuses the `JobStatus` enum instead of having its own.
- A sheet name that no longer exists, or a template slide index above the slide count, is only detected when the job
  starts (`PreviewAsync`/`CreateAsync` never open the files).
- `ImageInstruction.FallbackImagePath`'s init accessor normalizes against the current directory, so exporting a recipe
  whose fallback path was already bare would embed the exporter's working directory in `recipe.json` (harmless: import
  uses only the file name).
- There is no end-to-end test of `AllowLocalPaths` with a local path inside a data cell (the fixtures have none); the
  rule is covered through `ImageSourcePolicy` unit tests.

## Invariants Checklist

- [ ] Each module has a root `Registration.cs` with its DI setup
- [ ] Dependencies point inward only (Host/exe → Infrastructure → Application → Domain);
  `SlideGenerator.Architecture.Tests` stays green
- [ ] Application code has no `File`/`Directory` call and no framework package; it uses `IFileStore`, `IWorkspace` and
  `ILogger`
- [ ] `SlideGenerator.Application.Workflows` stays domain-free — no reference to `WorkflowSnapshot` / `JobStatus` /
  Syncfusion / settings / SQLite, no knowledge of jobs, and no project references to any module other than shared
  contracts
- [ ] `JobExecutor`'s per-row loop calls `context.CheckpointAsync` + `ct.ThrowIfCancellationRequested()` before every
  row, never mid-row
- [ ] The persisted `CurrentIndex` never exceeds the number of rows saved in the `.partial` working file (persist only
  after `Save()`); a `.partial` or `.tmp` is never treated as a result, and the final output is only replaced by a
  `IFileStore.MoveFile` of a complete working file
- [ ] An image-source cell value reaches the network or the file system only through `ImageSourcePolicy.Classify`
- [ ] A buffered repository write never demotes a terminal job status, and a failed flush never loses queued writes
- [ ] A workflow's status is assigned only in `WorkflowObserver`; a job's status only in
  `JobsWorkflow`
- [ ] Async library code uses `ConfigureAwait(false)`
- [ ] `record` for data, `sealed` for logic by default
- [ ] Image handling uses `IImage` / NetVips; byte arrays only at boundaries
- [ ] All public APIs have XML documentation comments
- [ ] Serilog never writes to stdout — stderr only
- [ ] User-supplied file paths go through `Path.GetFullPath()` at method entry
- [ ] SQLite connection strings use `SqliteConnectionStringBuilder`, not string interpolation
- [ ] Schema changes are EF migrations in the module that owns the table (single shared `Data.db`) — never an ad-hoc
  `CREATE TABLE`, and `tests/fixtures/legacy-schema-001.sql` is never edited
- [ ] Deserializing external/untrusted data (recipe imports, etc.) normalizes possibly-`null` collection fields to empty
  rather than letting a `NullReferenceException` escape
