# Logs and persistence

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
