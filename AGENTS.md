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
- CI (`.github/workflows/ci.yml`) restores and builds the solution, then runs `dotnet test` **per test project**
  (`--report-trx`) on 6 OS/arch runners.
- **Syncfusion license**: only the slide previews use Syncfusion. The `GenerateLicenseKey` target in
  `SlideFiller.Infrastructure.Documents.csproj` reads `SYNCFUSION_LICENSE_KEY` from `.env` at the repository root (copy
  `.env.example`; takes precedence) or from the environment and bakes it (XOR-obfuscated) into a generated
  `SyncfusionLicense` class that `AddDocumentServices()` registers. A missing key becomes `empty`: previews then carry
  a trial watermark, and everything else, tests included, works without it.
- **GitHub Packages**: `SlideFiller.Infrastructure.Images` depends on per-platform
  `SlideGenerator.OpenCvSharp4.runtime.*`
  packages hosted at `nuget.pkg.github.com/thnhmai06`. `nuget.config` reads credentials from `%GITHUB_USERNAME%` and
  `%GITHUB_TOKEN%` — set both before restoring.

## Solution Layout

Clean Architecture in four rings; inside each ring the code is a modular monolith — **one project per layer × module**,
named `SlideFiller.{Layer}.{Module}`.

```
├── daemon/                             — the whole .NET solution; every path below is relative to it
│   ├── PROTOCOL.md                 — the wire contract, for client authors
│   ├── SlideFiller.slnx, Directory.Build.props, global.json, nuget.config, Taskfile.yml, .editorconfig, qodana.yaml
│   ├── src/
│   │   ├── SlideFiller/                — the exe (composition root): Program, Daemon, Composition, SingleInstanceLock, appsettings.json, and Server/ (named-pipe server, client sessions, Mediator host)
│   │   ├── SlideFiller.Shared/         — shared kernel: Sha256, Naming, Geometry (no business rules)
│   │   ├── SlideFiller.Protocol/       — wire contract: pipe name, MessageCatalog, ProtocolJson, JSON-RPC method names
│   │   ├── SlideFiller.Client/         — DaemonClient: connect to (or start) the daemon, send requests, receive events
│   │   ├── Domain/                     — business rules, no I/O: models with state and the pure rules derived from it (no lock, async, hook or runtime flag)
│   │   │   ├── Cloud, Documents, Images, Settings
│   │   │   ├── Generation     Recipes/ (Recipe, Mapping, Instructions, RowFilter, RecipeEntry/RecipeInput), Jobs/ (OutputPlan, GenerationPhase, SlideJobState), Rows/ (RowStatus, RowStage)
│   │   │   └── Workflows      Workflows/ (WorkflowId, WorkflowStatus, WorkflowProgress, WorkflowRecord, Workflow), Jobs/ (JobStatus, JobProgress, JobRecord, Job/Job<TState>), Control/ (ControlOutcome)
│   │   ├── Application/                — the runtime: live objects, services, ports, messages and handlers
│   │   │   ├── Cloud, Documents, Images, Logging, Storage, Settings   ports (IFileStore, IWorkspace, ISettingManager …) and their messages
│   │   │   ├── Generation     GenerationWorkflow, SlideJob, GenerationPlanner, ImageCache, IRowReporter/RowReporter, RowProgressed, recipe ports, messages/handlers
│   │   │   └── Workflows      Runtime, WorkflowRunner, live Workflow and Job/Job<TState>, LoggedJob<TState>, SubWorkflowJob, JobGate, store/codec ports, Models (JobRun, LoggedRun, WorkflowView/JobView, WorkflowContext, WorkflowFilter, WorkflowLog), messages/handlers/events
│   │   ├── Infrastructure/             — implementations of Application ports that depend on a third-party library
│   │   │   ├── Cloud, Documents (Open XML SDK + ExcelDataReader + Stubble, Syncfusion for previews), Images (NetVips + OpenCV), Settings, Logging (Serilog), Storage
│   │   │   ├── Generation     RecipesDbContext (+ migrations), repository, *.recipe packages, JSON format and converters
│   │   │   ├── Workflows      WorkflowsDbContext (+ migrations), WorkflowStore, StateCodec
│   │   │   └── Persistence    DatabaseMigrator (shared by the module contexts)
│   ├── tests/                          — one test project per source project with logic, mirroring src
│   │   ├── SlideFiller.Architecture.Tests   layer rules checked on the csproj files
│   │   ├── SlideFiller.Tests                tests of the exe project (composition, in-process daemon)
│   │   └── fixtures/                        shared data; golden/ pins the persisted JSON shapes
│   └── tools/ApplyCopyright/           — build-time tool (in the slnx, not a module)
├── .env(.example)                      — Syncfusion license and MCP key, GitHub Packages credentials (`.env` is git-ignored)
├── assets/                             — logos and other artwork shared by every client
├── clients/desktop/                    — Tauri 2 + Vite + React + TypeScript (Bun) UI; a client of the daemon, outside `daemon/`
│   └── src/                            — feature-based: `app/` (bootstrap, router), `features/<name>/` (components, store, hooks; features never import each other), `components/ui/` (shared primitives), `daemon/` (client of the daemon), `lib/` (pure helpers)
├── plans/                              — workflows-daemon.md (the design spec of the daemon rewrite); not source of truth for code
└── .github/                            — workflows (ci, codeql, qodana, sponsors), codeql config, CODEOWNERS
```

`Application.Generation` serializes nothing itself: persisted shapes go through the `IStateCodec` port (implemented in
`Infrastructure.Workflows`, which also collects every `JsonConverter` that other Infrastructure modules register in DI).
Network retry uses Polly (`ImageCache.RetryAsync`); `Image.ToPixels()` gives the cropper raw pixels without a PNG round
trip; `Architecture.Tests` enforce the module edges. No `Utilities` files: helpers are named for what they do and live
in their module (or `SlideFiller.Shared` when general).
Modules are named for what they do: `Generation` (formerly `Recipes`) owns recipes and turns them into presentations; its
`Recipe*` types, the `Recipes` table and `__EFMigrationsHistory_Recipes` keep their names.

The UI is a separate client of the daemon: `clients/desktop`, a scaffold for now. Nothing in `daemon/` may depend on it.
`daemon/PROTOCOL.md` describes the wire contract for client authors in any language; a change to a message, a field, an
error code or the pipe updates it in the same commit.

Modules removed in the past and not to be reintroduced by accident: WorkflowCore (and Elsa), `Cryptography`,
`Coordinator`, `Acquisition`, `Collector`, the Recipe `Node`/`Edge` graph model, DbUp and Dapper (EF Core replaced
them), the generic `WorkflowEngine`, the `IService` facade and `Host.Desktop`.

## Architecture: a headless daemon, Clean Architecture inside

SlideFiller automates PowerPoint generation from Excel data and templates. One process — the **daemon**
(`SlideFiller serve`, the default command of the exe) — owns the engine, the database and the Mediator. Clients (a
future UI or CLI) never call the core directly: they send Mediator requests through `DaemonClient` and receive
Mediator events, over StreamJsonRpc on a per-user named pipe. Two clients see each other's work because every event
is broadcast to every connected client.

### What each ring holds

- **Domain is the business: what exists even when the system is not running.** Models with their state and the pure
  rules derived from that state (`Workflow.Evaluate`, `CanPause`, `Outcome`). No lock, no async member, no hook, no
  runtime flag, and nothing specific to one kind of work in a generic module (no "row" in Workflows). A model a
  technology must implement declares its operations as synchronous `abstract` members (`Presentation.Save()`), with
  no body.
- **Application is the runtime: what exists only while the system runs.** Live objects that wrap a Domain model (same
  name, another namespace, exposed as `Model`) and add locks, run state and hooks; services (`Runtime`,
  `WorkflowRunner`, `JobGate`); ports; messages, handlers and views.
- **Infrastructure only implements Application ports that depend on a third-party library** (EF Core, Open XML SDK,
  NetVips, Serilog, System.Text.Json). A service that needs no such library stays in Application.

### Dependency rules (enforced by `SlideFiller.Architecture.Tests`)

- Source dependencies point inward: exe → Infrastructure → Application → Domain. Domain references only Domain and
  `SlideFiller.Shared`; Application references only Domain, Application and Shared (plus `Mediator.Abstractions`);
  Neither Application nor Infrastructure references the exe project `SlideFiller`; the code in `src/SlideFiller/Server` uses no `SlideFiller.Infrastructure` namespace (only `Composition` wires Infrastructure).
- `SlideFiller.Client` references `Protocol` and the Application message projects only. `Protocol` reaches
  `Infrastructure.Generation` only for its JSON converters (`InternalsVisibleTo`); nothing else does.
- Domain and Application carry no framework or I/O package: no Serilog, Syncfusion, Open XML SDK, ExcelDataReader, NetVips,
  OpenCV, SQLite, EF, Dapper, DbUp, Avalonia or `System.Text.Json`. File access goes through `IFileStore`; the paths of the user's folders through
  `IWorkspace`; logging through `Microsoft.Extensions.Logging` and `IFileLoggerFactory`.
- Domain knows nothing of serialization or transport (no JSON attributes, no HTTP wording): converters, discriminators
  and the repair of a deserialized model (`RecipeNormalization`, `RowFilterJsonConverter`) live in Infrastructure.
- Model conventions (set by the Domain, follow them in the other rings): a child model does not repeat its parent's
  identity (`ShapeSummary` carries no slide); members are short and do not repeat the type name (`Path`, `Name`,
  `SlideCount`, `Created`); a value derived from state is a property, not a `GetXxx()` method; a small value is a
  `readonly record struct`, and its helper types (identifier, enum, summary) live in the main type's file.
- A module's Infrastructure project implements its own Application contracts and does not reference another module's
  Infrastructure (the shared helper projects `Infrastructure.Persistence` and `Infrastructure.Storage` are the
  exception).
- Every `ProjectReference` carries `PrivateAssets="all"` (`Directory.Build.props`), so packages never flow to
  referencing projects: each project, exe and test project declares the packages it uses.
- Predictable failures are outcome enums/results (`ControlOutcome`, `StartResult`); exceptions are for abnormal
  situations.

### DI registration

A service implemented in Application is registered by that module's `Registration.cs` in Application, never by an
Infrastructure module; an Infrastructure module registers only the contracts it implements. The exe wires them in
`src/SlideFiller/Composition.cs`:

| Module                   | Extension method                                                                           |
|--------------------------|--------------------------------------------------------------------------------------------|
| Infrastructure.Logging   | `AddLoggingServices()` (needs a Transient `LoggerConfiguration`)                           |
| Infrastructure.Storage   | `AddStorageServices()` — `IFileStore` (`LocalFileStore`) and `IWorkspace` (`AppWorkspace`) |
| Infrastructure.Settings  | `AddSettingsServices()`                                                                    |
| Infrastructure.Cloud     | `AddCloudServices()`                                                                       |
| Infrastructure.Documents | `AddDocumentServices()` (also registers the Syncfusion license)                            |
| Infrastructure.Images    | `AddImageServices()`                                                                       |
| Infrastructure.Generation | `AddGenerationServices()` (also registers its `JsonConverter`s for the state codec)            |
| Infrastructure.Workflows | `AddWorkflowServices()` — `IWorkflowStore`, `IStateCodec`                                  |
| Application.Workflows    | `AddWorkflowRuntime()` — `Runtime`, `WorkflowContext`                                      |
| Application.Generation   | `AddGenerationApplication()` — planner, `GenerationWorkflowFactory`, image cache, `JobGate`, `TextComposer` |
| Application.Images       | `AddImageApplication()` — `ICropper` and its anchor cropper                                |
| Application.Cloud        | `AddCloudApplication()` — `ICloudClient`                                                   |
| SlideFiller (`Server/`)  | `AddDaemon()` — Mediator (handlers), `IEventPublisher`, `BroadcastPublisher`, `DaemonServer` |

Mediator (martinothamar, source generated) lives in the daemon assembly with singleton lifetime and resolves every
handler eagerly, so a handler whose ports are not registered breaks start-up: `SlideFiller.Tests` composes the real
container with `ValidateOnBuild` to catch this. A container built by hand (the integration `WorkflowTestHarness`, the
daemon test harness) must register every dependency a new constructor parameter needs — compile does not catch a
missing registration.

### Startup / shutdown sequence

`Program.Main` (`src/SlideFiller/Program.cs`):

1. `VelopackApp.Build().Run()` (install/update hooks, may exit the process).
2. Build bootstrap configuration (`appsettings.json`, env vars, command line). `serve` (or no command) runs the
   daemon; any other command exits with code 2.
3. Single-instance guard (`SingleInstanceLock`): one daemon **per pipe**, which is one per user by default. The lock
   is a file held open with `FileShare.None` (never deleted), at `{LocalApplicationData}/SlideFiller/{pipe name}.lock`
   (`NameAndPaths.AppLocker.LockPath`). Its scope equals the pipe's, so it does not depend on `UserPath`, the portable
   build, `SLIDEFILLER_USER_PATH` or the login session, and the operating system frees it when the process dies. The
   pipe name comes from `--pipe <name>` on the command line (no other source; default `PipeName.Current`) and may
   hold only letters, digits, `_` and `-` (anything else exits with code 2); tests use it to run a real daemon beside
   the developer's own. A second daemon on the same pipe exits quietly with code 0 and prints the PID that
   `Instance.pid` holds. Only the daemon and the UI take this lock; a CLI would take none.
4. `BootstrapSystemLogger` — Serilog numbered file sink (`NumberedFileSink`, the sink of the workflow logs) + **stderr**
   console sink, sets static `Log.Logger`. Not passed through DI. The minimum level is `Logging:System:MinimumLevel`
   (`Information` by default, for the file and the clients alike; set `Debug` in `appsettings.json` to investigate).
   Then `SystemLogs.Prune` keeps the newest 20 files of `Logs/System`, the one of this run among them; a file that
   cannot be deleted is left. The sink's callback is `DaemonLog.Write`, which does nothing until `Daemon.RunAsync`
   attaches the event publisher: lines written before that are only available through `daemon.getLogs`.
5. Migrate the shared `Data.db`: `Registration.MigrateDatabase` of `Infrastructure.Generation` **then**
   `Infrastructure.Workflows` (EF Core migrations, one history table per module; creates `Data/` first).
6. `Daemon.RunAsync`: compose the container → attach `DaemonLog` to the event publisher → load settings →
   `Runtime.RecoverAsync()` (logs `Recovered N workflows`) → listen on the pipe (logs `Ready on pipe X`).

The daemon stops on SIGINT/SIGTERM, on a `ShutdownDaemon` request from a client, or after 5 minutes with no connected client and no running workflow.
The reason is logged as `Stopping: ...`, told apart by what fired: a stop signal, a client request (`ShutdownSignal.Token`) or the idle time.
Stopping calls `Runtime.ShutdownAsync()`, which **pauses** every running workflow (no work is discarded) and flushes the
store, then exits 0. A normal stop therefore behaves like a crash: the next start recovers those workflows as
`Paused`, and nothing resumes by itself. `ShutdownDaemon` (in `SlideFiller.Protocol`, since no Application module owns
it; handled in `src/SlideFiller/Server`) only cancels the `ShutdownSignal` singleton that `Daemon.RunAsync` links with its
`stop` token, so it takes this same path and the handler never waits for it. The pipe may close before the reply
arrives, so a client treats a closed pipe as success (`DaemonClient.ShutdownAsync` does); asking twice is harmless.

`DaemonClient.ConnectOrStartAsync` connects to the pipe and, if nothing listens, calls a caller-supplied action that
starts the daemon, then retries for up to 10 seconds.

After a shutdown request the old process may still hold the lock while it flushes, and a daemon started meanwhile exits 0.
A client that restarts the daemon waits for the old process to exit, or starts it again while it retries.

## Releases

Nothing is released yet. Every release will be published through GitHub Releases from CI, and Velopack will package the
Tauri client together with the daemon (that is why `VelopackApp` stays in `Program.Main`). No release workflow exists yet.
Before merging into `main`, rewrite README and CONTRIBUTING: they still describe the old application.

## Workflows: objects, not state records

The business model lives in `SlideFiller.Domain.Workflows`; the live objects and the executor live in
`SlideFiller.Application.Workflows`. Domain is what exists even when the system is not running: models with state
and pure rules derived from it, with no lock, async, hook, observer or runtime flag. Application is what exists only
while the system runs. Following the osuBasil `Room` pattern, the Application `Workflow` and `Job`/`Job<TState>` have
the **same names** as their Domain models (another namespace) and wrap them as `Model`. Domain has no package, so it
knows no logger, store, gate, event or Mediator. A job's `Status` and a job's `State` are `internal` to Domain
(`InternalsVisibleTo` Application.Workflows): only the workflow writes the status, only the job writes its state.

- **Domain `Job` / `Job<TState>`** (`Jobs/`) — `Index`, `Kind`, `Status`, `Dependencies`, `Condition`, `IsOrphan` (a
  job that can never start because a dependency was `Cancelled` or `Skipped`), the `Workflow` back-reference, and for
  `Job<TState>` the `State` (a `record struct`) and `Describe(state)` → `JobProgress`.
- **Domain `Workflow`** (`Workflows/`) — `Id`, `Name`, `Kind`, `Input`, `Status`, `Created`, `Finished`, `Jobs`,
  `Add(job, after, when)` (the dependency graph), `Evaluate(job)` = wait/skip/ready, `Outcome`, `IsFinished` (`Complete`
  or `Cancelled`; a `Failed` workflow can be resumed) and `Progress` (`WorkflowProgress`: completed/total jobs).
  `Outcome` is the status a workflow has when none of its jobs is at work, derived from the jobs: `Failed` if any job
  failed, else `Paused` while any is `Pending`/`Running`/`Paused`, else `Cancelled` if some job was cancelled and none
  completed, else `Complete`. There are no `CanPause`/`CanResume`/`CanStop` rules: the runner decides what a control
  request can do. `ControlOutcome` (`Done`, `NotAllowed`, `NotFound`) is in `Control/`.
- **Application `Job` / `Job<TState>`** — the live job: `RunAsync(JobRun, ct)` must continue from `State`; `JobRun`
  carries only `IsRecovery`. `DiscardAsync(JobRun)` drops partial work when the workflow is stopped. `SaveAsync(state,
  durable)` sets the state and has the workflow's runner write the store and publish `JobProgressed`; `Show(state)` is
  live only. It also owns `UsesGate`, the state lock, the state restore used by recovery and `Error`, why it
  failed while it is `Failed` (live only, never stored: after a daemon restart the reason is only in the log). A job
  gets its kind and its `describe` function in the constructor (`base("generation.slides", state => ...)`).
- **`LoggedJob<TState>`** (Application) — base of jobs that log (`SlideJob`): the runner always passes a `LoggedRun`
  (`JobRun` + the workflow's scoped `ILogger`; the `.log` is opened once, by the runner), and the job overrides
  `RunAsync(LoggedRun, ct)` / `DiscardAsync(LoggedRun)`.
- **Application `Workflow`** — a concrete workflow declares its jobs in its constructor from a persisted input, so
  the same input always gives the same jobs and `Index` is stable: `Add(job, after: [...], when: ...)`;
  `Add(new SubWorkflowJob(child), …)` adds a sub-workflow as one job. It owns the lock and the transitions
  (`SetStatus`, `SetJobStatus`, `Restore`, `Evaluate`), `ToView()` and the hooks `OnRunStartingAsync`,
  `OnRunEndedAsync`, `OnFinishedAsync`. A run is one pass of the runner's loop: the hooks bracket it, so a workflow
  whose jobs are paused one by one and resumed later runs them again.
- **`WorkflowRunner`** (Application, one per live workflow, created by `Runtime`) — the run loop, `JobGate`
  acquisition, store writes, events and logging. Each running job has its own `Execution` with its own cancellation
  token, so it can be paused or stopped alone. It exposes `PauseAsync`, `ResumeAsync`, `StopAsync` for the workflow and
  `PauseJobAsync`, `ResumeJobAsync`, `StopJobAsync` for one job by index (each returns a `ControlOutcome`;
  the tests reach them through `WorkflowControl`, an extension in `Application.Workflows.Tests` linked into the other test
  projects) and runs a `SubWorkflowJob`'s child itself.
- **Run rules.** A job starts when it was asked to run (workflow start or resume, `ResumeJob`) and its dependencies
  are `Complete`; a dependency that is not `Complete` makes it wait, including a `Failed` one. It is `Skipped` when
  its `when` is false or a dependency was `Cancelled` or `Skipped` (this applies to any `Pending`, `Paused` or `Failed`
  job, asked or not).
  Each job takes a `JobGate` slot first. An exception fails only that job, and it fails with `Failed` plus the message
  in `Error`; its dependents stay `Pending`, and the workflow settles as `Failed` (`Outcome`) once nothing else runs.
  **Pause = cancel the job's token**: the job stops, becomes `Paused`, and its run unwinds (gate slots released, files
  closed); `PauseWorkflow` does this to every running job and drops the queued ones. **Resume** asks the unfinished
  jobs (`Pending`, `Paused`, `Failed`) to run again from their `State` with `IsRecovery = true` (a `Pending` job starts
  fresh); a failed job is retried this way. **Stop** cancels, discards partial work and ends `Cancelled`: every job not
  yet finished (`Pending`, `Running`, `Paused`, `Failed`) becomes `Cancelled`; only jobs that had started are
  discarded, and finished jobs (`Complete`, `Cancelled`, `Skipped`) keep their status. `StopJob` cancels one job the
  same way; its dependents become `Skipped` and the workflow goes on with the other jobs.
- **Job control.** `PauseJob`, `ResumeJob` and `StopJob` take the workflow id and the job index and answer
  `NotFound` for an unknown index. `PauseJob` is `NotAllowed` for a job that is neither running nor queued.
  `ResumeJob` on a job whose dependency is not `Complete` returns `Done` but starts nothing: the job waits, and the
  request is dropped once no job is running (generation jobs have no dependencies, so this does not arise there).
- **Crash = pause.** A job's last persisted `State` is its restart point after a crash exactly as after a pause.
- **`Runtime`** (singleton) is the only registry of live workflows: `Find`, `All`, `StartAsync`, `DeleteAsync`
  (stops, waits for the run to unwind, deletes rows and log), `RecoverAsync`, `ShutdownAsync`. `StartAsync` drops the
  workflow from the registry and rethrows when the store rejects it. Recovery loads every stored workflow through the
  `IWorkflowFactory` registered for its `Kind`, restores each job's state with `IStateCodec`, rewrites `Running` jobs
  to `Paused` and sets the workflow status to its `Outcome`, so a workflow with a failed job comes back `Failed`, not
  `Paused`. A `Pending` job stays `Pending`.
- **`JobGate`** caps **jobs across all workflows** with `MaxConcurrentJobs` (default 5, `Setting.PerformanceSetting`).
  On every `AcquireAsync` it re-reads the limit (values below 1 count as 1) and swaps in a **new** semaphore only when
  the value changed; each lease releases the exact instance it acquired from, so a swap mid-job cannot cause
  `SemaphoreFullException`. A paused workflow holds no slot. Sub-workflows take none (a limit of 1 would deadlock).
- **Persistence ports**: `IWorkflowStore` (`AddAsync` flushed, `Save` buffered, `SaveNowAsync`, `SetStatusAsync`,
  `LoadAllAsync`, `DeleteAsync`, `FlushAsync`) and `IStateCodec`. A `SaveAsync` write that throws inside a job is logged
  and fails that job without hanging the workflow; a failed status write is logged and the in-memory status stays
  authoritative.
- A sub-workflow's own jobs are not persisted: a child that did not complete restarts from its first job after a
  restart.

## Messages and events (Mediator)

Everything a client does or sees is a message. Requests are records implementing `IRequest<T>`, events derive from
`Event : INotification` (it carries `Timestamp`). Messages live in `Messages/` of the owning Application module,
handlers in `Handlers/` beside them; each handler makes one call into an object or port and takes only identifiers and
values (the handler looks the live object up itself). Objects publish events through `IEventPublisher`
(`EventPublisher(Lazy<IPublisher>, TimeProvider)`), never through `IPublisher` directly.

| Module    | Requests                                                                                                                                                                                                                                                                                                                                                                 |
|-----------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Workflows | `PauseWorkflow`, `ResumeWorkflow`, `StopWorkflow`, and `PauseJob`, `ResumeJob`, `StopJob` (workflow id + job index) → `ControlOutcome` (`Done`, `NotAllowed`, `NotFound`); `PauseAll`, `StopAll` → `int`; `DeleteWorkflow` → `bool`; `DeleteFinished` → `int`; `ListWorkflows(WorkflowFilter)` → `WorkflowView` list; `GetWorkflow(id)` → `WorkflowView?`; `GetWorkflowLogs(id, after)` → `LogEntry` list (`null` for an unknown id, empty when nothing is newer) |
| Generation | `PreviewGeneration(Request)` → `PlannedJob` list; `StartGeneration(Request)` → `StartResult` (`Started(WorkflowId)` or `Blocked(PlannedJob list)`); `ListRecipes`, `GetRecipe`, `AddRecipe`, `UpdateRecipe`, `DeleteRecipe`, `ExportRecipe`, `ImportRecipe`                                                                                                              |
| Settings  | `GetSettings`, `UpdateSettings`, `ResetSettings`                                                                                                                                                                                                                                                                                                                         |
| Daemon (`Protocol`) | `ShutdownDaemon` → `Unit` (the daemon pauses its workflows, flushes and exits 0); `GetDaemonLogs(after)` → `LogEntry` list of the daemon's own log of this run (`job` and `row` always `null`; handler in `src/SlideFiller/Server`) |
| Documents | `SummarizeWorkbook`, `SummarizePresentation`, `RenderSlidePreviews(Presentation, Slides)` → `SlidePreview` list (PNG path or error per slide)                                                                                                                                                                                                                                                                                            |

Events: `WorkflowAdded`, `WorkflowStatusChanged`, `WorkflowDeleted`, `JobStatusChanged`, `JobProgressed`,
`WorkflowLogWritten(id, entry)`, `DaemonLogWritten(entry)` (in `Protocol`), `RowProgressed`, `RecipeChanged`, `RecipeDeleted`, `SettingsChanged`.

On the wire each message has an explicit name, `module.action` in camelCase, written in `MessageCatalog`; the C# record
names do not change and no name is derived from a type name. Requests: `workflow.{list,get,getLogs,pause,resume,stop,delete,
pauseAll,stopAll,deleteFinished}`, `job.{pause,resume,stop}`, `generation.{preview,start}`,
`recipe.{list,get,add,update,delete,export,import}`, `document.{summarizeWorkbook,summarizePresentation,getPreviews}`
(`getPreviews` is `RenderSlidePreviews`), `settings.{get,update,reset}`, `daemon.{shutdown,getLogs}`. Events: `daemon.logWritten`, `workflow.{added,statusChanged,logWritten,
deleted}`, `job.{statusChanged,progressed}`, `generation.rowProgressed`, `recipe.{changed,deleted}`,
`settings.changed`. A failed job carries its reason in
`JobStatusChanged.Error` and in `JobView.Error` (inside `WorkflowView`); both are live only, so after a daemon restart
the reason is only in the workflow's `.log`. Messages carry values and references (ids, paths)
only — never image bytes. Paths from outside go through `Path.GetFullPath` at handler entry.

**Transport.** `SlideFiller.Protocol` defines the pipe name `SlideFiller-{hash}` (the first 16 hex characters of the SHA-256 of the user name), opened with
`PipeOptions.CurrentUserOnly | Asynchronous`, the JSON-RPC method `send(message, body)` and the server notification
`event(type, body)` (StreamJsonRpc, `SystemTextJsonFormatter`). **`MessageCatalog` is an explicit allow-list** of every
request and event name, each given by hand (`.Request<PauseJob, ControlOutcome>("job.pause")`); wire input is never
resolved with `Type.GetType`. A catalog test fails when a message type is missing, and another pins the full list of
names. Message bodies use camelCase property names (`ProtocolJson`: `PropertyNamingPolicy = CamelCase`); enum values
stay PascalCase strings (`"Paused"`), and the case of a `StartResult` is the `"type"` property (`Started` or
`Blocked`). The persisted formats (state codec, recipe packages) have their own options and are not affected. Unknown names and invalid bodies become JSON-RPC errors; a handler failure returns only a truncated message.
Each client session has a bounded queue (10 000 events); a client that falls behind is disconnected and re-queries.
A broken frame or a connection dropped mid-message ends that session and is logged at Warning (`ClientSession` observes `JsonRpc.Completion`); a normal disconnect logs nothing.
A client disconnecting never affects running workflows. Adding a message means: the record, its handler, one catalog
line with its wire name.

## Slide generation (`Application.Generation`)

`GenerationPlanner` turns a `Request` into a plan. `PreviewGeneration` computes the job list and, per job, a
`ConflictKind` (`ConflictsWithActiveRequest`, or the non-blocking `OverwritesExistingFile`) and a `JobProblem`
(`WorkbookNotFound`, `TemplateNotFound`, `OverwritesInput`, `InvalidTemplateSlide`, `InvalidRowFilter`,
`UnsupportedOutputType` for a macro-enabled output; `PlannedJob.IsBlocked`). Cheap
checks only — it never opens a workbook/presentation and never throws on conflicts. `StartGeneration` flattens the
recipe (one `OutputPlan` per mapping × worksheet source, output path
`{SaveFolder}/{workbook name}/{sanitized sheet name}{ext}`), rejects any problem or conflict with
`Blocked`, and otherwise starts one `GenerationWorkflow`. Preview and start build the same paths. When several outputs
of one request get the same path, the first keeps it and the later ones get ` (1)`, ` (2)` before the extension, in
recipe order; a suffix never takes another output's natural name nor that of a file already on disk (so a rerun writes
new numbered files, while the first output replaces its own), and paths are compared ignoring case
(`WithUniquePaths`). `JobProblem.OverwritesInput` blocks a request in which an output path is also the workbook,
template or fallback image of any job in it. Calls are serialized by a `SemaphoreSlim`; conflicts with other
workflows are found by reading the `SlideJob`s that are `Pending`, `Running`, `Paused` or `Failed` (a failed job can be
resumed, so it keeps its path) from `Runtime.All`. A `GenerationInput`
(`Request` + `OutputPlan`s) is persisted as the workflow's input, so editing or deleting a recipe never affects
existing workflows. Sheet existence and slide-index bounds are only checked when a job starts.

`GenerationWorkflow` (`Kind` `"generation"`) holds one `SlideJob` per output, all independent. `OnRunStartingAsync`
opens the shared `ImageCache`, `OnRunEndedAsync` disposes it (a pause keeps the downloads on disk), and
`OnFinishedAsync` deletes the cache folder `Cache/Workflows/{id}`.

`SlideJob` (`Kind` `"generation.slides"`, state `SlideJobState(Phase, CurrentRow, TotalRows)`) runs:

```
CreatingOutput → Generating → Committing (→ Done)
```

- **Rows are read once.** The source workbook is opened, the used columns of the header map (`UsedColumns`, `null` =
  all)
  and the selected rows are read into memory, and the workbook is disposed before any slide work. When no row is
  selected the job logs a warning, ends `Complete` with no file written and leaves any existing output alone.
- **Working file.** The job never writes to its final output path directly. It writes `{name}.partial.pptx` next to it
  (`JobOutput.GetPartialPath`) and, once every row succeeded, saves, disposes and moves it onto the final path
  (`IFileStore.MoveFile`, overwrite). An existing result therefore survives a failed/cancelled run, and a `.partial` is
  never mistaken for a result. A paused or crashed job keeps the `.partial` so it resumes from it. Each save goes
  through `{name}.partial.saving.pptx` (`JobOutput.SavePartial`) and is moved over the `.partial`, so a crash
  mid-save leaves the last good `.partial`. `PreflightCleanup` runs only when `!run.IsRecovery`; `DiscardAsync`
  removes the `.partial` and the `.saving` file on stop. A job that stopped in `Committing` resumes by finishing the
  move, never by adopting an old output.
- **Old output lock.** While the job runs it holds `IFileStore.LockFile` on an existing output file, so a program that
  has it open is noticed before any work (the job fails with an `IOException`) and none can open it meanwhile. The
  lock is released only for the final move, because Windows does not replace an open file; if another program gets in
  between, the move fails and resuming the job redoes only the move. No code waits for a locked file
  (`FileAccessHelper` was removed).
- **Generating** — one pipeline **per row**, in order: append the row's cloned template slide (reused if a resume finds
  it already saved), fill its text (`TextComposer`, on the shapes and on the speaker notes; for each
  `TextInstruction` the first non-empty cell across its columns wins), then its images. Before each row `ct.ThrowIfCancellationRequested()` — a pause is cancellation, so
  there is no checkpoint call. On a pause (or stop) the job first drops the slide of the interrupted row, saves the
  finished rows and calls `SaveAsync`, so a resume continues where the pause hit. Only after a crash, or when that save
  fails (logged as a warning), are the rows since the last save (up to 10) redone.
- **Save cadence.** The working file is saved every 10 rows or 5 s, and after the last row. `SaveAsync(state)` runs
  **only after a save**, so the database is never ahead of the file: `CurrentRow` counts rows whose slide is saved.
  Live per-row progress goes out through the job's own `IRowReporter` (`RowReporter`, built from `IEventPublisher`;
  Generation module) as `RowProgressed` (never persisted).
- **Images.** `ImageSourcePolicy.Classify(cell, allowLocalPaths)` decides what a cell may mean: an existing local file
  (only when the request allows local paths), an `http`/`https` URL with a dotted DNS or IP host (a value without `://`
  gets `https://` first), or `Ignored`. URLs go through the workflow's `ImageCache`; the result is cropped with
  `ICropper`. `FallbackImagePath` (the recipe author's own file, exempt from the policy) is used whenever the cell gives
  no image: it is `Ignored` or blank, the URL's image cannot be fetched, or the image of the URL or of the local file
  cannot be opened or cropped. When no image results, the shape keeps the template's picture. An image that cannot be
  opened or cropped never fails the job: `EditImageAsync` turns any exception (opening included) into a problem. A
  missing or unusable fallback file is a problem too. Each problem is logged as a warning and joined as
  `source: reason` into the `Note` of the row's final `RowProgressed` (`Done`).

`ImageCache` is one per workflow, shared by its jobs, rooted at `{UserPath}/Cache/Workflows/{workflowId}`. Inspection
and download are on demand and deduplicated (`Lazy<Task>` keyed by URL), with retry/backoff from `Network.Retry` (not
for a link that answers HTTP 300–499 other than 408 and 429: it is dead or redirecting, and the reason goes to the
row's note); downloads are bounded (4 parallel), capped by `MaxDownloadBytes`, written to `{hash}.tmp`, **validated as a real image**
and only then moved to their final name. `Prefetch` warms the next 3 rows. `Dispose` does not delete the folder.

Downloads share one speed limit, `Network.MaxBytesPerSecond` (0 = unlimited). `ImageCache` passes the setting to
`ICloudClient.DownloadToFileAsync` as a delegate, and `CloudClient` asks it for every part of the body, so a change
applies at once, also to downloads already running. The singleton `BandwidthLimiter` (`TimeProvider`, no lock held while
waiting) reserves the time each part takes, so all workflows together stay under the limit. A part is never larger than
the limit, so a small limit still moves. The wait is outside the per-read timeout, so pacing is never taken for a
silent server.

### Files

A presentation (`OpenXmlPresentationService`) is read whole into memory and its file closed. The template stays open for
the whole run, because every row copies the slide out of it. `SlideCopier` does the copy, and it relies on the output
having started as a copy of the template:

- Relationship ids are kept, so the XML of the slide is copied as it is.
- The copy uses the output's own layout and notes master, found by URI.
- Template pictures and media are stored once and shared by all copies. `Shape.SetImage` therefore adds a new part and
  never writes into the shared one.
- Charts, diagrams, embedded objects and notes are copied for each slide.
- Comments and links to other slides are left out. `ReadOnlySlide.Uncopyable` names them, and the job logs one warning
  when it creates the output.

`ShapeFrame` computes `Bounds`, which decides how an image is cropped. It applies the transform of every parent group
and takes a missing frame from the layout, then the master. `tests/fixtures/golden/*-shapes.json` pins the result.

Presentations are read from `.pptx`, `.pptm`, `.potx` and `.potm`. Output is `.pptx` or `.potx`: `Save(path)` sets the
document type from the extension and removes the macros. A presentation protected with a password is refused with an
error that says so.

Workbooks are read-only (`ExcelWorkbookService`, ExcelDataReader): `.xls`, `.xlsx`, `.xlsm`, `.xltx`, `.xltm`, `.xlsb`,
`.csv` and `.tsv`. The sheets are read into memory on open and the file is closed. `CellText` gives a cell the text Excel
shows by applying the number format stored in the cell, in the culture of the machine; add no formatting of our own.
CSV and TSV values are taken as written.

## Logs and persistence

Log lines go to one `.log` file per workflow (`{WorkflowLogFolder}/{id}.log`, under `Logs/Workflows/`), opened through
`IFileLoggerFactory` with scope names `WorkflowId → JobIndex → RowIndex`. Every entry is a `LogEntry`
(`number, timestamp, level, job, row, message, error`, the one record of the file, the request and the event):
`job` and `row` are the second and third scope levels as numbers (`null` above them; `Application.Logging` only hands
the levels on and does not know what they mean), `level` is a `LogLevel` name, and `error` is the exception detail
written under the entry. One sink, `NumberedFileSink`, takes one lock, numbers the entry, writes it, flushes it and
only then calls the `onLogEvent` callback, so the events follow the file and an entry that an event announced can
already be read. `number` is the 1-based position of the *entry* in the file (the `  ! ...` detail lines belong to the
entry above); it is not printed, `LogEntryParser` derives it, and the sink and `ILogFileReader` both use that parser, so
they always agree. A file opened again counts the entries it holds; a last line left without its line break by a crash
is ended first; line breaks in a message are replaced by a space, so no message can forge an entry. The callback
publishes `WorkflowLogWritten` through `IEventPublisher` (queue only, it never blocks the job) and a callback that
throws loses nothing: the line is already in the file, followed by a file-only note. A client listens to `workflow.logWritten`, calls
`workflow.getLogs {id, after}` and drops the entries whose `number` it has. Logs are deliberately not cached in RAM.

The workflow log has the minimum level `Information` and says: the workflow started, paused, resumed, stopped or ended
with its status; per job, the working file, the template slide, `Read N rows`, `Job complete` with the path and why a
job failed (inside that job's scope, so the entry carries its `job`); per row `Row N done` (the worksheet row, as in
`RowProgressed`) and the images that could not be had. No data cell value is logged. `WorkflowRunner` keeps the log open
for the whole run and closes it at the end, after the last line, so a pause or a stop is told before the file is released
and a deleted workflow's file is not created again. `ImageCache` writes through the workflow's logger (`Workflow.Log`),
outside any job or row scope, because its work is shared.

The daemon's own log (`Logs/System/{start time}.log`, one file per run, the newest 20 kept) is written by the same sink
and format, so `ILogFileReader` and `LogEntry` serve it too (`job` and `row` `null`): `daemon.logWritten` announces each
entry once the daemon is running and `daemon.getLogs {after}` reads the file of the run (`GetDaemonLogsHandler`, through
`DaemonLog.Path`; `Server/` reaches the file only through the Application port). Sending a log can itself log, so three
rules stop a loop: the sink writes a line a callback produces at once but announces it only after the callback in
progress returns (the announcements keep the file order and never nest); `ClientSession.Enqueue` cancels the session
**before** it logs that the client fell behind, so the event about it finds that session gone; and an event that cannot
be published for a log line is not logged as an event: `BroadcastPublisher` lets the exception go to the sink, which
writes a line `Could not announce entry N` to the file only (never announced). A daemon-level warning produced by one
full session therefore reaches the healthy sessions once and the full one not at all.

A **single** SQLite database `Data/Data.db` is shared by every module (tables `Recipes`, `Workflows`, `Jobs`), accessed
with EF Core. Each module owns its context and migrations: `RecipesDbContext` (`__EFMigrationsHistory_Recipes`) in
`Infrastructure.Generation` and `WorkflowsDbContext` (`__EFMigrationsHistory_Workflows`) in `Infrastructure.Workflows`.
`Program.Main` migrates both before the daemon listens (`DatabaseMigrator.Migrate`: WAL pragma, then
`Database.Migrate()`). **No SQL in code**: every query, update and delete goes through EF Core (LINQ,
`ExecuteUpdateAsync`, `ExecuteDeleteAsync`); the one exception is `DatabaseMigrator`'s `PRAGMA journal_mode=WAL`,
which has no EF Core API. Databases of the unreleased DbUp builds are not migrated (delete them). A schema change is
a **new EF migration in the module that owns the table**:
`dotnet ef migrations add <Name> --project src/Infrastructure/SlideFiller.Infrastructure.<Module> --context <Module>DbContext --output-dir Persistence/Migrations`
(install `dotnet-ef` 11.0.x as a local/scratch tool). Stored values stay as plain text/number columns (string `Status`,
UTC text timestamps, JSON text
columns): never switch a property to an EF value converter or a `DateTimeOffset` column without a migration of the data.

- `Workflows`: `Id` (PK), `Kind`, `Name`, `Input` (JSON of the workflow's input record), `Status`, `Created`,
  `Finished`.
- `Jobs`: `WorkflowId`, `Index` (PK together), `Kind`, `Status`, `State` (JSON of the job's `record struct`), `Updated`.
- `WorkflowStore` extends `BufferedRepository<TKey,TValue>`: `Save` is coalesced last-write-wins, a ~1 s timer drains
  the
  dirty set in one batch, `FlushAsync` forces it. Flushes are serialized, and a batch whose write fails is merged back
  (a newer value for the same key wins). The upsert (an `ExecuteUpdateAsync` whose `WHERE` excludes the
  terminal statuses, then an insert when the row does not exist; one transaction per batch) never overwrites a row
  already `Complete`/`Cancelled`/`Skipped`, so a late buffered write cannot demote a finished job. `Failed` is not
  terminal: a failed job can be retried, so its row can still change. `AddAsync` is flushed before it returns, so
  conflict checks see new workflows at once.
- `StateCodec` (System.Text.Json, enums as strings, plus every DI-registered `JsonConverter`) is the only
  serializer of workflow input and job state.

## Recipes

`SlideFiller.Domain.Generation.Recipes`' `Recipe` is a **flat list of `Mapping`s** — no graph, `Node`, `Edge` or id lookup:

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
target shapes, source columns, `ImageEditInstruction` (`Edit`, ordered `RoiOption`s) and an optional
`FallbackImagePath`.
`SqliteRecipeRepository` stores the recipe as JSON; export/import (`RecipePackageService`, partial class split into
`.Export.cs` / `.Import.cs`) works on `*.recipe` zip packages holding `Workbooks/`, `Presentations/` and `Images/` (the
fallback images; extracted to `ImportedFolder.ImagesPath`, extension allow-list, Zip Slip guard, name collisions get a
`_1` suffix). Import only keeps a `FallbackImagePath` whose file the package actually ships — any other fallback path
is cleared, so an imported recipe can never point at an arbitrary local file. Both the import path and the
repository's read path normalize a deserialized `Recipe` with `null` collections (`Infrastructure.Generation`'
`RecipeNormalization.Normalized()`, e.g.
`recipe.json` of `"{}"`, or a crafted archive) to empty lists, and drop `null` list elements.

Export writes the archive to `<path>.tmp` and moves it over the target at the end, so a failed or cancelled export never
truncates an earlier good package (the `.tmp` is deleted). Import is atomic: files are extracted with `CreateNew`, and
when a later entry, a cancellation or the repository fails, only the files this import created are removed. A malformed
package ends as `InvalidDataException`: invalid JSON or a bad ROI enum or number, a source or template with no path, an
invalid fallback path, an entry that escapes the target folder, or an entry that appears twice (names such as
`..backup.xlsx` are not mistaken for an escape). The repository never reads a corrupt stored recipe as an empty one:
`GetAsync` throws `InvalidDataException` naming the recipe id, while `ListAsync` (it does not read the JSON column),
`UpdateAsync` and `DeleteAsync` still work on that row.

`IWorkbookService.SummarizeWorkbookAsync` / `IPresentationService.SummarizePresentationAsync` open a file read-only,
let the model describe itself (`ReadOnlyWorkbook.Summarize`, `ReadOnlyPresentation.Summarize`), and close it again; the
`WorkbookSummary` / `PresentationSummary` they return are small detached snapshots for a client's recipe editor; they
are unrelated
to `GenerationPlanner`. A slide's preview is not
part of its summary: `ISlideRenderer` (`SfSlideRenderer`, the only code that uses Syncfusion) renders the requested
slides into `Cache/Previews`, opening the file once and only when a PNG is missing. Each slide gets its own result, a
path or the reason it failed. `Setting.Preview.FallbackFont` (default Arial) replaces fonts the machine lacks; it is part
of the cache key and never changes the presentation. `Previews` is cleared at every start.

## Image Processing

`SlideFiller.Infrastructure.Images` uses **NetVips** (the Domain's abstract `Image`, implemented by `VipsImage`), loaded via
`IImageLoader.Open(path)`. The crop pipeline is fully in-memory and the result goes straight into
`Shape.SetImage(Stream)` — never to a disk file.

- `ICropper.CropAsync(Image, Size targetSize, params RoiOption[] options)` → `Image?` — tries each `RoiOption` in
  order (`AnchorOption` via `IAnchorCropper`, `InterestOption` via `IInterestCropper`) and returns the first that
  succeeds; `null` if none do or `targetSize` is invalid.
- `Image.ToPng(Stream)` writes the PNG into a stream; image data travels as `Stream` (`ReadOnlyShape.OpenImage()`,
  `Shape.SetImage(Stream)`). 
- Face detection: `IFaceDetector.DetectAsync` (OpenCV YuNet; returns `DetectedFace` = `Face` + score), pooled via
  `YuNetPool` (generic `Pool<T>`, bounded by
  `Environment.ProcessorCount` — CPU-bound native work; unrelated to `MaxConcurrentJobs`).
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

`SlideJob`'s per-row pipeline needs real `.xlsx`/`.pptx` files and real NetVips/OpenCV work, so it belongs in integration tests (`Infrastructure.Workflows.Tests/Integration`, which run the real `Runtime` and
`GenerationWorkflow`: pause, stop, resume, concurrency cap, failure isolation, crash-recovery, the
DB-never-ahead-of-file invariant). The image tests skip when the faces fixtures are not downloaded. The harness paces the row
loop (the row reporter sleeps 150 ms per Generating publish) because the fixture has only 18 rows and a fast runner
would otherwise finish a job before a test can pause it. Do not write unit stubs that bypass that behavior. Safe to
unit test directly:

- `PreflightCleanup`, `JobOutput`, `ImageSourcePolicy` (against the real `LocalFileStore` and temp files), and pure
  helpers such as `BuildRowTextValues` / `WorksheetRows`.
- `ImageCache` with fake `ICloudClient` / `IImageLoader` (dedupe, validation, size cap, cancellation, orphan cleanup).
- `BufferedRepository<TKey,TValue>` with a fake `UpsertBatchAsync`, and `WorkflowStore` / `StateCodec` against a real
  SQLite DB.
- `Workflow`, `Job<TState>`, `WorkflowRunner` and `Runtime` with fake jobs and an in-memory `IWorkflowStore`
  (`Application.Workflows.Tests`): graph ordering, skip on a false condition or a cancelled dependency, a failed job
  keeps its dependents waiting and is retried on resume, pause, resume and stop of one job, pause and restart from
  state, stop and discard, recovery to `Paused` (or `Failed`), shutdown pauses; and `JobGate` (slot sharing, swap-not-resize).
- `GenerationPlanner` and the message handlers against mocked ports.
- The daemon: `SlideFiller.Tests/Server` runs an in-process daemon on a unique pipe with a test workflow and two clients;
  `SlideFiller.Tests` also composes the real container and checks that every handler resolves.

## Development Patterns

### Folder structure — technical roles

**Domain** projects are organized by business concept (`Presentations/`, `Jobs/`, `Cropping/`). **Application** and
**Infrastructure** projects are organized by technical role; inside a role folder,
split by object type only when it holds many files, and keep small folders flat. A module creates only the folders it
needs.

- Application: `Ports/` (interfaces a third party implements: `IFileStore`, `IImageLoader`, `IWorkflowStore`),
  `Persistence/` (repository contracts), `Services/` (runnable classes: `Runtime`, `JobGate`, `GenerationPlanner`),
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

CodeQL config lives at `.github/codeql/codeql-config.yml` and excludes `tests/**`.

### Path injection (`cs/path-injection`)

`Path.GetFullPath()` is CodeQL's recognized sanitizer. Apply it at every entry point that receives a user-supplied path:

```csharp
filePath = Path.GetFullPath(filePath); // method entry — breaks the taint chain
```

`NameAndPaths.UserPath` resolves to `%LOCALAPPDATA%\SlideFiller` normally, or to `BasePath` (the executable
directory) in a portable build (`NameAndPaths.Portable`, a constant set by `-p:Portable=true`). The
`SLIDEFILLER_USER_PATH` environment variable overrides both (the tests use it). Every branch is wrapped in
`Path.GetFullPath`, so all derived paths inherit the sanitization. **Do not remove those wrappers.**

`NameAndPaths` lives in `SlideFiller.Infrastructure.Storage/Services/NameAndPaths.cs`; Application code sees only
`IWorkspace` (temp root, workflow log folder, imported folders). Layout under `UserPath`:

```
UserPath/
├── Instance.pid           — SingleInstanceLock (PID of the running daemon, for the "already running" message; the lock itself is a file outside UserPath)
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
                                     the workflow's jobs, deleted when the workflow finishes (`OnFinishedAsync`); a
                                     paused workflow keeps it.
Cache/Previews/{hash(path)}/{ticks}-{hash(font)}/{n}.png (TempFolder.PreviewsPath; slide previews, see ISlideRenderer).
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

- A sheet name that no longer exists, or a template slide index above the slide count, is only detected when the job
  starts (`PreviewGeneration`/`StartGeneration` never open the files).
- A source workbook edited during a pause is detected only when its selected row count changed; an edit that keeps
  the count resumes over the new values.
- A pause saves the finished rows before it stops, so a resume loses nothing; only a crash, or a save on pause that
  fails, redoes the up to 10 rows done since the last save.
- A formula saved without its result (some tools write such files) reads as an empty cell; nothing is calculated.
- Workbook passwords (`WorkbookIdentifier.Password`) are part of the recipe, so they are stored in the database and written in plain text into exported `*.recipe` packages.
- An image URL that points to a private network or the local machine is allowed: `ImageSourcePolicy` checks only the
  scheme and the host shape.
- Recipe import has no size limit: `RecipePackageService.Import` copies every allowed entry in full.
- `ResumeJob` on a job whose dependency is not `Complete` returns `Done` but starts nothing. Generation jobs have no
  dependencies, so it does not arise there.
- A `TextInstruction` placeholder is the bare name (`Name`, not `{{Name}}`). With braces the key never matches the
  template tag, so the text comes out blank with no error. (Read from `MustacheEngine.Render`; no test covers it.)
- A job's `Error` is live only: after a daemon restart the reason a job failed is only in the workflow's `.log`.
- A sub-workflow's jobs are not persisted; an unfinished child restarts from its first job after a restart.
- StreamJsonRpc sets no message-size limit; the pipe is protected only by `CurrentUserOnly`.
- `ImageInstruction.FallbackImagePath`'s init accessor normalizes against the current directory, so exporting a recipe
  whose fallback path was already bare would embed the exporter's working directory in `recipe.json` (harmless: import
  uses only the file name).
- There is no end-to-end test of `AllowLocalPaths` with a local path inside a data cell (the fixtures have none); the
  rule is covered through `ImageSourcePolicy` unit tests.

## Invariants Checklist

- [ ] Each module has a root `Registration.cs` with its DI setup
- [ ] Dependencies point inward only (exe → Infrastructure → Application → Domain; `Client` → `Protocol` +
  Application messages);
  `SlideFiller.Architecture.Tests` stays green
- [ ] Domain holds only what exists when the system is not running: no `Task`/`ValueTask` member, no `Lock`, no hook,
  no runtime flag; runtime behaviour lives on the Application live object that wraps the model
- [ ] Infrastructure implements only ports that need a third-party library
- [ ] Application code has no `File`/`Directory` call and no framework package; it uses `IFileStore`, `IWorkspace` and
  `ILogger`
- [ ] Only a job writes its `State` and only its `Workflow` writes the job's `Status`; only the workflow writes its own
  `Status`
- [ ] `SlideJob`'s per-row loop calls `ct.ThrowIfCancellationRequested()` before every row, never mid-row
- [ ] The persisted `CurrentRow` never exceeds the number of rows saved in the `.partial` working file (call `SaveAsync`
  only after the file is saved); a `.partial` or `.tmp` is never treated as a result, and the final output is only
  replaced by an `IFileStore.MoveFile` of a complete working file
- [ ] A client never calls the core directly: it sends a catalogued Mediator message; wire names are resolved only
  through `MessageCatalog` (no `Type.GetType` on wire input), and every new message gets a catalog line
- [ ] The daemon stops by pausing workflows (`Runtime.ShutdownAsync`), never by cancelling them
- [ ] An image-source cell value reaches the network or the file system only through `ImageSourcePolicy.Classify`
- [ ] A buffered store write never demotes a terminal job status, and a failed flush never loses queued writes
- [ ] Async library code uses `ConfigureAwait(false)`
- [ ] `record` for data, `sealed` for logic by default
- [ ] Image handling uses `Image` / NetVips; byte arrays only at boundaries
- [ ] All public APIs have XML documentation comments
- [ ] Serilog never writes to stdout — stderr only
- [ ] User-supplied file paths go through `Path.GetFullPath()` at method entry
- [ ] SQLite connection strings use `SqliteConnectionStringBuilder`, not string interpolation
- [ ] No SQL in code: data access goes through EF Core; the only statement is `DatabaseMigrator`'s WAL pragma
- [ ] Schema changes are EF migrations in the module that owns the table (single shared `Data.db`) — never an ad-hoc
  `CREATE TABLE`
- [ ] Deserializing external/untrusted data (recipe imports, etc.) normalizes possibly-`null` collection fields to empty
  rather than letting a `NullReferenceException` escape
