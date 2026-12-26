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
  the same time, each when its code changed, and `integration.yml` runs both together once neither failed. `docs.yml` tests and builds the user guide, and publishes it from `main`. A change of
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
├── docs/                               — `dev/` explains the code (Markdown), `site/` is the user guide (Docusaurus, en and vi)
├── CHANGELOG.md                        — what users notice, per version; the source of the release notes
├── assets/                             — logos and other artwork; the app and the daemon only hold links to them (`logo/icons` holds `app-icon.*` and what `bunx tauri icon` makes from `app-icon.svg`). Git on Windows needs the Developer Mode and `core.symlinks` for the links
├── clients/desktop/                    — Tauri 2 + Vite + React + TypeScript (Bun) UI; a client of the daemon, outside `daemon/`
│   └── src/                            — feature-based: `app/` (bootstrap, router), `features/<name>/` (components, store, hooks; features never import each other), `components/ui/` (shared primitives), `daemon/` (client of the daemon), `lib/` (pure helpers)
└── .github/                            — workflows (ci with daemon, desktop, integration; package, release, codeql), codeql config, CODEOWNERS
```

There are no `Utilities` files: a helper is named for what it does and lives in its module, or in `SlideFiller.Shared` when
it is general.

The UI is a separate client of the daemon: `clients/desktop`, described in [desktop-app.md](docs/dev/desktop-app.md). Nothing in `daemon/` may
depend on it. A change to a message, a field, a problem or the pipe updates `daemon/PROTOCOL.md` in the same commit.

Removed in the past and not to be reintroduced by accident: WorkflowCore (and Elsa), `Cryptography`, `Coordinator`,
`Acquisition`, `Collector`, the Recipe `Node`/`Edge` graph model, DbUp and Dapper (EF Core replaced them), the generic
`WorkflowEngine`, the `IService` facade, `Host.Desktop`, the library of saved recipes with its `*.recipe` packages,
dependencies and conditions between jobs, workflows inside workflows, `JobGate`, and logs as text.

## How it works

The explanations live in [`docs/dev`](docs/dev/README.md). **Read the page of an area before you change it**, and update it in
the same commit. This file holds only the rules.

| Area | Page |
|---|---|
| The ideas, the rings, problems, start and stop | [architecture.md](docs/dev/architecture.md) |
| `Domain.Workflows`, `Application.Workflows`: queue, order, statuses | [workflows.md](docs/dev/workflows.md) |
| `Server/`, `Protocol`, messages and events | [messages.md](docs/dev/messages.md), [PROTOCOL.md](daemon/PROTOCOL.md) |
| `Application.Generation`: compiler, jobs, texts, pictures, network, recipe | [generation.md](docs/dev/generation.md) |
| `Infrastructure.Documents`: reading, copying and saving files | [presentation-files.md](docs/dev/presentation-files.md) |
| `Infrastructure.Images` | [images.md](docs/dev/images.md) |
| Logs, database, stored JSON | [storage.md](docs/dev/storage.md) |
| `clients/desktop` | [desktop-app.md](docs/dev/desktop-app.md) |
| Packaging, updates, versions | [releases.md](docs/dev/releases.md) |
| Limits that are known: do not "fix" them silently, raise them with the user | [known-gaps.md](docs/dev/known-gaps.md) |

[common-changes.md](docs/dev/common-changes.md) lists every place a new message, problem, setting or table column has to reach.

The user guide is in [`docs/site`](docs/site/README.md), in English and Vietnamese. A change a user notices updates both
languages in the same pull request.

## Rules by area

Those the checklist at the end does not repeat.

**Messages and problems.** Objects publish through `IEventPublisher`, never through `IPublisher`. A handler makes one call into
an object or port, and refuses a request with `Require()`. An exception is for what nobody foresaw. A name on the wire is
`module.action`, or `module.object.action`. `Mediator` resolves every handler eagerly, so a handler whose ports are not
registered breaks start-up.

**Workflows.** Status, order and attempt have `internal` setters and are `Runtime`'s alone. A run is known by its name; never add
an id, and never parse the name of a job. Names are compared with `Naming.Names`.

**Generation.** What only the running job can find is the error of the job; everything else is found by the compiler. The count
of the slides in the file is right, not the stored number. What another column or crop makes good is `Information`, what
nothing makes good is one warning. The first chosen row is slide 1. Never look a slide up by index.

**Files and database.** Workbooks are read-only, and cells get the text Excel shows: add no formatting of our own. Files with
macros are not accepted. Stored values stay plain text and number columns: never switch a property to an EF value converter
or a `DateTimeOffset` column without migrating the data. A schema change is
`dotnet ef migrations add <Name> --project src/Infrastructure/SlideFiller.Infrastructure.<Module> --context <Module>DbContext --output-dir Persistence/Migrations`
(install `dotnet-ef` 11.0.x as a local or scratch tool). `fixtures/golden` pins the stored shapes.

**Images.** Always `using` for `Image`. A picture is cut and never made smaller or enlarged, and goes into the slide as a PNG
without metadata.

**The desktop app.** What has a meaning is TypeScript; Rust does only what a web page cannot. No text in a component: every one
is in `src/i18n`, in both languages, and a `Problem` gets its text from its name, never from `message`. Features never import
each other. Nothing guesses what the daemon will do. Quitting goes through `services/leaving.ts`. No view transition on
Linux: it can end the process of WebKitGTK. Another address the page loads from has to be added to the content security
policy in `tauri.conf.json`.

**Releases.** Changes a user notices go under `[Unreleased]` in `CHANGELOG.md` in the same pull request. The daemon is published
trimmed, so work with a new library or file format belongs in `e2e/package.spec.ts`. A version is raised in
`tauri.conf.json`, `Cargo.toml`, `package.json` and `SlideFiller.csproj` together.

## Dependency rules (enforced by `SlideFiller.Architecture.Tests`)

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

## DI registration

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
every row of the table in [Where a job goes on](docs/dev/generation.md#where-a-job-goes-on), changed sources, crashes. Do not write unit stubs that bypass that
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
