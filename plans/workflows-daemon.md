# Plan: Workflows redesign + daemon (PR 1 of 2)

## Context

The maintainer finds the workflow system hard to read:

- names are generic;
- business logic is scattered across services that write state back, instead of living in objects;
- workflow and job responsibilities are blurred;
- the UI calls the core directly, so no second client can share the work.

An interview fixed the intent (below). This PR rewrites the workflow system the object-oriented way osuBasil
(`/mnt/shared/Development/osuBasil`) is written, and moves the core into a headless daemon that clients reach
over a named pipe. The UI is rewritten in a later effort. PR 2 renames `Recipes` → `Generation` and restructures it.

## Step 0 (first thing executed)

1. Create the branch: `git switch -c refactor/workflows-daemon` from `develop`.
2. Delete the old plans, which are already implemented:
   `git rm plans/backend-remediation.md plans/backend-remediation-progress.md plans/clean-architecture.md plans/domain-reference.md`.
3. Save this whole document as `plans/workflows-daemon.md`.
4. Fix the stale mention of `plans/clean-architecture.md` in AGENTS.md during the doc batch (G).

---

# Intent (confirmed 2026-12-11)

**Outcome.** A headless daemon (`slidegen serve`) owns the whole core: engine, database, Mediator.

- **Objects.** `abstract Workflow` and `abstract Job<TState>` are real objects. Each owns its state in a `record struct`
  and changes it itself.
- **Dependency graph.** A workflow contains its jobs as declared properties, ordered with `after:` / `when:`. A
  sub-workflow is added like a job.
- **Recovery unit.** A job is the atomic unit and the unit of recovery: it defines how it continues from its own state.
- **One stop path.** Pause, stop and crash share one mechanism. After a crash a workflow is **Paused**, never resumed
  automatically.
- **Mediator for everything:** workflows, recipes, settings, previews, summaries. Clients use StreamJsonRpc over a named
  pipe with `CurrentUserOnly`. Messages carry values and references (ids, paths), never bytes.
- **Client side.** A `SlideGenerator.Client` library serves the future UI.

**Success.**

- Reading one Workflow or Job class tells what it contains, in which order it runs, and how it resumes.
- Integration tests over the pipe prove:
    - two clients see each other's work;
    - pause → resume, and crash → Paused → resume;
    - `MaxConcurrentJobs` holds;
    - the database is never ahead of the `.partial` file;
    - duplicate outputs are rejected;
    - row progress and logs arrive.

**Constraints.**

- Cross-platform: Windows, Linux, macOS.
- One branch, one PR into `develop`.
- Not released yet, so schema and data may change freely with no migration.
- AGENTS.md applies, except that `Mediator.Abstractions` is allowed in Application.

**Out of scope.**

- CLI.
- The new UI.
- Loops, retry, dynamic flows: the job count is known when the workflow is built.
- Third-party workflow engines.
- Per-job control.
- Network access.
- Bytes over the pipe.
- Restructuring Recipes (PR 2).

---

# Spec

## 1. Project map (after this PR)

| Project                                 | Role                                                                                                                                                    | Change                                                                |
|-----------------------------------------|---------------------------------------------------------------------------------------------------------------------------------------------------------|-----------------------------------------------------------------------|
| `Domain.Workflows`                      | `WorkflowStatus`, `JobStatus`, `WorkflowId`                                                                                                             | rewritten; snapshots and `RequestStatus` deleted                      |
| `Application.Workflows`                 | `Workflow`, `Job<TState>`, `Runtime`, `JobGate`, store/codec ports, workflow messages, events, handlers                                                 | rewritten                                                             |
| `Infrastructure.Workflows`              | `WorkflowStore` (EF Core), `StateCodec` (System.Text.Json)                                                                                              | rewritten; single `InitialCreate` migration regenerated               |
| `Domain.Recipes`                        | `GenerationPhase` enum (moved from Application), `OutputPlan` unchanged                                                                                 | small                                                                 |
| `Application.Recipes`                   | `GenerationWorkflow`, `SlideJob`, `GenerationPlanner` (Preview / conflict logic from `Service`), recipe, generation and settings messages plus handlers | `Service`/`IService`/`RecipeJobRunner` deleted; `JobExecutor` adapted |
| `Application.Documents`                 | summary / preview messages and handlers                                                                                                                 | added                                                                 |
| `SlideGenerator.Protocol` (new, `src/`) | pipe name, wire envelope, `MessageCatalog`, JSON options                                                                                                | new                                                                   |
| `Host/SlideGenerator.Host.Daemon` (new) | pipe listener, per-client sessions, broadcast publisher, daemon lifetime                                                                                | new                                                                   |
| `SlideGenerator.Client` (new, `src/`)   | `DaemonClient`: connect or start the daemon, send requests, republish events                                                                            | new                                                                   |
| `src/SlideGenerator` (exe)              | daemon entry point: `serve` (default)                                                                                                                   | Avalonia start removed                                                |
| `Host.Desktop`, `Host.Desktop.Tests`    | —                                                                                                                                                       | deleted (recoverable from git; UI is rewritten later)                 |

The test project folder `tests/Domain/SlideGenerator.Domain.Generation.Tests/` holds a duplicate
`SlideGenerator.Domain.Workflows.Tests.csproj`. Delete it together with the old snapshot tests.

## 2. Domain.Workflows

```csharp
public readonly record struct WorkflowId(Guid Value) { public static WorkflowId New() => new(Guid.CreateVersion7()); }
public enum WorkflowStatus { Pending, Running, Paused, Complete, Failed, Cancelled }
public enum JobStatus { Pending, Running, Paused, Complete, Failed, Cancelled, Skipped }
```

Statuses are authoritative and persisted. A request status is no longer derived. A workflow whose jobs partly
failed ends `Failed`. Clients count job statuses when they want to show "completed with errors".

## 3. Application.Workflows: objects

### 3.1 `Job` / `Job<TState>`

```csharp
public abstract class Job
{
    public int Index { get; }                 // position in the workflow, assigned by Workflow.Add; persisted key
    public abstract string Kind { get; }      // persisted discriminator, e.g. "generation.slides"
    public JobStatus Status { get; }          // set only by the owning Workflow
    public Workflow Workflow { get; }
    internal IReadOnlyList<Job> Dependencies { get; }
    internal Func<bool>? Condition { get; }

    protected internal abstract Task RunAsync(JobRun run, CancellationToken ct);   // the work; resumes from State
    protected internal virtual ValueTask DiscardAsync(ILogger logger) => default;   // stop: drop partial work
}

public abstract class Job<TState> : Job where TState : struct
{
    public TState State { get; }                          // read under the job's Lock (no torn struct reads)
    protected Task SaveAsync(TState state, bool durable = false);  // set under lock → store → JobProgressed event
    protected void Show(TState state);                    // live only (event, not persisted)
}
```

- `JobRun` is what a running job sees: `Logger` (scoped to `JobIndex`), `IsRecovery` (true when the job ran before
  in this workflow and did not complete), and `Rows` (an `IRowReporter`, which publishes `RowProgressed`).
- **Invariant:** only the job writes its `State`; only its `Workflow` writes its `Status`.

### 3.2 `Workflow`

```csharp
public abstract class Workflow
{
    public WorkflowId Id { get; }
    public string Name { get; }
    public abstract string Kind { get; }                 // persisted discriminator, e.g. "generation"
    public WorkflowStatus Status { get; }
    public DateTimeOffset Created { get; }
    public DateTimeOffset? Finished { get; }
    public IReadOnlyList<Job> Jobs { get; }

    protected TJob Add<TJob>(TJob job, Job[]? after = null, Func<bool>? when = null) where TJob : Job;
    protected TWorkflow Add<TWorkflow>(TWorkflow child, ...) where TWorkflow : Workflow; // wrapped in a SubWorkflowJob

    public Task<ControlResult> PauseAsync();    // Running → Paused
    public Task<ControlResult> ResumeAsync();   // Paused → Running
    public Task<ControlResult> StopAsync();     // Pending/Running/Paused → Cancelled

    protected virtual ValueTask OnRunStartingAsync(CancellationToken ct) => default;  // e.g. open ImageCache
    protected virtual ValueTask OnRunEndedAsync() => default;                         // pause and terminal
    protected virtual ValueTask OnFinishedAsync() => default;                         // terminal only: delete caches
}
public enum ControlResult { Done, NotAllowed }
```

- **Building.** A concrete workflow declares its jobs in its constructor from its **input** (a record persisted as
  JSON). The same input always gives the same jobs, so `Index` is stable.
- **Running.** The run loop is private to `Workflow`:
    - every Pending/Paused job whose dependencies are `Complete` starts;
    - a job whose `when` is false, or that has a dependency that is `Failed` or `Skipped`, becomes `Skipped`;
    - each job acquires `JobGate` before it runs;
    - the loop ends when every job is terminal;
    - the workflow ends `Complete` if no job failed and `Failed` otherwise.
- **A job exception** fails only that job (`Failed`, logged) and its dependents are skipped. Siblings keep going.
- **Pause** cancels the run token with reason *pause*:
    - the running jobs throw `OperationCanceledException`;
    - their last persisted `State` is the restart point;
    - their status becomes `Paused`;
    - the run unwinds, releasing gate slots and closing files (`OnRunEndedAsync`);
    - workflow status: `Paused`.
- **Resume** starts the run loop again. Jobs re-run from their `State` with `IsRecovery = true`.
- **Stop** cancels with reason *stop*:
    - jobs that do not finish become `Cancelled` and get `DiscardAsync`;
    - the workflow becomes `Cancelled`;
    - `OnFinishedAsync` runs.
- **Thread safety.** Status changes go through one `Lock` per workflow. Each job's `State` has its own lock.

### 3.3 `Runtime` (the only registry of live workflows)

```csharp
public sealed class Runtime   // singleton
{
    public Workflow? Find(WorkflowId id);
    public IReadOnlyCollection<Workflow> All { get; }
    public Task<Workflow> StartAsync(Workflow workflow);       // persist workflow + jobs (flushed), then run
    public Task<bool> DeleteAsync(WorkflowId id);              // stop + wait for unwind, delete rows and log
    public Task RecoverAsync(CancellationToken ct);            // daemon start: load every workflow
    public Task ShutdownAsync();                               // daemon stop: pause every running workflow, flush
}
```

- **Recovery.**
    - The runtime loads every stored workflow through its kind's `IWorkflowFactory` and restores each job's `State` with
      the codec.
    - Non-terminal statuses are rewritten: workflow `Pending`/`Running` → `Paused`, job `Running` → `Paused`.
    - Finished workflows are loaded too, so lists come from one place. Their jobs keep their final state.
- **Shutdown** pauses instead of cancelling, so a normal daemon stop resumes like a crash does. This changes the current
  behaviour, where shutdown cancelled.
- `IWorkflowFactory` is keyed by `Kind`: `Workflow Restore(WorkflowRecord record)`. Each module registers its own.
- `JobGate` stays, with the same "swap, don't resize" logic and the limit read from `ISettingProvider`.

### 3.4 Ports and persistence

```csharp
public interface IWorkflowStore     // Infrastructure.Workflows
{
    Task AddAsync(WorkflowRecord workflow, IReadOnlyList<JobRecord> jobs);   // flushed before returning
    void Save(JobRecord job);                                                // buffered, coalesced, 1 s flush
    Task SaveNowAsync(JobRecord job);                                        // durable
    Task SetStatusAsync(WorkflowId id, WorkflowStatus status, DateTimeOffset? finished);
    Task<IReadOnlyList<(WorkflowRecord Workflow, IReadOnlyList<JobRecord> Jobs)>> LoadAllAsync();
    Task DeleteAsync(WorkflowId id);
    Task FlushAsync();
}
public sealed record WorkflowRecord(WorkflowId Id, string Kind, string Name, string Input,
    WorkflowStatus Status, DateTimeOffset Created, DateTimeOffset? Finished);
public sealed record JobRecord(WorkflowId WorkflowId, int Index, string Kind, JobStatus Status, string State,
    DateTimeOffset Updated);

public interface IStateCodec { string Write<T>(T value); T Read<T>(string json); }  // Application has no STJ
```

- **Schema** (single `Data.db`, `InitialCreate` regenerated):
    - `Workflows(Id TEXT PK, Kind, Name, Input TEXT, Status, Created, Finished)`
    - `Jobs(WorkflowId, Index, Kind, Status, State TEXT, Updated; PK(WorkflowId, Index))`
    - Plain text and number columns, as AGENTS.md requires.
- **Buffered writes:** reuse `BufferedRepository`, keeping its rule that a terminal job status is never demoted.
- **`StateCodec`:** System.Text.Json options built from every `JsonConverter` registered in DI. `Infrastructure.Recipes`
  registers its existing converters (`RowFilterJsonConverter`, `RoiOptionJsonConverter`, …). No module references
  another module's Infrastructure.
- **Logs:** unchanged in shape: one `.log` per workflow, `{WorkflowLogFolder}/{id}.log`, scopes
  `WorkflowId → JobIndex → RowIndex`.

## 4. Generation (inside Application.Recipes for now)

```csharp
public sealed record GenerationInput(Request Request, IReadOnlyList<OutputPlan> Outputs);

public sealed class GenerationWorkflow : Workflow           // Kind "generation"
{
    public IReadOnlyList<SlideJob> Slides { get; }          // one per output, no dependencies → all parallel
    // OnRunStartingAsync: open ImageCache (in memory); OnRunEndedAsync: dispose it;
    // OnFinishedAsync: delete Cache/Workflows/{id}
}

public readonly record struct SlideJobState(GenerationPhase Phase, int CurrentRow, int? TotalRows);

public sealed class SlideJob(OutputPlan output, SlideServices services) : Job<SlideJobState>  // Kind "generation.slides"
{
    // RunAsync = today's JobExecutor body:
    //   CreatingOutput → Generating → Done;
    //   .partial working file, saved every 10 rows / 5 s;
    //   SaveAsync(state) only after the file is saved (the DB is never ahead of the file);
    //   ct.ThrowIfCancellationRequested() before every row.
    // DiscardAsync: JobOutput.DiscardPartial.
}
```

- `JobExecutor` becomes the body of `SlideJob`. `SlideServices` is a small record holding its dependencies today (codec,
  workbook and presentation services, files, `TextComposer`, `ICropper`, `IImageLoader`), like osuBasil's `RoomContext`.
- `PreflightCleanup` runs when `!run.IsRecovery`.
- `CheckpointAsync` disappears, because pause is now cancellation.
- `ImageCache` no longer deletes its folder on `Dispose`. The workflow deletes it in `OnFinishedAsync`, so a paused
  workflow keeps its downloads on disk.
- **`GenerationPlanner`** takes over `Service.PreviewAsync`, `BuildJobs`, the conflict checks and the create lock.
    - It reads the active output paths from `Runtime.All`: jobs of non-terminal workflows that are not terminal.
    - `StartGeneration` returns `Started(WorkflowId)` or `Blocked(IReadOnlyList<PlannedJob>)` and never throws on
      conflicts (a predictable outcome).

## 5. Messages (Mediator, martinothamar `Mediator.Abstractions` 3.x)

**Rules:**

- Records live in `Messages/` of the owning Application module.
- Every field is serializable: ids, paths, values, Domain records.
- Requests implement `IRequest<TResult>`; events implement `INotification` and derive from `Event` (which carries
  `Timestamp`).
- Each handler sits beside its message and makes one call into an object or a port.
- A message is never named after its transport.

| Module               | Requests → result                                                                                                                                                                                                                                                                                                                                                             |
|----------------------|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Workflows            | `PauseWorkflow(Id)`, `ResumeWorkflow(Id)`, `StopWorkflow(Id)` → `ControlResult`; `PauseAll`, `StopAll` → `int`; `DeleteWorkflow(Id)` → `bool`; `DeleteFinished` → `int`; `ListWorkflows(WorkflowFilter)` → `IReadOnlyList<WorkflowView>`; `GetWorkflow(Id, bool IncludeLogs)` → `WorkflowDetail?`                                                                             |
| Recipes / generation | `PreviewGeneration(Request)` → `IReadOnlyList<PlannedJob>`; `StartGeneration(Request)` → `StartResult`; `ListRecipes` → `IReadOnlyList<RecipeInfo>`; `GetRecipe(int)` → `RecipeEntry?`; `AddRecipe(RecipeInput)`, `UpdateRecipe(int, RecipeInput)` → `RecipeInfo`; `DeleteRecipe(int)` → `bool`; `ExportRecipe(int, string Path)`; `ImportRecipe(string Path)` → `RecipeInfo` |
| Settings             | `GetSettings` → `Setting`; `UpdateSettings(Setting)`; `ResetSettings` → `Setting`                                                                                                                                                                                                                                                                                             |
| Documents            | `SummarizeWorkbook(WorkbookIdentifier Workbook)` → `WorkbookSummary`; `SummarizePresentation(PresentationIdentifier Presentation)` → `PresentationSummary`; `RenderSlidePreview(PresentationIdentifier Presentation, SlideIdentifier Slide)` → `string?` (PNG path)                                                                                                           |

**Events:**

- `WorkflowAdded(WorkflowView)`
- `WorkflowStatusChanged(WorkflowId, WorkflowStatus)`
- `WorkflowDeleted(WorkflowId)`
- `JobStatusChanged(WorkflowId, int Job, JobStatus)`
- `JobProgressed(WorkflowId, int Job, string Phase, int Current, int? Total)`
- `RowProgressed(WorkflowId, int Job, int Row, RowStatus, RowStage, string? Note)`
- `LogWritten(WorkflowId, LogEntry)`
- `RecipeChanged(RecipeInfo)`
- `RecipeDeleted(int)`
- `SettingsChanged(Setting)`

**Views:**

- `WorkflowView(Id, Kind, Name, Status, Created, Finished, IReadOnlyList<JobView>)`
- `JobView(Index, Kind, Status, string Phase, int Current, int? Total, string? Output)`
- `WorkflowDetail` = view plus logs.

Objects publish through an `IEventPublisher` they get from their context record. They never call `IPublisher` directly
(osuBasil pattern).

## 6. Transport

- **`SlideGenerator.Protocol`:**
    - **Pipe name:** `SlideGenerator-{sanitized user name}`. On Unix every user shares the socket directory, so the name
      must differ per user.
    - **Options:** `PipeOptions.CurrentUserOnly | Asynchronous`.
    - **`MessageCatalog`:**
        - an explicit allow-list mapping short names to `Type`, one line per message;
        - a test checks that every `IRequest`/`Event` type is listed;
        - `Type.GetType` on wire input is never used.
    - **`ProtocolJson.Options`:** `StateCodec`'s converters plus the catalog.
- **RPC surface:**
    - Requests use the JSON-RPC method `send(string message, JsonElement body) → JsonElement`.
    - The server pushes the notification `event(string type, JsonElement body)`.
    - Formatter: `SystemTextJsonFormatter`.
    - Unknown name or invalid body → JSON-RPC error. This is the trust boundary.
- **`Host.Daemon`:**
    - `PipeListener` accepts connections in a loop, one `NamedPipeServerStream` per client, each with its own `JsonRpc`.
    - `ClientSession` holds one bounded `Channel<Event>` per client (capacity 10 000). A client that overflows is
      disconnected; it reconnects and re-queries.
    - `BroadcastPublisher : INotificationPublisher` runs the local handlers, then copies the event to every session.
- **`SlideGenerator.Client`:**
    - `DaemonClient.ConnectAsync()` tries the pipe. If nothing listens, it starts `SlideGenerator serve` detached and
      retries with backoff for up to 10 s.
    - `SendAsync<T>(IRequest<T>)` sends a request.
    - `Events` is an `IObservable<Event>`, and the client also republishes into the caller's `IPublisher` when one is
      registered.
    - Requests always go through `DaemonClient`, because a client has no local handlers. This is the one deviation from
      the intent's wording "only the local Mediator".
- **Daemon lifetime (`src/SlideGenerator` exe, `serve`):**
    - `SingleInstanceLock` guards only the daemon and the UI, each scoped to the current user (one daemon and one UI per
      user, never machine-wide). Any other mode (a future CLI) takes no lock.
    - Start sequence: migrate the DB → load settings → `Runtime.RecoverAsync` → listen.
    - The daemon stops on SIGTERM / Ctrl+C, or after 5 minutes with no client and no running workflow. Stopping runs
      `Runtime.ShutdownAsync`.
    - Velopack hooks stay.

## 7. What is deleted

| Area                   | Deleted                                                                                                                                                                                                                                                                                  |
|------------------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Engine and job layer   | `WorkflowEngine`, `IWorkflowEngine`, `PauseGate`, `IWorkflowRunner`, `IWorkflowContext`, `IWorkflowObserver`, `IWorkflowResumeSource`, `WorkflowObserver`, `JobsResumeSource`, `JobsWorkflow`, `LoggingWorkflowRunner`, `WorkflowController`, `IJobRunner` / `IJobScope` / `IJobContext` |
| Models                 | `JobDefinition`, `PartialResult`, `WorkflowOutcome`, `WorkflowTerminalResult`, `JobSnapshot`, `WorkflowSnapshot`, `RequestStatus`                                                                                                                                                        |
| Persistence and events | `IJobsRepository`, `IWorkflowsRepository`, `IEventBus`, `IRowEvents`, `ILogNotifier` (replaced by `LogWritten`)                                                                                                                                                                          |
| Recipes                | `Service` / `IService`, `RecipeJobRunner`, `Summary` / `JobSummary`, `WorkflowPhase`                                                                                                                                                                                                     |
| Host                   | `Host.Desktop` and its tests                                                                                                                                                                                                                                                             |

## 8. Tests

- **`Application.Workflows.Tests`** (fake jobs and an in-memory store):
    - `after` / `when` ordering;
    - a failed dependency skips its dependents while siblings complete;
    - pause → `Paused` and the job restarts from its last saved state;
    - stop → `Cancelled` and `DiscardAsync` called;
    - `JobGate` limit, including 1 with many jobs;
    - recovery rewrites Running → Paused and does not auto-run;
    - shutdown pauses.
- **`Infrastructure.Workflows.Tests`:** store round trip; buffered save never demotes a terminal status; a failed flush
  keeps its writes; `StateCodec` round trip of `GenerationInput` and `SlideJobState`.
- **Integration** (license-gated, existing fixtures and pacing): `GenerationWorkflow` end-to-end; the DB never ahead of
  `.partial`; crash → recover → resume finishes; duplicate output blocked; row progress and logs published.
- **`Host.Daemon.Tests`** (new), with an in-process daemon on a unique pipe name and a test workflow kind:
    - two `DaemonClient`s: A starts, B sees `WorkflowAdded` and `JobProgressed`; B pauses, A sees
      `WorkflowStatusChanged(Paused)`;
    - unknown message → error;
    - every message type is in the catalog;
    - a client that disconnects does not stop the workflow.
- **Architecture tests** updated for `Protocol`, `Host.Daemon` and `Client`:
    - Client references Protocol and the Application message projects only, never Infrastructure besides the converters
      Protocol needs;
    - Application may reference `Mediator.Abstractions`.

## 9. Execution batches (each ends with build plus the batch's tests; Opus reviews the diff and commits)

| # | Batch                                                                                      | Model                                        |
|---|--------------------------------------------------------------------------------------------|----------------------------------------------|
| 0 | Branch, delete old plans, save this plan                                                   | me                                           |
| A | Domain.Workflows + Application.Workflows objects, `Runtime`, ports, unit tests             | sonnet                                       |
| B | Infrastructure.Workflows store, codec, migration, tests                                    | sonnet                                       |
| C | `GenerationWorkflow`, `SlideJob`, `GenerationPlanner`, integration tests                   | sonnet                                       |
| D | Messages, events and handlers for all modules + `MessageCatalog`                           | sonnet                                       |
| E | Protocol, Host.Daemon, Client, daemon exe, `Host.Daemon.Tests`                             | sonnet (Opus reviews transport and security) |
| F | Delete Host.Desktop and its tests, fix the slnx, architecture tests                        | haiku                                        |
| G | AGENTS.md rewrite of the workflow/daemon sections + `plans/workflows-daemon.md` result log | me                                           |
| H | Open the PR to `develop` (`gh pr create`)                                                  | me                                           |

**Check before batches D and E, against Context7 or the source:**

- Mediator 3.x `INotificationPublisher` signature and assembly scanning (`options.Assemblies`);
- StreamJsonRpc `SystemTextJsonFormatter` with `JsonElement` parameters;
- `NamedPipeServerStream` with many server instances on Unix.

## 10. Verification

1. `dotnet build SlideGenerator.slnx` passes.
2. `dotnet test SlideGenerator.slnx` passes with `.env` populated, including the integration and daemon tests.
3. Manual check:
    - run `dotnet run --project src/SlideGenerator -- serve`;
    - drive it with two `DaemonClient`s from a test harness: start a generation, pause from the other client, kill the
      daemon (`kill -9`), start it again;
    - the workflow shows `Paused`; resume; the output `.pptx` is complete.
4. `grep -rn "IService\|WorkflowEngine\|JobSnapshot\|IEventBus" src tests` returns nothing.

## 11. Next PR: Recipes → Generation

Rename the `Recipes` module to `Generation`. It holds the whole business process that turns raw inputs (workbooks,
templates, images) into one finished product. Restructure it in the same object-oriented style (recipe objects,
planner, `SlideJob` internals) on top of this PR's workflows and daemon.

---

# Result log

Implemented on `refactor/workflows-daemon`, in this order: A (workflow objects), B (store and codec), C (generation
workflow and job), D (messages and handlers), E (protocol, daemon, client, exe), F (Host.Desktop removed), G
(AGENTS.md).

Deviations from the spec:

- `ControlResult` also has `NotFound` (unknown workflow id).
- `Workflow.Add` for a child workflow is `AddChild` (two `Add<T>` overloads would only differ by constraint).
- Sub-workflow jobs are not persisted; an unfinished child restarts from its first job.
- `Workflow` has an abstract `SerializeInput(IStateCodec)` instead of a generic `Workflow<TInput>`.
- `IRowReporter`, `RowStatus` and `RowStage` live in `Application.Workflows`.
- `LogWritten` was not built: nothing produces log entries to publish yet.
- `Protocol` uses the internal JSON converters of `Infrastructure.Recipes` through `InternalsVisibleTo`.
- The single-instance lock is per user and applies to the daemon (and later the UI) only.

Follow-up: model and runner split. `Workflow`, `Job`/`Job<TState>`, `JobRun`, `IRowReporter` and the seam `IJobObserver`
moved to
`Domain.Workflows` (no package; no logger). The run loop, gate, store, events and log moved to `Application.Workflows`'
`WorkflowRunner`, one per live workflow, owned by `Runtime`. Deviations: `Workflow.Input` (object) replaces
`SerializeInput(IStateCodec)` and `IStateCodec` gained non-generic `Write(object, Type)` / `Read(Type, string)`;
`AddChild`
is gone (`Add(new SubWorkflowJob(child))`, `SubWorkflowJob` stays in Application); jobs that log derive
`LoggedJob<TState>` and
receive a `LoggedRun` (`JobRun` + the runner's scoped logger); the hooks are public so the runner can call them.
