# Clean Architecture migration

Status: **approved 2026-12-09; open decisions resolved with the recommendations**. Rollback point: `0c46b7a2` (develop,
before the migration).

This plan moves SlideGenerator from a modular monolith with four loose tiers (Foundation, Domain, Application,
Host) to Clean Architecture, in which each layer is itself a modular monolith: a layer holds one project per
module. It also replaces DbUp + Dapper with EF Core, and applies the code principles of thnhmai06 to the whole
codebase. The reference architecture is osuBasil (`/mnt/shared/Development/osuBasil`), adapted where noted.

## Decisions taken in the interview

| Topic                | Decision                                                                                                                                                                                                                                             |
|----------------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Physical layout      | One project per layer × module, named `SlideGenerator.{Layer}.{Module}`, in `src/{Layer}/`                                                                                                                                                           |
| Domain               | Also split per module (unlike osuBasil, which has one `Basil.Domain`)                                                                                                                                                                                |
| Layer meaning        | osuBasil: Domain = rules that hold while the app is not running; Application = contracts that need a third party, plus everything implementable from those contracts alone; Infrastructure = implementations of those contracts; Host = presentation |
| DDD depth            | osuBasil style: Domain holds entities, value objects and every rule of one object (state, invariants, transitions, outcome). Synchronous, no repository, no event, no lock, no I/O. Repository ports live in `Application.{Module}/Persistence/`     |
| Mediator             | Not adopted. ViewModels call Application service contracts directly                                                                                                                                                                                  |
| Technical ports      | Own Application modules: `Application.Documents`, `Application.Images`, `Application.Cloud`                                                                                                                                                          |
| Persistence          | Repository per module in `Infrastructure.{Module}/Persistence/`; shared plumbing and migrations in `Infrastructure.Persistence`                                                                                                                      |
| ORM                  | **EF Core (SQLite provider) replaces DbUp + Dapper**, EF Migrations replace the DbUp script                                                                                                                                                          |
| File I/O             | Application creates no file stream: job output and image cache become storage ports implemented in `Infrastructure.Generation`                                                                                                                       |
| Host                 | `SlideGenerator.Host.Desktop` (Avalonia UI library) + `SlideGenerator` (exe, composition root)                                                                                                                                                       |
| Predictable failures | Outcome enums / tuples instead of exceptions                                                                                                                                                                                                         |
| Tests                | One test project per source project with logic, mirroring `tests/{Layer}/`, plus `SlideGenerator.Architecture.Tests`                                                                                                                                 |
| Principles           | Whole codebase, not only the moved code                                                                                                                                                                                                              |
| Docs                 | Rewrite `AGENTS.md` for the new architecture (no `docs/` tree)                                                                                                                                                                                       |
| Execution            | Big-bang on `develop`, subagents per module, after approval of this plan                                                                                                                                                                             |

## Decisions resolved after the interview (recommendations accepted)

1. **Where the generic Workflow Engine lives.** It runs one `Task.Run` per workflow. osuBasil says "Application
   holds no background run"; your definition ("implementable from the contracts alone") allows it in
   Application. *Recommendation:* `Application.Workflows` — the engine needs no third party, and the host does
   not own its loop (each run is the consequence of an operation, not a periodic job).
2. **Outcome enum convention.** osuBasil uses `Denied = 0, Ok = 1` because of privileges; SlideGenerator has no
   privileges. *Recommendation:* `Ok = 0`, other members from 1, one enum per acted-on object (`WorkflowOutcome` already
   exists in the engine with another meaning — it is renamed `WorkflowEnd`).
3. **`ImageSourcePolicy`.** `Classify` calls `File.Exists`. *Recommendation:* split the pure classification of a
   cell (URL shape, host rules, "looks like a local path") into `Domain.Generation`, and put the existence check
   behind the job-output storage port.
4. **Existing dev `Data.db`.** EF Migrations start a fresh history (`InitialCreate`), so an old `Data.db`
   (DbUp journal `SchemaVersions`) is not migrated. *Recommendation:* pre-release rule — at startup, if the
   database has `SchemaVersions` and no `__EFMigrationsHistory`, rename it to `Data.db.bak-<timestamp>` and
   create a new one. No data import.

## Layer rules

**Domain** is the system at rest. A type belongs here only when it is stored, or is a rule that stays true
while the app is not running. Domain references only `SlideGenerator.Shared` and other Domain modules below it.
No `Task`, no I/O, no lock, no logging, no framework package (`System.Text.Json` attributes included: wire
shapes move to Infrastructure mappers, see "Persisted shapes").

**Application** offers the contracts (service contracts used by the host, ports implemented by
Infrastructure) and does everything that needs only those contracts: orchestration, coordination of several
objects, gates, the workflow engine. It creates no connection, no file stream and no Infrastructure type, and
reads no configuration. Logging uses `Microsoft.Extensions.Logging.Abstractions` (`ILogger`, `BeginScope`):
plumbing gets no contract.

**Infrastructure** implements Application ports with a technology: EF Core, Syncfusion, Stubble, NetVips,
OpenCV, `HttpClient`, Serilog, the file system. A module's Infrastructure project references its own
Application project and the shared projects, never another module's Infrastructure.

**Host** (`SlideGenerator.Host.Desktop`) translates user interaction into calls of Application contracts and
back. It references Application projects only, never Infrastructure.

**Composition root** (`SlideGenerator`) is the exe: `Program.Main`, Velopack, single-instance lock,
bootstrap logger, configuration, DI wiring (`Add{Module}Application()` / `Add{Module}Infrastructure()`),
database migration at startup. Nothing references it except tests.

## Project graph

```
src/
├── SlideGenerator.Shared/                         (Shared)  Naming, TextNormalization, Sha256, Math
├── Domain/
│   ├── SlideGenerator.Domain.Documents/           identifiers: Workbook/Worksheet/Column, Presentation/Slide/Shape, types
│   ├── SlideGenerator.Domain.Images/              RoiOption family, AnchorType, InterestType, Face
│   ├── SlideGenerator.Domain.Recipes/             Recipe, Mapping, WorksheetSource, PresentationSource, Instructions, RowFilter
│   ├── SlideGenerator.Domain.Generation/          Workflow, Job (status/phase transitions, CurrentIndex rule), JobSpecification,
│   │                                              RequestStatus rules, ImageSource classification, output naming
│   └── SlideGenerator.Domain.Settings/            Setting (+ Appearance/Network/Performance) and their validation
├── Application/
│   ├── SlideGenerator.Application.Shared/         progress/event-bus contracts, PartialResult (renamed), paths contract
│   ├── SlideGenerator.Application.Workflows/      generic engine (no project reference at all — unchanged invariant)
│   ├── SlideGenerator.Application.Documents/      Ports: workbook/presentation opener + components, ITemplateEngine; TextComposer
│   ├── SlideGenerator.Application.Images/         Ports: IImageLoader, IImage, IFaceDetector, IInterestCropper; SmartCropper, AnchorCropper
│   ├── SlideGenerator.Application.Cloud/          Ports: ICloudClient, ContentInfo
│   ├── SlideGenerator.Application.Settings/       ISettingProvider / ISettingManager (ports)
│   ├── SlideGenerator.Application.Recipes/        Persistence/IRecipeRepository, Storage/IRecipePackages, recipe service
│   ├── SlideGenerator.Application.Summaries/      SummarizationService + summaries (pure on Documents ports)
│   └── SlideGenerator.Application.Generation/     IService (split, see audit), SlideGenerationWorkflow, JobExecutor, JobGate,
│                                                  Persistence/IJobs+IWorkflowsRepository, Storage/IJobOutputs, IImageCache, ILogNotifier
├── Infrastructure/
│   ├── SlideGenerator.Infrastructure.Shared/      NameAndPaths, FileAccessHelper, Pool<T>
│   ├── SlideGenerator.Infrastructure.Persistence/ AppDbContext composition, EF Migrations, migrator, legacy-db rename
│   ├── SlideGenerator.Infrastructure.Documents/   Syncfusion components + openers, Stubble engine, license target, Obfuscar target
│   ├── SlideGenerator.Infrastructure.Images/      NetVips image/loader, libvips interest cropper, YuNet + pool, OpenCV runtimes, YuNet.onnx
│   ├── SlideGenerator.Infrastructure.Cloud/       CloudClient (HttpClient), resolvers (Google Drive)
│   ├── SlideGenerator.Infrastructure.Logging/     Serilog file/console formatters, sinks, file logger factory, LogFileReader
│   ├── SlideGenerator.Infrastructure.Settings/    JSON SettingManager
│   ├── SlideGenerator.Infrastructure.Recipes/     EF RecipeRepository (+ entity config), .recipe zip packages
│   └── SlideGenerator.Infrastructure.Generation/  EF Jobs/Workflows repositories (+ buffering), job output file storage, image cache files
├── Host/
│   └── SlideGenerator.Host.Desktop/               App.axaml, Shell, Features, Components, Converters, Resources, Services (UI only)
└── SlideGenerator/                                exe: Program, Bootstrap, appsettings.json, DI wiring, Velopack
```

Module graph inside each layer (no cycle): Documents, Images, Cloud, Settings at the bottom; Recipes uses
Documents and Images; Summaries uses Documents; Generation uses Documents, Images, Cloud, Settings, Recipes.
`Infrastructure.Persistence` references the Infrastructure projects that own an EF model (Recipes,
Generation), as in osuBasil; only the root references it.

Each project registers itself with one `Add{Module}Application()` / `Add{Module}Infrastructure()` /
`AddDesktopHost()`; that is its only public surface besides its contracts. `InternalsVisibleTo`: an
Application project grants its own Infrastructure project, the root and the tests of both; an Infrastructure
project grants the root, `Infrastructure.Persistence` and its tests.

## File mapping (old → new)

| Old                                                                                                                     | New                                                                                                            |
|-------------------------------------------------------------------------------------------------------------------------|----------------------------------------------------------------------------------------------------------------|
| `Utilities/{Naming,TextNormalization,Sha256,Math}`                                                                      | `Shared/` (by category, no `Utilities` name)                                                                   |
| `Utilities/{FileAccessHelper,Pool}`                                                                                     | `Infrastructure.Shared/`                                                                                       |
| `Settings/Immutable/NameAndPaths`                                                                                       | `Infrastructure.Shared/Paths/` (Application gets only the paths it needs through ports)                        |
| `Settings/Mutable/Setting*`                                                                                             | `Domain.Settings/`                                                                                             |
| `Settings/Mutable/SettingManager` (interfaces)                                                                          | `Application.Settings/` ; implementation → `Infrastructure.Settings/`                                          |
| `Settings/Database/*` (DbUp)                                                                                            | deleted → `Infrastructure.Persistence/` (EF Migrations)                                                        |
| `Cloud/CloudClient` (`ICloudClient`, `ContentInfo`)                                                                     | `Application.Cloud/Ports/` ; `CloudClient`, `Resolvers/` → `Infrastructure.Cloud/`                             |
| `Logging/*`                                                                                                             | `Infrastructure.Logging/` ; `LogNotification` contract → `Application.Shared/Progress/`                        |
| `Document/*/Identifiers/*`                                                                                              | `Domain.Documents/`                                                                                            |
| `Document/*/Components/*` (`I*` interfaces)                                                                             | `Application.Documents/Ports/` ; `Sf*` → `Infrastructure.Documents/`                                           |
| `Document/*Opener`                                                                                                      | interface → `Application.Documents/Ports/` ; `Sf*Opener` → `Infrastructure.Documents/`                         |
| `Document/Template/TemplateEngine`                                                                                      | `ITemplateEngine` → `Application.Documents/Ports/` ; `MustacheEngine` → `Infrastructure.Documents/`            |
| `Document/Template/TextComposer`                                                                                        | `Application.Documents/Text/`                                                                                  |
| `Image/Cropping/RoiOption`, `AnchorType`, `InterestType`, `FaceDetection/Face`                                          | `Domain.Images/`                                                                                               |
| `Image/Cropping/{SmartCropper,AnchorCropper}`                                                                           | `Application.Images/Cropping/`                                                                                 |
| `Image/Cropping/InterestCropper` (libvips), `Loading/*` (Vips), `FaceDetection/{YuNet,YuNetPool}`, `AdapterConversions` | `Infrastructure.Images/` (interfaces → `Application.Images/Ports/`)                                            |
| `Workflows/Engine/*`                                                                                                    | `Application.Workflows/`                                                                                       |
| `Recipe/Models/*`                                                                                                       | `Domain.Recipes/` (JSON attributes removed, see below)                                                         |
| `Recipe/Services/RecipeEntry`                                                                                           | `Application.Recipes/Persistence/`                                                                             |
| `Recipe/Services/RecipeRepository`                                                                                      | port → `Application.Recipes/Persistence/` ; EF impl → `Infrastructure.Recipes/Persistence/`                    |
| `Recipe/Services/RecipePackageService*`, `Formats/*`                                                                    | port → `Application.Recipes/Storage/` ; zip impl + JSON format → `Infrastructure.Recipes/Packages/`            |
| `Summarizer/*`                                                                                                          | `Application.Summaries/`                                                                                       |
| `Generator/Jobs/Models/*`, `RequestStatus`, `JobOutput` naming, `ImageSourcePolicy` (pure part)                         | `Domain.Generation/`                                                                                           |
| `Generator/{Service,Request,Summary,PartialResult}`                                                                     | `Application.Generation/Services/` (split by category, see audit)                                              |
| `Generator/Workflows/*`, `Jobs/{JobExecutor,JobGate}`                                                                   | `Application.Generation/` (`Serilog.Context` → `ILogger.BeginScope`)                                           |
| `Generator/Jobs/{ImageCache,PreflightCleanup}`                                                                          | port → `Application.Generation/Storage/` ; files → `Infrastructure.Generation/Storage/`                        |
| `Generator/Persistence/*`                                                                                               | ports → `Application.Generation/Persistence/` ; EF impl + buffering → `Infrastructure.Generation/Persistence/` |
| `Generator/Progress/LogFileReader`                                                                                      | `Infrastructure.Logging/` (port in `Application.Generation`)                                                   |
| `Desktop/Program.cs`, `Bootstrap/*`, `appsettings.json`, DI in `App.axaml.cs`                                           | `SlideGenerator/`                                                                                              |
| `Desktop/*` (rest)                                                                                                      | `Host.Desktop/`                                                                                                |

## Build payload that moves with the code

- `GenerateLicenseKey` (`.env` relative path becomes `..\..\..\.env`) and `ObfuscateAssembly` targets →
  `Infrastructure.Documents.csproj`. The generated `SyncfusionLicense` registration moves with it.
- OpenCvSharp runtime package references (GitHub Packages feed) and `ML/YuNet.onnx` content →
  `Infrastructure.Images.csproj`.
- `ApplicationIcon`, `PackageId`, Velopack, `appsettings.json` embedded resource, `OutputType WinExe` →
  `SlideGenerator.csproj`. **Keep `AssemblyName` = `SlideGenerator.Desktop` and Velopack `packId`** so existing
  installs keep updating; only the project name changes.
- Avalonia assets (`AvaloniaResource`, `.resx`) → `Host.Desktop.csproj`. The previewer needs
  `BuildAvaloniaApp()`; keep one in `Host.Desktop` for design time.
- `InternalsVisibleTo` lists rewritten per the rule above.
- Tests: explicit `PackageReference`s per test project (the `PrivateAssets="all"` pitfall).
- CI already enumerates `tests/**/*.csproj`; check the fixture-copy step path (`Generator.Tests` →
  `Application.Generation.Tests` / integration project). Update `Taskfile.yml` run project, CodeQL/Qodana
  paths, `ApplyCopyright` globs.

## EF Core

- Packages: `Microsoft.EntityFrameworkCore.Sqlite` + `Microsoft.EntityFrameworkCore.Design` (design only in
  `Infrastructure.Persistence`), version matching the .NET 11 SDK. DbUp, `dbup-sqlite` and Dapper are removed.
- Each owning module has its own entity configuration (`IEntityTypeConfiguration<T>`) and row types in its
  Infrastructure project; `Infrastructure.Persistence` composes one `AppDbContext` over them (one SQLite file,
  one migration history), registers `IDbContextFactory<AppDbContext>` and runs `Database.Migrate()` from the
  root at startup, where `DatabaseMigrator.Migrate` runs today.
- Connection string built with `SqliteConnectionStringBuilder` (CodeQL rule kept).
- Short-lived contexts per operation (`IDbContextFactory`), as the repositories open a connection per
  operation today.
- `JobsRepository` buffering stays (`BufferedRepository`), but the batch upsert becomes one SQL
  `INSERT … ON CONFLICT(WorkflowId, JobId) DO UPDATE … WHERE Status NOT IN (Complete, Cancelled, Error)` through
  `Database.ExecuteSqlAsync` inside a transaction: EF Core has no upsert, and the "never demote a terminal
  status" invariant must stay in the database statement. The Dapper positional `JobRow` constraint disappears.
- Schema is identical to `001_2.0.0.sql` (same tables, columns, keys), produced as `InitialCreate`.

## Persisted shapes (must not change silently)

Three stored shapes depend on type names and JSON layout: recipe JSON in `Recipes`, `Jobs.*Json` columns, and
exported `.recipe` packages (`RowFilter` uses `[JsonPolymorphic]` with discriminator `mode`; `RoiOption` uses
`RoiOptionJsonAdapter`).

1. **Before moving anything**, capture golden files from the current build: one recipe JSON covering every
   `RowFilter` and `RoiOption` variant, one `JobSpecification` JSON, one `.recipe` package. Add round-trip
   tests against them.
2. Domain types lose their JSON attributes; the wire shape moves to `System.Text.Json` contracts/DTOs in the
   Infrastructure project that writes it (`Infrastructure.Recipes` for recipe JSON and packages,
   `Infrastructure.Generation` for job columns).
3. The golden tests must pass unchanged: **wire shape unchanged** is a requirement of this migration.

The log line format is also persisted (`FileLogFormatter` writes the `WorkflowId/JobId/RowIndex` scope path,
`LogFileReader` parses it back). Moving from `Serilog.Context.LogContext` to `ILogger.BeginScope` must produce a
byte-identical line; a golden log test is added before the switch if none exists.

## Code-principles audit (applied everywhere)

Seeded from what is visible today; each subagent extends the list for its module and reports it.

- **Names**: five `Utilities.cs` files (Cloud, Generator, Logging, Recipe, Image/Cropping) — split by
  responsibility and named for it. `Generator` → `Generation`, `Summarizer` → `Summaries`. Repository verbs
  follow the closed set (`CreateAsync`, `UpdateAsync`, `GetAsync`, `ListAsync`, `DeleteAsync`, `ReplaceAsync`
  instead of upsert). Engine `WorkflowOutcome` (end of a run) renamed to free the `{Object}Outcome` family.
- **One type per concept per file**: `Request.cs` holds `Request`, `WorkflowRecord`, `ConflictKind`,
  `JobProblem`, `PlannedJob`; `NameAndPaths.cs` holds nine types. Split where types are not used by one owner.
- **Results vs exceptions**: `CreateAsync` throws on output-path conflicts and job problems; recipe import throws
  on bad packages; settings validation. → outcome enums/tuples. ViewModels and their tests follow.
- **Cancellation on writes**: `CreateAsync`, repository writes, `DeleteAsync`, settings save take no `ct`
  unless the business allows a cancel that leaves nothing half done.
- **Category views instead of a flat facade**: `IService` mixes planning (`Preview`, `Create`), control (`Stop`/`Pause`/
  `Resume`/`StopAll`/`PauseAll`), listing and deletion → `service.Runs.CreateAsync`,
  `service.Runs.PauseAsync`, … grouped by acted-on resource.
- **Behaviour on the owner**: job/workflow status rules (`RequestStatusRules.Derive`, `DeriveWorkflowPhase`,
  status assignment) move onto the Domain `Workflow`/`Job` types; `GeneratorWorkflowObserver` and
  `SlideGenerationWorkflow` call them instead of deciding.
- **Grouped fields**: `RowFilter` columns in `Jobs` (`RowFilterType` + 4 nullable scalars) stay flat only in the
  row type; the domain keeps the `RowFilter` value.
- **Types per concept**: timestamps as `DateTimeOffset`, durations as `TimeSpan` (check settings and
  `SaveEveryInterval`), paths not passed as raw strings where a type exists.
- **Concurrency**: review every `lock`/`SemaphoreSlim` (`Service` create lock, `BufferedRepository`, `JobGate`,
  `ImageCache`) against "avoid, then concurrent structure, then one lock per thing".
- **Docs**: public summaries with the closed verb set, no mechanism, parameters on `<param>`.
- **Tests**: behaviour through observable state; rename to `[Method]_[Scenario]_[ExpectedResult]`; add
  architecture tests (`NetArchTest.Rules` or `ArchUnitNET`) for: Domain has no reference outside Domain and
  Shared; Application has no Infrastructure/EF/Syncfusion/NetVips/Serilog reference; no Infrastructure module
  references another module (except Persistence); Host references no Infrastructure; `Application.Workflows`
  references nothing.

## Execution

0. **Baseline** (done before approval): full `dotnet test` counts per project, recorded below.
1. **Golden files** (me): recipe/JobSpecification/package JSON and log-line goldens + round-trip tests, on the
   current structure. Commit.
2. **Skeleton** (me, serial): all new csproj with references, `SlideGenerator.slnx`, `Registration`/DI stubs,
   build payload moves, architecture test project. Shared files (`slnx`, `Directory.Build.props`, `ci.yml`,
   `Taskfile.yml`, `nuget.config`) stay with me.
3. **Move + principles, by subagent per module**, in dependency order, each touching only its own project
   folders and their test folders: Shared + Domain modules → Application modules → Infrastructure modules (EF
   Core included) → Host.Desktop + root. I review every diff before the next wave.
4. **Integration** (me): build, full test run, architecture tests, golden tests, run the app once (create a
   recipe, run a workflow, pause/resume, kill + crash-resume).
5. **AGENTS.md rewrite** (me) for the new architecture, invariants and commands.
6. Commit on `develop` (one commit per wave, so each wave can be reverted).

Success criteria: solution builds with zero new warnings; every test that passed in the baseline passes (or is
replaced by an equivalent test in its new project); golden tests unchanged; architecture tests green; app
starts, generates a deck, pauses/resumes and crash-resumes.

## Baseline

`dotnet test SlideGenerator.slnx` at `0c46b7a2`, Linux x64, 2026-12-09: **730 total, 713 passed, 7 failed,
10 skipped.**

| Project         | Passed | Failed | Skipped |
|-----------------|--------|--------|---------|
| Utilities.Tests | 53     | 0      | 0       |
| Settings.Tests  | 7      | 0      | 0       |
| Logging.Tests   | 17     | 0      | 0       |
| Workflows.Tests | 11     | 0      | 0       |
| Cloud.Tests     | 56     | 2      | 0       |
| Document.Tests  | 75     | 5      | 0       |
| Image.Tests     | 142    | 0      | 0       |
| Recipe.Tests    | 62     | 0      | 0       |
| Generator.Tests | 152    | 0      | 10      |
| Desktop.Tests   | 138    | 0      | 0       |

Failures that exist before the migration (not caused by it, not fixed by it unless you ask):

- `Document.Tests` `SlideIntegrationTests.GetPreview_…`: SkiaSharp native library fails to load on this
  Linux machine (`SkiaApi` type initializer).
- `Document.Tests` `WorksheetUsedRangeIntegrationTests` (4 tests): `Sequence contains more than one element` —
  looks like a real bug or a fixture problem; to investigate separately.
- `Cloud.Tests` `CloudResolverIntegrationTests.Inspect_MatchesShouldDownload` (2 `bit.ly` cases): network,
  20 s timeouts.
- The 10 skips in `Generator.Tests` are the integration tests that need the Syncfusion license.

## Progress and handoff (2026-12-09)

Wave A (mechanical move) is done in the working tree but **not committed**. HEAD is `635d4584` (golden tests).
`dotnet build SlideGenerator.slnx` has 0 errors. `dotnet test`: 735 total, 702 passed, 23 failed, 10 skipped.

- 7 failures are the known baseline ones (Documents: SkiaSharp + `WorksheetUsedRange` ×4; Cloud: `bit.ly` ×2).
- 16 new failures are all in `Host.Desktop.Tests` (`DesignSystemTests`, `JobProblemLocalizationTests`,
  `RequestStatusLocalizationTests`, `ThemeServiceTests`). They locate source files through the hard-coded path
  `Path.Combine(..., "src", "SlideGenerator.Desktop")`; it must become `"src", "Host", "SlideGenerator.Host.Desktop"`.
  `ThemeServiceTests` has not been inspected yet and may fail for another reason.

Next steps, in order:

1. Fix the Desktop test paths; the test run must show only the 7 baseline failures. Then remove unused usings
   (`dotnet format SlideGenerator.slnx style --diagnostics IDE0005` or Rider cleanup), rebuild, and commit Wave A on
   `develop` ("refactor: move modules into Clean Architecture layer projects").
2. Wave B, per module (subagents allowed, review their output). First item, decided by the user after the plan:
   the document object models `IPresentation`, `ISlide`, `IShape`, `IParagraph`, `ITextPart`, `IWorkbook`,
   `IWorksheet` move from `Application.Documents` to `Domain.Documents` as **abstract classes** (the business says
   what they have, not what they are). `Application` holds only method contracts (openers, `ITemplateEngine`, …)
   and the models those contracts need. The Syncfusion `Sf*` types in `Infrastructure.Documents` derive from them.
   Then: remove the temporary violations (Application.Generation → Infrastructure.Shared reference, Serilog in
   Application, file I/O in JobExecutor/ImageCache/Service/Summaries behind storage ports), outcome enums, category
   views, no cancellation token on writes, rename `Utilities.cs` files, add `tests/SlideGenerator.Architecture.Tests`.
3. Wave C: DbUp/Dapper → EF Core (section "EF Core"); golden files must stay unchanged.
4. Wave D: root `SlideGenerator` exe vs `Host.Desktop` library; update Taskfile.yml, CI/CodeQL/Qodana paths and the
   CI fixture-copy step.
5. Rewrite AGENTS.md, run `scripts/ApplyCopyright` (the `Project:` header lines still name old projects), record
   the deviations below. Commit per wave; push after milestones (allowed by the user).

Deviations from the plan so far: logging lives in `Infrastructure.Shared/Logging` (an Infrastructure module may not
reference another module's Infrastructure); no `Application.Shared` (it would be empty); the recipe package folder is
`Packaging/` because `.gitignore` ignores `**/[Pp]ackages/*`.

Pitfalls met during Wave A:

- Inside any `SlideGenerator.*` namespace the bare name `Application` resolves to the namespace
  `SlideGenerator.Application`, so Avalonia's class must be written `Avalonia.Application` (and
  `Microsoft.Extensions.Hosting.Host` likewise).
- Application interfaces clash with Syncfusion's same-named interfaces in `Sf*` files; solved with aliases such as
  `using IShape = SlideGenerator.Application.Documents.Presentations.IShape;`.
- A plugin hook blocks recursive force-delete and force-clean commands in the project: move stale folders to the
  scratchpad instead.

### Wave A result (commit 1df47597)

Committed and pushed. 735 tests, 7 failures = baseline. `ThemeServiceTests.ApplyFromSettings_ReducedMotionToggled_...`
failed in two full-suite runs ("calling thread cannot access this object", headless Avalonia) and passes alone
(138/138): treat as a flake of the shared headless session until proven otherwise. IDE0005 cleanup via
`dotnet format` is a no-op here; unused usings are cleaned in Wave B (Rider inspection).
Old `Settings.csproj.DotSettings` was not carried over (Rider-only file, intentionally dropped).

### Extra Wave B decisions from the user (2026-12-09)

- Document object models (`IPresentation`, `ISlide`, `IShape`, `IParagraph`, `ITextPart`, `IWorkbook`,
  `IWorksheet`) → `Domain.Documents`, as abstract classes (structs where they are plain values).
- `*Identifier` types (`ColumnIdentifier`, `WorkbookIdentifier`, `WorksheetIdentifier`, `PresentationIdentifier`, …)
  and similar small value models → `readonly record struct`. Keep the JSON shapes pinned by the golden files unchanged.

## Wave B status (paused by the user, 2026-12-09)

Done and pushed: golden-safe struct conversion of the `*Identifier` types, `ImageEditInstruction` and
`PresentationSource`
(`readonly record struct`); `Instruction` abstract base of `TextInstruction`/`ImageInstruction`; `System.Text.Json`
kept out of Domain (converter + property order live in `Infrastructure.Recipes` and `Infrastructure.Generation`);
`AppearanceSetting` + `ThemeMode` moved to `Host.Desktop` (`IAppearanceStore`, own file `Data/Appearance.json`, an old
`appearance` block in `UserSettings.json` is ignored); document object models are abstract classes in
`Domain.Documents` (`Presentation`, `Slide`, `Shape`, `Paragraph`, `TextPart`, `Workbook`, `Worksheet` + `ReadOnly*`
views, "bridge" pattern for the covariant collections); saving/rendering are Application contracts
(`IPresentationWriter`, `IWorkbookWriter`, `ISlideRenderer`); 294 unused usings removed (compiler IDE0005 with a
temporary `.editorconfig` line; `dotnet format` is a no-op here); `Application.Generation` no longer references
Serilog or `Infrastructure.Shared`: new `Application.Logging` (`IFileLoggerFactory`, `LogNotification` with
`LogLevel`), `ILogger.BeginScope` replaces `LogContext`, `IWorkspace` + `HttpClients.Download` replace `NameAndPaths`.

Still open in Wave B (not started):

- Code-principles sweep: outcome enums, category views, no cancellation token on writes, `Utilities.cs` renames,
  other records not yet converted to structs (`WorksheetSource` holds a set and a filter, left as class records).
- Kept on the Domain `Presentation`: `RemoveEncryption`/`RemoveWriteProtection` (in-memory flag changes).
  `IWorkbookWriter` has no caller yet (`Workbook.Save` was unused). `SfPresentationWriter` implements both the
  writer and the renderer contract (split it if the name bothers you).
- `ThemeServiceTests.ApplyFromSettings_ReducedMotionToggled_...` is intermittent under the full suite (headless
  Avalonia session race); passes alone.
- File I/O: Application has no `File`/`Directory` call left. Built as ONE thin pass-through port `IFileStore`
  (`Application.Storage`, impl `Infrastructure.Shared/Storage/LocalFileStore`, `AddStorageServices()`), not the semantic
  `IJobOutputs`/`IImageCache` ports the layout table above sketches (Summaries needs it too). Semantic ports remain
  an option. `JobOutput.GetPartialPath` stays static path math. Verified locally with the Syncfusion key: 0 skipped.
- Pacing fix (`8a3c5121`, harness `RecordingEventBus` sleeps 150 ms per Generating publish): Generation integration
  tests green on 5 CI runners; `macos-x64` died in Restore (infrastructure), so unverified there. The earlier
  "needs a way to slow a row" note is resolved by this.
- CI Documents.Tests: 4-5 red on CI (4 `WorksheetUsedRange*` + `GetPreview`) even with the secret; locally with a real
  key only `GetPreview` fails, so the CI secret is probably not a valid 35.2.17 key (`HasLicense()` only checks
  non-empty).
- Qodana workflow fails on every push since `0c46b7a2`; not investigated.
- `tests/SlideGenerator.Architecture.Tests` exists (project-file rules: Domain -> Domain/Shared only, Application ->
  Domain/Application/Shared only, Infrastructure never -> Host, no Serilog/Syncfusion/NetVips/OpenCV/SQLite/Dapper/DbUp/
  Avalonia/EF/System.Text.Json package in Domain or Application). Green.
- CI with the Syncfusion key (`34f4472c`, all 6 runners): `Job_PersistedIndexNeverExceedsTheRowsSavedInTheWorkingFile`
  was already red before the move and `CrashThenResume_...` is red now. Both pause/crash on the live bus after row 10 of
  an 18-row fixture (`Data` has no more rows), so they race the job finishing; `midSnapshot.Phase` was `Done`. The
  generation source diff between `2782b965` and `34f4472c` is two removed usings, so this is test pacing (rows got
  faster on CI), not a behaviour regression. Not reproducible locally (no key). Fix needs a way to slow a row
  deterministically (e.g. a test `ITextComposer`/cropper delay) rather than a bigger fixture.

## Wave C result (EF Core)

DbUp, `dbup-sqlite` and Dapper are gone. Deviations from the "EF Core" section above:

- One `DbContext` per module, not one `AppDbContext`: `GenerationDbContext` (Workflows, Jobs) and `RecipesDbContext`
  (Recipes), each with its own `InitialCreate` migration and history table (`__EFMigrationsHistory_Generation` /
  `_Recipes`). A composed context would force `Infrastructure.Persistence` to reference the module Infrastructures.
  `Infrastructure.Persistence` keeps only `DatabaseMigrator.Migrate(context, historyTable)`: WAL pragma on a raw
  connection, then `Database.Migrate()`. `Program.Main` calls `Registration.MigrateDatabase` of both modules.
- A `Data.db` created by the old DbUp script (has `SchemaVersions`, no history table) is adopted: the initial migration
  is recorded as applied, data is kept. No rename needed.
- Repositories keep the stored shapes 1:1 (string `Status`/`Phase`, UTC text timestamps, JSON text columns); the Jobs
  upsert is still one raw `INSERT … ON CONFLICT … WHERE Status NOT IN (terminal)` per row in one transaction.
- Guards: `DatabaseMigratorTests` compare `pragma_table_info` of an EF-built DB with one built from
  `tests/fixtures/legacy-schema-001.sql`, and adopt a legacy DB with data.
- Migrations were generated with `dotnet-ef` 11.0.1 (installed outside the repo). Regenerate with
  `dotnet ef migrations add <Name> --project src/Infrastructure/SlideGenerator.Infrastructure.<Module> --context <Module>DbContext --output-dir Persistence/Migrations`
  (check that the snapshot lands in `Persistence/Migrations`, not under a `SlideGenerator/` folder).

## Wave D result (root exe)

`src/SlideGenerator/SlideGenerator.csproj` is the exe (`AssemblyName` `SlideGenerator.Desktop`, `PackageId`
`SlideGenerator.Desktop`, `ApplicationIcon`, `appsettings.json`, `PORTABLE` define, Velopack run hook): `Program`,
`SingleInstanceLock` (tests: `tests/SlideGenerator.Tests`) and `Composition` (the DI wiring that used to be
`App.ConfigureServices`). `Host.Desktop` is a library; `App` takes the wiring as a delegate
(`new App(Composition.Compose)`; the parameterless ctor only registers the desktop services, for the designer).
Taskfile run project updated; CI enumerates `tests/**` so needed no change; no workflow referenced the old exe path.

Deviation: `Host.Desktop` still references Infrastructure projects (`NameAndPaths`, recipe persistence/format types,
settings and progress types are used by ViewModels). Cutting that needs those types moved behind Application
contracts; not done. `Metadata`, `UpdateChecker` stay in the Host (About page and `App` use them).
Smoke run on this Linux box: the exe starts (migrates `Data.db`, adopting the legacy database) and then dies in the
SkiaSharp native version check (`libSkiaSharp 119.0` incompatible). The pre-split build (`c85a1592`) dies identically,
so it predates Wave D and is a property of this machine.
