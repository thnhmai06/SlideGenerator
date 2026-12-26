# Workflows: a queue of independent jobs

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

## Names

There are no ids. A run is known by its name and a job by its name inside its run; the workflow module sees only strings.
One rule, `Naming.Names` in `Shared`, tells names apart (NFC, ignoring case), and `Naming.FolderName` names the log and
cache of a run. A name whose folder form is taken is refused, and it is free again only when the old run has stopped and
its row, log and folder are gone. `IWorkflowStore` drops the buffered writes of what it deletes, and `Job.Announce`
publishes nothing once the job has left, so nothing late reaches a new run of the same name. `Generation` names a job
`{workbook name}/{worksheet name}` and keeps both parts in its `PresentationPlan`; the job name is never parsed.

## Order is priority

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

## Statuses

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
